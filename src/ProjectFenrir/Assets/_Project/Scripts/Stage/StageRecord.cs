#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Fenrir.Duel;
using Fenrir.Run;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fenrir.Stage
{
    /// <summary>
    /// For development builds: added to a run of the scripted player with "-stageRecord folder", it
    /// writes down every frame of its fights as a picture from the player's eyes, one from the side, and
    /// a line about where the enemy's body is, with the game's own sound. Time goes in fixed steps, so
    /// the work of saving cannot disturb the motion; nothing about speed can be learnt from such a run.
    /// tools/stage-record.sh runs it and cuts the result into what a reviewer needs.
    /// </summary>
    [DefaultExecutionOrder(AfterThePlayer)]
    public sealed class StageRecord : MonoBehaviour
    {
        private const int    AfterThePlayer = 10001;
        private const string Word = "-stageRecord", MostWord = "-stageRecordMost";
        private const int    Rate = 60;
        private const int    Wide = 1280, SideWide = 960, SideHigh = 540;
        private const float  Step = 1f / Rate;
        private const int    Quality = 80, SideQuality = 80;
        private const long   Megabyte = 1 << 20;
        private const int    MostMegabytes = 1000;     // unless it is told otherwise: a stuck run must not fill the disk
        private const int    AtOnce = 6;               // pictures being packed at the same time
        private const float  AfterAFight = 3.2f;

        // The side camera: far enough for a whole body and its blade, past whatever rock is in the way.
        private const float  SideAway = 7.5f, SideHeight = 1.45f, SideLens = 28f, SideNear = 4.2f, SideAhead = -0.2f;

        // The night leaves a body seen from the side nearly black. It is judged by its movement, so it is lifted.
        private const float  SideLift = 0.5f;

        private static readonly string[] Pictures = { "main", "side" };
        private static readonly byte[] Lifted = new byte[256];

        private string _folder;
        private StageScreen _screen;
        private PlaceView _view;
        private DuelEngine _engine;
        private StreamWriter _motion, _events, _clips;
        private StageRecordSound _sound;
        private Camera _side;
        private RenderTexture _whole, _small, _sideTarget;
        private Texture2D _copy, _sideCopy;
        private readonly SemaphoreSlim _room = new(AtOnce);
        private readonly List<Task> _saving = new();
        private readonly Dictionary<string, Transform> _joints = new();
        private int   _frame, _fight;
        private float _until;
        private string _heard = "";
        private volatile string _trouble = "";
        private long  _bytes, _mostBytes;
        private int   _offSteps;

        /// <summary>Whether this run is recorded, and so goes by the game's clock and not the real one.</summary>
        public static readonly bool Wanted = Folder() != null;

        // ── Starting ──────────────────────────────────────────────────────────

        // Set again each frame: the engine puts its own back once while it starts.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void KeepTime()
        {
            if (Wanted) Time.captureDeltaTime = Step;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfAsked()
        {
            string folder = Folder();
            if (folder == null) return;
            var holder = new GameObject(nameof(StageRecord));
            DontDestroyOnLoad(holder);
            holder.AddComponent<StageRecord>().Begin(Path.GetFullPath(folder));
        }

        private static string Folder() => Application.isEditor ? null : After(Word);

        private static string After(string word)
        {
            string[] words = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(words, word);
            return at >= 0 && at + 1 < words.Length ? words[at + 1] : null;
        }

        private void Begin(string folder)
        {
            _folder = folder;
            _mostBytes = (int.TryParse(After(MostWord), out int most) ? most : MostMegabytes) * Megabyte;
            for (int i = 0; i < Lifted.Length; i++) Lifted[i] = (byte)Mathf.RoundToInt(Mathf.Pow(i / 255f, SideLift) * 255f);
            foreach (string kind in Pictures) Directory.CreateDirectory(Path.Combine(folder, kind));
            _motion = Table("motion.csv", "frame,time,fight,fight_time,state,clip,clip_time,clip_contact,to_contact,distance,"
                + "root_x,root_y,root_z,hips_x,hips_y,hips_z,chest_x,chest_y,chest_z,foot_l_x,foot_l_y,foot_l_z,toe_l_x,toe_l_y,toe_l_z,"
                + "foot_r_x,foot_r_y,foot_r_z,toe_r_x,toe_r_y,toe_r_z,sword_hand_x,sword_hand_y,sword_hand_z,blade_tip_x,blade_tip_y,blade_tip_z,events");
            _events = Table("events.csv", "frame,fight,fight_time,event,side,amount,flag,detail,count,string,base,fake,words");
            _clips  = Table("clips.csv", "clip,time,foot_l_x,foot_l_y,foot_l_z,toe_l_x,toe_l_y,toe_l_z,foot_r_x,foot_r_y,foot_r_z,toe_r_x,toe_r_y,toe_r_z");
            // The player mutes itself. What the renderer takes never reaches the loudspeaker.
            AudioListener.volume = 1f;
            _sound = new StageRecordSound(Path.Combine(folder, "sound.wav"), Rate);
            StartCoroutine(EndsOfFrames());
        }

        private StreamWriter Table(string name, string head)
        {
            var table = new StreamWriter(Path.Combine(_folder, name));
            table.WriteLine(head);
            return table;
        }

        // ── Each frame ────────────────────────────────────────────────────────

        private bool Recording => _view != null && Time.time < _until && Interlocked.Read(ref _bytes) < _mostBytes;

        private void Update()
        {
            KeepTime();
            if (_screen == null) _screen = FindAnyObjectByType<StageScreen>(FindObjectsInactive.Include);
            if (_screen == null || _screen.Flow == null) return;
            StageDuelPhase phase = _screen.Flow.Phase;
            if (phase == StageDuelPhase.Facing || phase == StageDuelPhase.Fighting) _until = Time.time + AfterAFight;
            if (_view == null && Time.time < _until) Meet();
        }

        private void Meet()
        {
            _view = FindAnyObjectByType<PlaceView>();
            if (_view == null || _view.Duel == null || _view.Duel.Enemy == null) { _view = null; return; }
            IActorBody body = _view.Duel.Enemy.Body;
            foreach (string name in new[] { "hips", "chest", "foot.l", "toe.l", "foot.r", "toe.r", "hand.r" })
                _joints[name] = Array.Find(body.Joints, joint => Plain(joint.name) == name);
            if (_joints.ContainsValue(null)) _trouble = "The body lacks a joint the table asks for; its columns are empty.";
            WriteClips();
            BuildSide();
        }

        private static string Plain(string name) => name.ToLowerInvariant().Replace('_', '.');

        // The engine is there only after the fight has begun, and its first events come later still.
        private void Follow()
        {
            DuelEngine engine = _screen.Fight?.Engine;
            if (engine == null || engine == _engine) return;
            _engine = engine;
            _fight++;
            engine.OnEvent += Hear;
        }

        private void Hear(DuelEvent e)
        {
            string words = StagePlayerStory.Of(e, _engine);
            if (words == null) return;
            DuelEnemy enemy = _engine.Front ?? _engine.Enemies[0];
            string row = $"{_frame},{_fight},{N(_engine.Time)},{e.Type},{e.Side},{N(e.Amount)},{(e.Flag ? 1 : 0)},{e.Detail},{e.Count},"
                       + $"{enemy.Pattern?.Name},{StagePlayerStory.BaseOf(enemy)},{(enemy.CurrentStrike.Feint ? 1 : 0)},\"{words.Replace('"', '\'')}\"";
            _events.WriteLine(row);
            _heard += (_heard.Length > 0 ? " " : "") + e.Type;
        }

        private void LateUpdate()
        {
            if (_view != null && _screen != null) Follow();
            if (!Recording) { _heard = ""; return; }
            if (Mathf.Abs(Time.deltaTime - Step) > Step * 0.01f || Mathf.Abs(Time.unscaledDeltaTime - Step) > Step * 0.01f) _offSteps++;
            WriteMotion();
            _heard = "";
        }

        private void WriteMotion()
        {
            DuelActor actor = _view.Duel.Enemy;
            DuelEnemy enemy = _engine?.Front;
            Transform place = _view.Duel.transform;
            var row = new StringBuilder();
            row.Append($"{_frame},{N(_frame / (float)Rate)},{_fight},{N(_engine?.Time ?? 0f)},{enemy?.State},{actor.Clip},{N(actor.ClipTime)},{N(actor.Body.Timing(actor.Clip).Contact)},");
            row.Append(enemy != null && enemy.State == EnemyState.Telegraph ? N(enemy.SecondsToImpact) : "").Append(',').Append(N(actor.Distance));
            Add(row, place, actor.transform);
            foreach (string name in new[] { "hips", "chest", "foot.l", "toe.l", "foot.r", "toe.r", "hand.r" }) Add(row, place, _joints[name]);
            Add(row, place, actor.Body.BladeTip);
            row.Append(',').Append(_heard);
            _motion.WriteLine(row.ToString());
        }

        private static void Add(StringBuilder row, Transform space, Transform joint)
        {
            if (joint == null) { row.Append(",,,"); return; }
            Vector3 p = space.InverseTransformPoint(joint.position);
            row.Append($",{N(p.x)},{N(p.y)},{N(p.z)}");
        }

        private static string N(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

        /// <summary>The feet in every clip by itself, so that it can be told when one should stand still.</summary>
        private void WriteClips()
        {
            DuelActor actor = _view.Duel.Enemy;
            // A body of its own: posing the one in the fight would show.
            var root = new GameObject("StageRecordBody");
            ModelBody body = ModelBody.TryCreate(_view.Duel.Creature, root.transform, _view.Scene.Materials);
            if (body == null) { Destroy(root); return; }
            foreach (Renderer part in body.Renderers) part.enabled = false;
            var feet = new List<Transform>();
            foreach (string name in new[] { "foot.l", "toe.l", "foot.r", "toe.r" }) feet.Add(Array.Find(body.Joints, joint => Plain(joint.name) == name));

            foreach (string clip in ClipNames(actor.Body))
            {
                float length = body.Timing(clip).Length;
                for (int i = 0; i <= Mathf.CeilToInt(length * Rate); i++)
                {
                    float time = Mathf.Min(length, i / (float)Rate);
                    body.Pose(clip, time);
                    var row = new StringBuilder($"{clip},{N(time)}");
                    foreach (Transform foot in feet) Add(row, root.transform, foot);
                    _clips.WriteLine(row.ToString());
                }
            }
            body.Dispose();
            Destroy(root);
        }

        private static IEnumerable<string> ClipNames(IActorBody body)
        {
            var names = new List<string>(ActorClips.All)
            {
                ActorClips.Prowl, ActorClips.StalkLeft, ActorClips.StalkRight, ActorClips.StalkForward, ActorClips.StalkBack, ActorClips.Rush, ActorClips.Thrown,
            };
            foreach (Blow to in Enum.GetValues(typeof(Blow)))
            {
                names.Add(ActorClips.RushInto(to));
                foreach (Blow from in Enum.GetValues(typeof(Blow))) names.Add(ActorClips.Link(from, to));
            }
            foreach (string name in names)
                foreach (string take in ActorClips.Takes(name))
                    if (body.Has(take)) yield return take;
                    else break;
        }

        // ── Pictures ──────────────────────────────────────────────────────────

        private void BuildSide()
        {
            _side = new GameObject("StageRecordSide").AddComponent<Camera>();
            _side.transform.SetParent(_view.transform, false);
            _side.CopyFrom(_view.Eyes.Camera);
            _side.enabled       = false;
            _side.fieldOfView   = SideLens;
            _side.nearClipPlane = SideNear;
            _side.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            _sideTarget = new RenderTexture(SideWide, SideHigh, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            _side.targetTexture = _sideTarget;
            _sideCopy = new Texture2D(SideWide, SideHigh, TextureFormat.RGB24, false);

            // Square to the line between the two, on the mark where its blows land. It stays there: a
            // camera that followed would hide a sliding foot.
            DuelActor actor = _view.Duel.Enemy;
            Vector3 enemy = _view.Duel.transform.TransformPoint(actor.transform.localPosition + Vector3.back * actor.Distance);
            Vector3 line = enemy - _view.Eyes.Head.position;
            line.y = 0f;
            line.Normalize();
            Vector3 look = enemy + line * SideAhead + Vector3.up * SideHeight;
            _side.transform.position = look + Vector3.Cross(Vector3.up, line) * SideAway;
            _side.transform.rotation = Quaternion.LookRotation(look - _side.transform.position);
        }

        private IEnumerator EndsOfFrames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                bool recording = Recording;
                _sound.Take(recording);
                if (!recording) continue;
                ShootEyes();
                _side.Render();
                Save(_sideTarget, _sideCopy, Pictures[1], SideQuality);
                _frame++;
            }
        }

        /// <summary>What is on the screen, bars and all, at one size whatever the window's.</summary>
        private void ShootEyes()
        {
            int high = Mathf.RoundToInt(Wide * Screen.height / (float)Screen.width);
            high -= high % 2;       // a film cannot have an odd line
            if (_whole == null || _whole.width != Screen.width || _whole.height != Screen.height)
            {
                if (_whole != null) _whole.Release();
                _whole = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            }
            if (_small == null)
            {
                _small = new RenderTexture(Wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _copy  = new Texture2D(Wide, high, TextureFormat.RGB24, false);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_whole);
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(_whole, _small, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(_whole, _small);
            Save(_small, _copy, Pictures[0], Quality);
        }

        private void Save(RenderTexture from, Texture2D copy, string kind, int quality)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = from;
            copy.ReadPixels(new Rect(0f, 0f, from.width, from.height), 0, 0, false);
            RenderTexture.active = before;

            byte[] pixels = copy.GetRawTextureData();
            bool lift = kind == Pictures[1];
            var format = copy.graphicsFormat;
            uint wide = (uint)from.width, high = (uint)from.height;
            string path = Path.Combine(_folder, kind, _frame.ToString("00000") + ".jpg");
            _room.Wait();
            _saving.RemoveAll(task => task.IsCompleted);
            _saving.Add(Task.Run(() =>
            {
                try
                {
                    if (lift) for (int i = 0; i < pixels.Length; i++) pixels[i] = Lifted[pixels[i]];
                    byte[] packed = ImageConversion.EncodeArrayToJPG(pixels, format, wide, high, 0, quality);
                    File.WriteAllBytes(path, packed);
                    Interlocked.Add(ref _bytes, packed.Length);
                }
                catch (Exception ex) { _trouble = ex.Message; }
                finally { _room.Release(); }
            }));
        }

        // ── The end ───────────────────────────────────────────────────────────

        private void OnApplicationQuit()
        {
            if (_folder == null) return;
            Task.WaitAll(_saving.ToArray());
            foreach (StreamWriter table in new[] { _motion, _events, _clips }) table.Dispose();
            _sound.Dispose();
            if (_bytes >= _mostBytes) _trouble = $"The run was longer than the {_mostBytes / Megabyte} MB that may be recorded: its end is missing.";
            if (_offSteps > 0) _trouble += $" {_offSteps} frames did not take 1/{Rate} s by one of the game's clocks.";
            // Written last: without it the recording is not whole.
            File.WriteAllText(Path.Combine(_folder, "recorded.txt"),
                $"frames {_frame}\nrate {Rate}\nwindow {Screen.width}x{Screen.height}\nbuild {Application.version} {Application.buildGUID}\ntrouble {_trouble}\n");
        }
    }
}
#endif
