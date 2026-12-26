using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Fenrir.Config;
using Fenrir.Duel;
using Fenrir.Stage;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Fenrir.Tests.PlayMode
{
    /// <summary>
    /// Plays every move of the caster's hands before the waiting enemy and lays each one out on a sheet of
    /// pictures, frame after frame, because a single pose says nothing about a motion. Also times the
    /// frames and checks that nothing is allocated. Output goes to caster/ in the verify folder.
    /// FENRIR_CASTER_ONLY, a comma-separated list of beats, draws only those. FENRIR_CASTER_FULL, a list
    /// of beat:seconds, names the moments to draw full size.
    /// </summary>
    public sealed class CasterHandsTests
    {
        private const string OutputVariable = "FENRIR_VERIFY_OUT", OnlyVariable = "FENRIR_CASTER_ONLY", FullVariable = "FENRIR_CASTER_FULL";
        private const string PlaceId   = "char_ravine";
        private const float  Frame     = 1f / 60f;
        private const int    TimeoutMs = 15 * 60 * 1000;
        private const int    CellWidth = 800, CellHeight = 500, Columns = 3, Rows = 4;
        private const int    FullWidth = 2560, FullHeight = 1600, PhoneWidth = 2436, PhoneHeight = 1125;
        private const int    TimedFrames = 600;
        private static readonly Color Accent = new Color(1f, 0.45f, 0.12f);

        private readonly List<string> _errors = new();
        private string _folder;
        private PlaceView _view;
        private CasterHands _hands;
        private CasterHandsDemo _demo;
        private RenderTexture _target;
        private Texture2D _sheet;
        private StageMaterials _materials;

        [SetUp]
        public void SetUp()
        {
            string root = Environment.GetEnvironmentVariable(OutputVariable);
            if (string.IsNullOrEmpty(root)) root = Path.Combine(Application.temporaryCachePath, "verify");
            _folder = Path.Combine(root, "caster");
            Directory.CreateDirectory(_folder);
            _errors.Clear();
            Application.logMessageReceived += Listen;
            Application.runInBackground = true;
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Listen;
            if (_hands != null) Object.Destroy(_hands.gameObject);
            if (_view != null) Object.Destroy(_view.gameObject);
            if (_target != null) Object.Destroy(_target);
            if (_sheet != null) Object.Destroy(_sheet);
            _materials?.Dispose();
        }

        private void Listen(string message, string stack, LogType type)
        {
            // A shape turned to no direction is only logged, not counted as a warning.
            bool astray = message.StartsWith("Look rotation viewing vector is zero");
            if (astray || type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(message);
        }

        private void Build(StageQuality quality, int width, int height)
        {
            _view = PlaceView.Create(null, PlaceId, quality, Accent);
            _view.Walker.Stand("duel");
            _view.Duel.Begin();
            _view.Duel.Hands.Hide(true);
            // Its own set, because the place keeps its materials to itself.
            _materials = new StageMaterials(quality);
            Transform chest = _view.Duel.Enemy.Body.Chest;
            _hands = CasterHands.Create(_view.transform, _view.Eyes, _materials, quality, Element.Fire, _view.Duel.Enemy.transform.position.y);
            _hands.Face(chest);
            _hands.Ready(true);
            _demo = new CasterHandsDemo(() => chest.position + (_view.Eyes.Head.position - chest.position).normalized * 0.24f);
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            _view.Eyes.Camera.targetTexture = _target;
        }

        private void Step(bool play)
        {
            _view.Advance(Frame);
            if (play) _demo.Tick(_hands, Frame);
            _hands.Advance(Frame);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Every_move_is_laid_out_in_pictures()
        {
            Build(StageQuality.Mac, CellWidth, CellHeight);
            _sheet = new Texture2D(CellWidth * Columns, CellHeight * Rows, TextureFormat.RGB24, false);
            string only = Environment.GetEnvironmentVariable(OnlyVariable);
            var wanted = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            yield return null;
            for (int i = 0; i < 60; i++) Step(false);

            var due = new List<CasterHandsDemo.Beat>();
            foreach (CasterHandsDemo.Beat beat in _demo.Beats) if (beat.Label != null && (wanted == null || wanted.Contains(beat.Label))) due.Add(beat);
            int cells = Columns * Rows, at = 0, cell = 0;
            while (!_demo.Done || at < due.Count)
            {
                Step(true);
                if (at >= due.Count) { if (_demo.Done) break; continue; }
                CasterHandsDemo.Beat beat = due[at];
                // Close together at first, where a cast happens, then further apart.
                float share = cell / (cells - 1f), when = beat.At + Frame + beat.Lasts * Mathf.Lerp(share, share * share, 0.55f);
                if (_demo.Clock < when) continue;
                // Skin is only bent once a frame of the engine, so each picture waits for one.
                yield return null;
                Shoot(cell++);
                if (cell < cells) continue;
                _sheet.Apply();
                File.WriteAllBytes(Path.Combine(_folder, $"{at:00}_{beat.Label}.png"), _sheet.EncodeToPNG());
                cell = 0;
                at++;
                yield return null;
            }
            CollectionAssert.IsEmpty(_errors);
        }

        // ── Blows, measured ───────────────────────────────────────────────────

        private readonly struct Blows
        {
            public readonly string Name;
            public readonly Hand Hand;
            public readonly char What;          // see Do
            public readonly bool Far, Leads;    // leads: the right hand is brought to the front first
            public Blows(string name, Hand hand, char what, bool far, bool leads) { Name = name; Hand = hand; What = what; Far = far; Leads = leads; }
        }

        private const int   FilmWidth = 1280, FilmHeight = 800, HitStopFrames = 2;
        private const int   TapFrames = 8, SweepFrames = 10, PourFrames = 96, DrawFrames = 126, FarFrames = 22, StringFrames = 18;      // from the call until it lands; between two in a string
        private const int   SwingFrames = 36, GuardMeets = 48, GuardFrames = 78;   // from the start of the enemy's blow to its contact; when a guard is hit and lowered
        private const int   GuardJustUp = 40, NextFrames = 42;       // when a perfect guard goes up; from its contact to the next one
        private const int   Before = 6, NearShown = 42, FarShown = 60, StringShown = 72, HoldShown = 24;
        private const int   Settles = 150, LeadsFor = 78, AfterStraight = 40;
        private const float HitStopPace = 0.05f, FarAway = 2.2f;

        private static IEnumerable<Blows> AllBlows()
        {
            foreach (bool far in new[] { false, true })
            {
                string end = far ? "_far" : "_near";
                yield return new Blows("jab_left" + end, Hand.Left, 't', far, false);
                yield return new Blows("jab_right" + end, Hand.Right, 't', far, true);
                yield return new Blows("straight_right" + end, Hand.Right, 't', far, false);
                yield return new Blows("straight_left" + end, Hand.Left, 't', far, true);
                yield return new Blows("wing_right" + end, Hand.Right, 'w', far, false);
                yield return new Blows("wing_left" + end, Hand.Left, 'w', far, false);
                yield return new Blows("hook_right" + end, Hand.Right, 'h', far, false);
                yield return new Blows("hook_left" + end, Hand.Left, 'h', far, false);
                yield return new Blows("wick_right" + end, Hand.Right, 'u', far, false);
                yield return new Blows("wick_left" + end, Hand.Left, 'u', far, false);
                yield return new Blows("coals_right" + end, Hand.Right, 'd', far, false);
                yield return new Blows("coals_left" + end, Hand.Left, 'd', far, false);
                yield return new Blows("palm_left" + end, Hand.Left, 'p', far, false);
                yield return new Blows("palm_right" + end, Hand.Right, 'p', far, true);
            }
            yield return new Blows("jab_straight_left_first", Hand.Left, 'c', false, false);
            yield return new Blows("jab_straight_right_first", Hand.Right, 'c', false, true);
            yield return new Blows("straight_wing_right", Hand.Right, 'x', false, false);
            yield return new Blows("straight_wing_left", Hand.Left, 'x', false, true);
            // Not blows: looked at for how they are gone into and come out of.
            yield return new Blows("hold_pour_right", Hand.Right, 's', false, false);
            yield return new Blows("hold_pour_left", Hand.Left, 's', false, false);
            yield return new Blows("hold_draw", Hand.Right, 'e', false, false);
            yield return new Blows("hold_guard_left_leads", Hand.Both, 'g', false, false);
            yield return new Blows("hold_guard_right_leads", Hand.Both, 'g', false, true);
            // The next warning starts right after a perfect block and the shield stays up: what does it hide of it?
            yield return new Blows("hold_perfect_then_left", Hand.Both, '4', false, false);
            yield return new Blows("hold_perfect_then_right", Hand.Both, '5', false, false);
            yield return new Blows("hold_perfect_then_overhead", Hand.Both, '6', false, false);
            yield return new Blows("hold_perfect_then_low", Hand.Both, '7', false, false);
            yield return new Blows("hold_perfect_then_thrust", Hand.Both, '8', false, false);
            yield return new Blows("hold_perfect_then_brand", Hand.Both, '9', false, false);
            // Against a sword that is really swung, by the hands the fight gives them to.
            yield return new Blows("parry_swing_left", Hand.Left, '1', false, false);
            yield return new Blows("parry_swing_right", Hand.Right, '2', false, false);
            yield return new Blows("parry_swing_overhead", Hand.Both, '3', false, false);
            yield return new Blows("parry_left_by_left", Hand.Left, 'L', false, false);
            yield return new Blows("parry_right_by_left", Hand.Left, 'R', false, false);
            yield return new Blows("parry_left_by_right", Hand.Right, 'L', false, false);
            yield return new Blows("parry_overhead_by_right", Hand.Right, 'O', false, false);
            yield return new Blows("parry_low_by_right", Hand.Right, 'B', false, false);
        }

        private IActorBody Blade => _view.Duel.Enemy.Body;
        private static bool Sweeps(char what) => what == 'w' || what == 'h' || what == 'u' || what == 'd';
        private static bool Swung(char what) => what >= '1' && what <= '3';
        private static bool Follows(char what) => what >= '4' && what <= '9';
        private static Blow BlowIn(in Blows blow) => blow.What == '1' ? Blow.Left : blow.What == '2' ? Blow.Right : blow.What == '3' ? Blow.Overhead : blow.Leads ? Blow.Right : Blow.Left;
        private static int  Shown(in Blows blow) => blow.What switch
        {
            's' => PourFrames + HoldShown,
            'e' => DrawFrames + HoldShown,
            'g' => GuardFrames + HoldShown,
            _ when Follows(blow.What) => GuardMeets + NextFrames,
            _   => Swung(blow.What) ? SwingFrames + NearShown : Strings(blow.What) ? StringShown : blow.Far ? FarShown : NearShown,
        };
        private static bool Strings(char what) => what == 'c' || what == 'x';

        // t a tap, p the palm that follows a straight, w h u d a sweep outwards, inwards, up and down, c a jab and
        // then a straight, x a straight and then the same hand outwards, s pouring, e drawing, g the guard, L R O B a parry,
        // 1 2 3 a parry of a blow the enemy really strikes, 4 to 9 what it does next after a perfect block.
        private void Do(in Blows blow, int frame, Vector3 target, float flight)
        {
            bool right = blow.Hand == Hand.Right;
            Slash outwards = right ? Slash.Right : Slash.Left, inwards = right ? Slash.Left : Slash.Right;
            if (blow.What == 's')
            {
                if (frame >= 0 && frame <= PourFrames) _hands.Stream(blow.Hand, frame < PourFrames, target);
                return;
            }
            if (blow.What == 'e')
            {
                if (frame >= 0 && frame <= DrawFrames) _hands.Channel(frame < DrawFrames, frame / 30 * 0.25f);
                return;
            }
            if (blow.What == 'g')
            {
                if (frame == 0) { _view.Duel.PlayerGuards(true); _hands.Ward(Hand.Both, true); }
                if (frame == GuardMeets - SwingFrames) _view.Duel.BlowStarted(BlowIn(blow), SwingFrames * Frame, true);
                if (frame == GuardFrames) { _view.Duel.PlayerGuards(false); _hands.Ward(Hand.Both, false); }
                if (frame != GuardMeets) return;
                _view.Duel.BlowEnded(BlowEnd.Guarded);
                _hands.WardStruck(1f, false, Blade.BladeBase.position, Blade.BladeTip.position);
                return;
            }
            if (Follows(blow.What))
            {
                if (frame == GuardMeets - SwingFrames) _view.Duel.BlowStarted(Blow.Overhead, SwingFrames * Frame, true);
                if (frame == GuardJustUp) { _view.Duel.PlayerGuards(true); _hands.Ward(Hand.Both, true); }
                if (frame == GuardMeets)
                {
                    _view.Duel.BlowEnded(BlowEnd.GuardedPerfectly);
                    _hands.WardStruck(0.35f, true, Blade.BladeBase.position, Blade.BladeTip.position);
                }
                if (frame == GuardMeets + 1)
                {
                    float until = (NextFrames - 1) * Frame;
                    if (blow.What == '9') _view.Duel.EnemyThrows(until);
                    else _view.Duel.BlowStarted(blow.What switch { '4' => Blow.Left, '5' => Blow.Right, '6' => Blow.Overhead, '7' => Blow.Low, _ => Blow.Thrust }, until, true);
                }
                if (frame != GuardMeets + NextFrames - 1) return;
                _view.Duel.BlowEnded(BlowEnd.Missed);
                _view.Duel.PlayerGuards(false);
                _hands.Ward(Hand.Both, false);
                return;
            }
            if (Swung(blow.What))
            {
                if (frame == 0) { _view.Duel.BlowStarted(BlowIn(blow), SwingFrames * Frame, true); _hands.Brace(true); }
                if (frame != SwingFrames) return;
                _hands.Brace(false);
                _view.Duel.KnockedAside(BlowIn(blow));
                _hands.Deflect(blow.Hand, BlowIn(blow), Blade.BladeBase.position, Blade.BladeTip.position);
                return;
            }
            if (frame == StringFrames && blow.What == 'c') _hands.Bolt(right ? Hand.Left : Hand.Right, target, flight);
            if (frame == StringFrames && blow.What == 'x') _hands.Shape(blow.Hand, outwards, target, SweepFrames * Frame);
            if (frame != 0) return;
            switch (blow.What)
            {
                case 'w': _hands.Shape(blow.Hand, outwards, target, flight); break;
                case 'h': _hands.Shape(blow.Hand, inwards, target, flight); break;
                case 'u': _hands.Shape(blow.Hand, Slash.Up, target, flight); break;
                case 'd': _hands.Shape(blow.Hand, Slash.Down, target, flight); break;
                case 'L': _hands.Deflect(blow.Hand, Blow.Left); break;
                case 'R': _hands.Deflect(blow.Hand, Blow.Right); break;
                case 'O': _hands.Deflect(blow.Hand, Blow.Overhead); break;
                case 'B': _hands.Deflect(blow.Hand, Blow.Low); break;
                default:  _hands.Bolt(blow.Hand, target, flight); break;
            }
        }

        /// <summary>
        /// Plays each blow at sixty frames a second and keeps every frame: as a picture, on a sheet, and as a
        /// row of numbers. Also a still at full reach, with its fire and without.
        /// </summary>
        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Strikes_are_recorded_at_sixty_frames()
        {
            const int across = 6, down = 5, small = 640, low = 400;
            Build(StageQuality.Mac, FilmWidth, FilmHeight);
            _sheet = new Texture2D(small * across, low * down, TextureFormat.RGB24, false);
            var film = new Texture2D(FilmWidth, FilmHeight, TextureFormat.RGB24, false);
            var cell = new RenderTexture(small, low, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            string only = Environment.GetEnvironmentVariable(OnlyVariable), root = Path.Combine(_folder, "strikes");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(Path.Combine(root, "stills"));
            var wanted = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            Renderer[] fire = Array.FindAll(AllOfHands(), r => r.name != "Skin");
            Transform enemy = _view.Duel.Enemy.transform, chest = _view.Duel.Enemy.Body.Chest, head = _view.Eyes.Head;
            Vector3 stands = enemy.position;
            Vector3 Target() => chest.position + (head.position - chest.position).normalized * 0.24f;
            var table = new System.Text.StringBuilder("strike,frame,hand,left_part,left_wrist_x,left_wrist_y,left_wrist_z,left_shoulder_x,left_shoulder_y,left_shoulder_z,left_elbow_deg,left_wrist_bend_deg,"
                + "right_part,right_wrist_x,right_wrist_y,right_wrist_z,right_shoulder_x,right_shoulder_y,right_shoulder_z,right_elbow_deg,right_wrist_bend_deg,"
                + "camera_yaw,camera_pitch,camera_roll,fire_leaves,lands,fire_off_fist_deg,fire_way_x,fire_way_y,fire_way_z,target_x,target_y,target_z,"
                + "knuckles_x,knuckles_y,knuckles_z,knuckles_way_x,knuckles_way_y,knuckles_way_z,palm_x,palm_y,palm_z,palm_way_x,palm_way_y,palm_way_z,edge_x,edge_y,edge_z,edge_way_x,edge_way_y,edge_way_z\n");
            var covers = new System.Text.StringBuilder("strike,seconds_after_contact,seconds_to_next,watched,weapon_in_view,weapon_under_fire,weapon_under_fire_or_hands,chest_in_view,chest_under_fire,chest_under_fire_or_hands\n");
            Renderer[] hands = AllOfHands();
            yield return null;

            foreach (Blows blow in AllBlows())
            {
                if (wanted != null && !wanted.Contains(blow.Name)) continue;
                void Put()
                {
                    if (blow.Far) enemy.position = stands + Vector3.ProjectOnPlane(stands - head.position, Vector3.up).normalized * FarAway;
                    else enemy.position = stands;
                }
                void Go(float pace)
                {
                    _view.Advance(Frame * pace);
                    Put();
                    _hands.Advance(Frame * pace);
                }
                // The scene stops itself in a parry, and says what time its hands have meanwhile.
                void GoAsTheFight()
                {
                    float rules = _view.Advance(Frame);
                    Put();
                    _hands.Advance(_view.Duel.HandsHad, rules);
                }
                for (int i = 0; i < Settles; i++) Go(1f);
                if (blow.Leads)
                {
                    _hands.Bolt(Hand.Right, Target(), TapFrames * Frame);
                    for (int i = 0; i < LeadsFor; i++) Go(1f);
                }
                if (blow.What == 'p')
                {
                    _hands.Bolt(blow.Hand == Hand.Left ? Hand.Right : Hand.Left, Target(), TapFrames * Frame);
                    for (int i = 0; i < AfterStraight - Before; i++) Go(1f);
                }
                string frames = Path.Combine(root, blow.Name);
                Directory.CreateDirectory(frames);
                Quaternion looked = head.localRotation;
                int landed = _hands.Landed, loosed = _hands.Loosed, stopped = 0, still = -1, stood = 0, shown = Shown(blow);
                float flight = (blow.Far ? FarFrames : Sweeps(blow.What) ? SweepFrames : TapFrames) * Frame;
                Hand striking = blow.Hand;
                for (int i = -Before; i < shown; i++)
                {
                    Do(blow, i, Target(), flight);
                    if (i == StringFrames && blow.What == 'c') striking = blow.Hand == Hand.Left ? Hand.Right : Hand.Left;
                    if (Swung(blow.What) || Follows(blow.What) || blow.What == 'g') GoAsTheFight();
                    else Go(stopped-- > 0 ? HitStopPace : 1f);
                    bool lands = _hands.Landed != landed, leaves = _hands.Loosed != loosed;
                    if (lands)
                    {
                        // The fight holds the picture for a moment when a cast lands.
                        stopped = HitStopFrames;
                        _view.Duel.Enemy.React(ActorClips.For(Slash.Up), ActorClips.Guard, 0.7f);
                    }
                    (landed, loosed) = (_hands.Landed, _hands.Loosed);

                    CasterHands.Reading left = _hands.Read(Hand.Left), right = _hands.Read(Hand.Right), by = striking == Hand.Left ? left : right;
                    Vector3 turned = (Quaternion.Inverse(looked) * head.localRotation).eulerAngles, at = head.InverseTransformPoint(Target());
                    Vector3 way = leaves ? head.InverseTransformDirection(_hands.LooseWay) : Vector3.zero;
                    float off = leaves ? Vector3.Angle(way, by.FistWay) : 0f;
                    table.Append(FormattableString.Invariant($"{blow.Name},{i + 1},{striking},{Row(left)},{Row(right)},{Signed(turned.y):F2},{Signed(turned.x):F2},{Signed(turned.z):F2},{(leaves ? 1 : 0)},{(lands ? 1 : 0)},{(leaves ? off.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : "")},{way.x:F3},{way.y:F3},{way.z:F3},{at.x:F3},{at.y:F3},{at.z:F3},{Three(by.Knuckles)},{Three(by.FistWay)},{Three(by.Palm)},{Three(by.PalmWay)},{Three(by.Edge)},{Three(by.EdgeWay)}\n"));

                    yield return null;
                    Take(film, Path.Combine(frames, $"{i + Before:000}.jpg"));
                    if (Follows(blow.What) && i >= GuardMeets) covers.Append(Covered(film, blow, i, fire, hands));
                    int box = i + Before - (Before - 2);
                    if (box >= 0 && box < across * down)
                    {
                        Graphics.Blit(_target, cell);
                        RenderTexture.active = cell;
                        _sheet.ReadPixels(new Rect(0, 0, small, low), box % across * small, (down - 1 - box / across) * low, false);
                        RenderTexture.active = null;
                    }
                    // Two frames after full reach: the blow stands and its fire is out.
                    if (still >= 0 || i < 1 || by.Part != "stop" || ++stood < 3) continue;
                    still = i;
                    Take(film, Path.Combine(root, "stills", blow.Name + "_fire.jpg"));
                    Dim(fire, true);
                    Take(film, Path.Combine(root, "stills", blow.Name + "_bare.jpg"));
                    Dim(fire, false);
                }
                _sheet.Apply();
                File.WriteAllBytes(Path.Combine(root, blow.Name + ".png"), _sheet.EncodeToPNG());
            }
            File.WriteAllText(Path.Combine(root, "frames.csv"), table.ToString());
            File.WriteAllText(Path.Combine(root, "shield.csv"), covers.ToString());
            Object.Destroy(film);
            Object.Destroy(cell);
            CollectionAssert.IsEmpty(_errors);
        }

        private void Take(Texture2D film, string path)
        {
            Expose(film);
            File.WriteAllBytes(path, film.EncodeToJPG(90));
        }

        private void Expose(Texture2D film)
        {
            _view.Eyes.Camera.Render();
            RenderTexture.active = _target;
            film.ReadPixels(new Rect(0, 0, FilmWidth, FilmHeight), 0, 0, false);
            RenderTexture.active = null;
        }

        // ── Where a blow is met ───────────────────────────────────────────────

        private const float MostOff = 0.05f, LeastDeeper = 0.10f;       // of the picture's width; of the guard's size
        private const int   TellFrames = 42, RestsFor = 90, MetShown = 26, GuardUpFrames = 26, RestEvery = 9;
        private const int   MetWidth = 1280, MetHeight = 800, MetCellWidth = 640, MetCellHeight = 400;
        private static readonly int[] MetPictures = { 0, 1, 4, 7, 11, 17 };      // frames after the contact

        /// <summary>
        /// Every blow, blocked, blocked perfectly and parried by the fight's own hands: the light and the sparks must be on
        /// the blade, the claw as well, and the blade must not go through the guard. The rules land a blow between two
        /// frames, so each is played with the contact at two places between them. Then every two blows that follow each other
        /// in the Revenant's strings, the first one blocked: the second begins in that very moment, and must be known by its
        /// blade in time. Ends with the hands at rest.
        /// </summary>
        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator A_blow_is_met_where_the_blade_is()
        {
            Build(StageQuality.Mac, MetWidth, MetHeight);
            Object.Destroy(_hands.gameObject);
            yield return null;
            DuelStage duel = _view.Duel;
            _hands = duel.Hands;
            _hands.Hide(false);
            Transform eye = _view.Eyes.Head;
            float width = 2f * Mathf.Tan(_view.Eyes.Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * MetWidth / MetHeight;
            var blows = new[] { Blow.Left, Blow.Right, Blow.Overhead, Blow.Low, Blow.Thrust };
            var ways  = new[] { "ordinary", "perfect", "parried" };
            var late  = new[] { 0.2f, 0.9f };      // of a frame, that the contact is over as the rules land it
            var table = new System.Text.StringBuilder("way,blow,late,frame,light_off,claw_off,light_x,light_y,blade_hilt_x,blade_hilt_y,blade_point_x,blade_point_y,into_guard,clip,clip_time\n");
            var wrong = new List<string>();
            var cell  = new RenderTexture(MetCellWidth, MetCellHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _sheet = new Texture2D(MetCellWidth * MetPictures.Length, MetCellHeight * blows.Length, TextureFormat.RGB24, false);
            Texture2D sheet = _sheet;

            BladeLine Line() => new BladeLine(eye.InverseTransformPoint(Blade.BladeBase.position), eye.InverseTransformPoint(Blade.BladeTip.position));
            Vector2 InPicture(Vector3 at) => new Vector2(at.x, at.y) / at.z;
            float Off(Vector3 seen, in BladeLine blade) => Vector2.Distance(InPicture(seen), blade.NearestTo(InPicture(seen))) / width;
            void Cell(int column, int row)
            {
                _view.Eyes.Camera.Render();
                Graphics.Blit(_target, cell);
                RenderTexture.active = cell;
                sheet.ReadPixels(new Rect(0, 0, MetCellWidth, MetCellHeight), column * MetCellWidth, sheet.height - (row + 1) * MetCellHeight, false);
                RenderTexture.active = null;
            }

            foreach (string way in ways)
            {
                for (int b = 0; b < blows.Length; b++)
                foreach (float over in late)
                {
                    Blow blow = blows[b];
                    bool parried = way == "parried", drawn = over == late[0];
                    duel.Restore(Accent);
                    duel.Begin(0f);
                    for (int i = 0; i < RestsFor; i++) _view.Advance(Frame);
                    if (!parried) duel.PlayerGuards(true);
                    for (int i = 0; i < GuardUpFrames; i++) _view.Advance(Frame);
                    duel.BlowStarted(blow, (TellFrames - over) * Frame, true);
                    float before = 1f;
                    for (int i = 0; i < TellFrames; i++)
                    {
                        _view.Advance(Frame);
                        if (!parried && i > TellFrames - 4 && i < TellFrames - 1) before = Mathf.Min(before, _hands.OffGuard(Blade.BladeBase.position, Blade.BladeTip.position, 0f));
                    }
                    int caught = _hands.Catches, seen = 0, column = 0;
                    if (parried) duel.KnockedAside(blow);
                    else duel.BlowEnded(way == "perfect" ? BlowEnd.GuardedPerfectly : BlowEnd.Guarded);
                    float atContact = 0f;
                    for (int i = 0; i <= MetShown; i++)
                    {
                        if (i > 0) _view.Advance(Frame);
                        BladeLine blade = Line();
                        Vector3 light = eye.InverseTransformPoint(_hands.MetAt);
                        float into = parried ? 0f : _hands.OffGuard(Blade.BladeBase.position, Blade.BladeTip.position, 0f), claw = -1f;
                        if (parried)
                        {
                            claw = 0f;
                            foreach (Hand hand in blow == Blow.Left ? new[] { Hand.Left } : blow is Blow.Right or Blow.Thrust ? new[] { Hand.Right } : new[] { Hand.Left, Hand.Right })
                                claw = Mathf.Max(claw, Off(_hands.Read(hand).Claw, blade));
                        }
                        float off = Off(light, blade);
                        table.Append(FormattableString.Invariant($"{way},{blow},{over},{i},{off:F3},{claw:F3},{light.x / light.z:F3},{light.y / light.z:F3},{blade.Hilt.x:F3},{blade.Hilt.y:F3},{blade.Point.x:F3},{blade.Point.y:F3},{into:F2},{duel.Enemy.Clip},{duel.Enemy.ClipTime:F3}\n"));
                        if (i == 0) atContact = into;
                        // While the picture stands: two frames of a block, and of a parry from the moment the claw is there.
                        bool judged = parried ? _hands.Catches != caught && ++seen <= 2 : i <= 2;
                        if (judged && (!blade.Seen || off > MostOff)) wrong.Add(FormattableString.Invariant($"{way} {blow} +{i}: light {off:P1} off the blade"));
                        if (judged && claw > MostOff) wrong.Add(FormattableString.Invariant($"{way} {blow} +{i}: claw {claw:P1} off the blade"));
                        if (!parried && i <= MetShown / 2 && into < atContact - LeastDeeper) wrong.Add(FormattableString.Invariant($"{way} {blow} +{i}: the blade goes on into the guard, {into:F2} after {atContact:F2}"));
                        if (!drawn || column >= MetPictures.Length || i != MetPictures[column]) continue;
                        yield return null;
                        Cell(column++, b);
                    }
                    if (parried && _hands.Catches != caught + 1) wrong.Add($"parried {blow}: caught {_hands.Catches - caught} times");
                    if (!parried && blow != Blow.Low && before < -LeastDeeper) wrong.Add(FormattableString.Invariant($"{way} {blow}: {before:F2} through the guard before the contact"));
                    if (!parried) duel.PlayerGuards(false);
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(_folder, $"met_{way}.png"), sheet.EncodeToPNG());
            }

            void Ready()
            {
                duel.Restore(Accent);
                duel.Begin(0f);
                for (int i = 0; i < RestsFor; i++) _view.Advance(Frame);
                duel.PlayerGuards(true);
                for (int i = 0; i < GuardUpFrames; i++) _view.Advance(Frame);
            }
            Vector4 Shape()
            {
                Vector2 hilt = InPicture(eye.InverseTransformPoint(Blade.BladeBase.position)), point = InPicture(eye.InverseTransformPoint(Blade.BladeTip.position));
                return new Vector4(hilt.x, hilt.y, point.x, point.y);
            }
            // How the blade stands in the picture as each blow hangs gathered.
            var gathered = new Vector4[blows.Length];
            for (int b = 0; b < blows.Length; b++)
            {
                Ready();
                duel.BlowStarted(blows[b], TellFrames * Frame, true);
                for (int i = 0; i < TellFrames - GatheredBefore; i++) _view.Advance(Frame);
                gathered[b] = Shape();
                duel.PlayerGuards(false);
            }

            var links = new System.Text.StringBuilder("first,then,tell,known_from_frame,seconds_left,deepest_into_guard,fastest_point\n");
            int row = 0;
            foreach ((Blow first, Blow then, float written, float shortest) in Links())
            {
                foreach (float tell in new[] { written, shortest })
                {
                    Ready();
                    duel.BlowStarted(first, (TellFrames - late[0]) * Frame, true);
                    for (int i = 0; i < TellFrames; i++) _view.Advance(Frame);
                    duel.BlowEnded(BlowEnd.Guarded);
                    duel.BlowStarted(then, tell, then != Blow.Heavy);
                    float atContact = _hands.OffGuard(Blade.BladeBase.position, Blade.BladeTip.position, 0f), deepest = float.MaxValue, left = tell, knownLeft = 0f, fastest = 0f;
                    int known = -1, column = 0;
                    Vector3 point = Blade.BladeTip.position;
                    for (int i = 0; left > 0f && column < LinkPictures.Length + 1 && i < 100; i++)
                    {
                        if (i > 0) _view.Advance(Frame);
                        left = float.IsPositiveInfinity(duel.Enemy.UntilContact) ? 0f : duel.Enemy.UntilContact;
                        if (left > SwingSeconds)
                        {
                            float into = _hands.OffGuard(Blade.BladeBase.position, Blade.BladeTip.position, 0f);
                            if (i > LeavesWithin) deepest = Mathf.Min(deepest, into);
                            else if (into < atContact - LeastDeeper) wrong.Add(FormattableString.Invariant($"{first} then {then} in {tell:F2} s +{i}: the blade goes on into the guard, {into:F2} after {atContact:F2}"));
                            fastest = Mathf.Max(fastest, Vector3.Distance(point, Blade.BladeTip.position) / Frame);
                            point = Blade.BladeTip.position;
                            Vector4 shape = Shape();
                            int nearest = 0;
                            for (int b = 1; b < blows.Length; b++) if ((shape - gathered[b]).sqrMagnitude < (shape - gathered[nearest]).sqrMagnitude) nearest = b;
                            if (blows[nearest] != (then == Blow.Heavy ? Blow.Overhead : then)) known = -1;
                            else if (known < 0) (known, knownLeft) = (i, left);
                        }
                        if (tell != written || column >= LinkPictures.Length || i != LinkPictures[column]) continue;
                        yield return null;
                        Cell(column++, row % blows.Length);
                    }
                    links.Append(FormattableString.Invariant($"{first},{then},{tell:F3},{known},{knownLeft:F3},{deepest:F2},{fastest:F0}\n"));
                    if (deepest < -LeastDeeper) wrong.Add(FormattableString.Invariant($"{first} then {then} in {tell:F2} s: {deepest:F2} through the guard"));
                    // Less than that cannot be had from a warning that is no longer itself.
                    if (known < 0 || knownLeft < Mathf.Min(KnownFor, tell - KnownWithin)) wrong.Add(FormattableString.Invariant($"{first} then {then} in {tell:F2} s: known for {knownLeft:F2} s"));
                    duel.PlayerGuards(false);
                }
                if (++row % blows.Length != 0) continue;
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(_folder, $"met_then_another_{row / blows.Length}.png"), sheet.EncodeToPNG());
            }
            sheet.Apply();
            if (row % blows.Length != 0) File.WriteAllBytes(Path.Combine(_folder, $"met_then_another_{row / blows.Length + 1}.png"), sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(_folder, "met_links.csv"), links.ToString());

            duel.Restore(Accent);
            duel.Begin(0f);
            for (int i = 0; i < RestsFor; i++) _view.Advance(Frame);
            for (int n = 0; n < MetPictures.Length * blows.Length; n++)
            {
                for (int i = 0; i < RestEvery; i++) _view.Advance(Frame);
                yield return null;
                Cell(n % MetPictures.Length, n / MetPictures.Length);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_folder, "met_rest.png"), sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(_folder, "met.csv"), table.ToString());
            _hands = null;
            Object.Destroy(cell);
            CollectionAssert.IsEmpty(_errors);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private const int   GatheredBefore = 20, LeavesWithin = 4;      // frames before contact; until a blade that was stopped is off the guard
        private const float SwingSeconds = 0.20f, KnownFor = 0.35f, KnownWithin = 0.12f;      // before contact it falls; how long a blow must be known, and how soon in a short warning
        private static readonly int[] LinkPictures = { 1, 4, 6, 9, 12, 16 };

        /// <summary>The blows that follow a blocked one in the Revenant's strings, with their shortest warning as written and the shortest the rules can make of it.</summary>
        internal static List<(Blow first, Blow then, float written, float shortest)> Links()
        {
            EnemyDefinition enemy = EnemyRoster.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config/EnemyDefinitions.json"))).Get("ash_revenant");
            float quickest = Mathf.Min(GameConfig.WindupScaleByRating) * GameConfig.DifficultyTellLength / enemy.TempoFactor;
            var links = new List<(Blow first, Blow then, float written, float shortest)>();
            foreach (AttackPattern pattern in enemy.Strings)
            foreach (AttackPattern ending in new[] { pattern, pattern.Forked })
                for (int i = 1; ending != null && i < ending.Strikes.Length; i++)
                {
                    Strike a = ending.Strikes[i - 1], b = ending.Strikes[i];
                    if (a.Feint || a.Unblockable || b.Feint) continue;
                    Blow first = StageDuel.BlowOf(a.Side, false), then = StageDuel.BlowOf(b.Side, b.Unblockable);
                    float written = b.TelegraphSeconds;
                    int known = links.FindIndex(l => l.first == first && l.then == then);
                    if (known >= 0) { written = Mathf.Min(written, links[known].written); links.RemoveAt(known); }
                    // The rules never warn for less than that; a great blow is long enough never to come near it.
                    links.Add((first, then, written, b.Unblockable ? Mathf.Max(GameConfig.MinTellSeconds, written * quickest) : GameConfig.MinTellSeconds));
                }
            return links;
        }

        // ── What the shield hides ─────────────────────────────────────────────

        private const int   BladePoints = 24, ChestPoints = 5;       // along the blade; across the chest, both ways
        private const float HandHalf = 0.09f, FlameHalf = 0.12f;     // metres round the hand that throws, and round what it threw
        private const float ChestHalf = 0.16f, SeenChange = 0.10f;   // metres; the change of brightness, of 1, that counts as covered
        private static readonly Color Brightness = new Color(0.2126f, 0.7152f, 0.0722f);
        private readonly List<Vector2Int> _blade = new(), _chest = new();
        private readonly List<float> _with = new();

        // A thrown brand is read from the hand that throws it and then from its flame; every other blow from the blade.
        // The same instant drawn with the fire, without it and without the hands, and compared where the enemy's blade and
        // chest are. The film holds the first of the three already.
        private string Covered(Texture2D film, in Blows blow, int frame, Renderer[] fire, Renderer[] hands)
        {
            IActorBody body = _view.Duel.Enemy.Body;
            _blade.Clear();
            _chest.Clear();
            Transform eye = _view.Eyes.Head;
            void Round(List<Vector2Int> to, Vector3 at, float half)
            {
                for (int i = 0; i < ChestPoints * ChestPoints; i++) Spot(to, at + (eye.right * Across(i % ChestPoints) + eye.up * Across(i / ChestPoints)) * half);
            }
            string watched = "blade";
            int points = BladePoints;
            if (blow.What == '9')
            {
                FireBolt thrown = Array.Find(_view.GetComponentsInChildren<FireBolt>(), bolt => bolt.Flying);
                (watched, points) = (thrown != null ? "flame" : "hand", ChestPoints * ChestPoints);
                if (thrown != null) Round(_blade, thrown.transform.Find("Body").position, FlameHalf);
                else Round(_blade, _view.Duel.Enemy.OffHand.position, HandHalf);
            }
            else for (int i = 0; i < BladePoints; i++) Spot(_blade, Vector3.Lerp(body.BladeBase.position, body.BladeTip.position, i / (BladePoints - 1f)));
            Round(_chest, body.Chest.position, ChestHalf);
            _with.Clear();
            foreach (Vector2Int at in _blade) _with.Add(Bright(film, at));
            foreach (Vector2Int at in _chest) _with.Add(Bright(film, at));
            Dim(fire, true);
            Expose(film);
            (float blade, float chest) noFire = Changed(film);
            Dim(hands, true);
            Expose(film);
            (float blade, float chest) nothing = Changed(film);
            Dim(hands, false);
            float after = (frame - GuardMeets) * Frame, next = NextFrames * Frame - after;
            return FormattableString.Invariant($"{blow.Name},{after:F3},{next:F3},{watched},{_blade.Count / (float)points:F2},{noFire.blade:F2},{nothing.blade:F2},{_chest.Count / (float)(ChestPoints * ChestPoints):F2},{noFire.chest:F2},{nothing.chest:F2}\n");
        }

        private static float Across(int i) => i / (ChestPoints - 1f) * 2f - 1f;
        private static float Bright(Texture2D film, Vector2Int at) { Color c = film.GetPixel(at.x, at.y); return c.r * Brightness.r + c.g * Brightness.g + c.b * Brightness.b; }

        private void Spot(List<Vector2Int> to, Vector3 world)
        {
            Vector3 at = _view.Eyes.Camera.WorldToViewportPoint(world);
            if (at.z > 0f && at.x >= 0f && at.x < 1f && at.y >= 0f && at.y < 1f) to.Add(new Vector2Int((int)(at.x * FilmWidth), (int)(at.y * FilmHeight)));
        }

        private (float blade, float chest) Changed(Texture2D film)
        {
            int blade = 0, chest = 0;
            for (int i = 0; i < _blade.Count; i++) if (Mathf.Abs(Bright(film, _blade[i]) - _with[i]) > SeenChange) blade++;
            for (int i = 0; i < _chest.Count; i++) if (Mathf.Abs(Bright(film, _chest[i]) - _with[_blade.Count + i]) > SeenChange) chest++;
            return (blade / (float)Mathf.Max(1, _blade.Count), chest / (float)Mathf.Max(1, _chest.Count));
        }

        private static string Three(Vector3 v) => FormattableString.Invariant($"{v.x:F4},{v.y:F4},{v.z:F4}");
        private static float Signed(float degrees) => degrees > 180f ? degrees - 360f : degrees;

        private static string Row(in CasterHands.Reading r)
            => FormattableString.Invariant($"{r.Part},{r.Wrist.x:F4},{r.Wrist.y:F4},{r.Wrist.z:F4},{r.Shoulder.x:F4},{r.Shoulder.y:F4},{r.Shoulder.z:F4},{r.Elbow:F1},{r.Bend:F1}");

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Moments_are_drawn_full_size()
        {
            string asked = Environment.GetEnvironmentVariable(FullVariable);
            if (string.IsNullOrEmpty(asked)) Assert.Ignore("No moment was asked for.");
            Build(StageQuality.Mac, FullWidth, FullHeight);
            _sheet = new Texture2D(FullWidth, FullHeight, TextureFormat.RGB24, false);
            var due = new List<(float At, string Name)>();
            foreach (string moment in asked.Split(','))
            {
                string[] parts = moment.Split(':');
                foreach (CasterHandsDemo.Beat beat in _demo.Beats)
                    if (beat.Label == parts[0]) due.Add((beat.At + float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture), $"full_{parts[0]}_{parts[1]}"));
            }
            due.Sort((a, b) => a.At.CompareTo(b.At));
            yield return null;
            for (int i = 0; i < 60; i++) Step(false);
            foreach ((float at, string name) in due)
            {
                while (_demo.Clock < at) Step(true);
                yield return null;
                _view.Eyes.Camera.Render();
                Save(name);
            }
            CollectionAssert.IsEmpty(_errors);
        }

        [UnityTest, Timeout(TimeoutMs)]
        public IEnumerator Frames_are_timed_and_allocate_nothing([Values("phone", "mac")] string level)
        {
            bool phone = level == "phone";
            Build(phone ? StageQuality.Phone : StageQuality.Mac, phone ? PhoneWidth : FullWidth, phone ? PhoneHeight : FullHeight);
            _sheet = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            yield return null;
            for (int i = 0; i < 30; i++) Step(false);
            Renderer[] swarm = Named("Swarm"), skin = Named("Skin"), rest = Others();
            var code = new List<double>();
            var parts = new[] { "all", "no flames", "no skin", "no shapes or sparks", "none" };
            var times = new List<double>[parts.Length];
            for (int i = 0; i < parts.Length; i++) times[i] = new List<double>();
            var table = new System.Text.StringBuilder("clock,code," + string.Join(",", parts) + "\n");
            var clock = new Stopwatch();
            var now = new double[parts.Length];
            long allocated = 0;
            for (int i = 0; i < TimedFrames; i++)
            {
                _view.Advance(Frame);
                _demo.Tick(_hands, Frame);
                long before = GC.GetAllocatedBytesForCurrentThread();
                clock.Restart();
                _hands.Advance(Frame);
                code.Add(clock.Elapsed.TotalMilliseconds);
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                yield return null;
                // Every part left out in turn, on the same picture, starting with another one each time:
                // whatever else this machine is doing then falls on all of them alike.
                for (int j = 0; j < parts.Length; j++)
                {
                    int part = (i + j) % parts.Length;
                    Dim(swarm, part == 1 || part == 4);
                    Dim(skin, part == 2 || part == 4);
                    Dim(rest, part == 3 || part == 4);
                    now[part] = Draw(clock);
                    times[part].Add(now[part]);
                }
                Dim(swarm, false); Dim(skin, false); Dim(rest, false);
                table.Append($"{_demo.Clock:F2},{code[i]:F2}");
                foreach (double t in now) table.Append($",{t:F2}");
                table.Append('\n');
                if (i == 90) { Draw(clock); Save($"{level}_full"); }
            }
            File.WriteAllText(Path.Combine(_folder, level + "_frames.csv"), table.ToString());
            string line = $"{level}: {_target.width}x{_target.height}, code {At(code, 0.5):F2} ms median, {At(code, 0.95):F2} at 95%, {allocated / TimedFrames} bytes a frame (in the Editor)";
            for (int i = 0; i < parts.Length; i++) line += $"\n  {parts[i],-20} {At(times[i], 0.5):F2} ms median, {At(times[i], 0.95):F2} at 95%";
            Debug.Log("[Caster] " + line);
            File.AppendAllText(Path.Combine(_folder, "report.txt"), line + "\n");
            CollectionAssert.IsEmpty(_errors);
        }

        // ── Tools ─────────────────────────────────────────────────────────────

        private Renderer[] Named(string name) => Array.FindAll(AllOfHands(), r => r.name == name);
        private Renderer[] Others() => Array.FindAll(AllOfHands(), r => r.name != "Swarm" && r.name != "Skin");

        private Renderer[] AllOfHands()
        {
            var all = new List<Renderer>(_hands.GetComponentsInChildren<Renderer>(true));
            all.AddRange(_view.Eyes.Head.Find("Arms").GetComponentsInChildren<Renderer>(true));
            return all.ToArray();
        }

        // Left out of the picture without being switched off, which would cost time of its own.
        private static void Dim(Renderer[] parts, bool dim)
        {
            foreach (Renderer part in parts) part.forceRenderingOff = dim;
        }

        private double Draw(Stopwatch clock)
        {
            clock.Restart();
            _view.Eyes.Camera.Render();
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);     // waits for the graphics card
            RenderTexture.active = null;
            return clock.Elapsed.TotalMilliseconds;
        }

        private void Shoot(int cell)
        {
            _view.Eyes.Camera.Render();
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, CellWidth, CellHeight), cell % Columns * CellWidth, (Rows - 1 - cell / Columns) * CellHeight, false);
            RenderTexture.active = null;
        }

        private void Save(string name)
        {
            RenderTexture.active = _target;
            _sheet.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            RenderTexture.active = null;
            _sheet.Apply();
            File.WriteAllBytes(Path.Combine(_folder, name + ".png"), _sheet.EncodeToPNG());
        }

        private static double At(List<double> values, double share)
        {
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];
        }
    }
}
