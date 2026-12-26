#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Fenrir.Stage
{
    /// <summary>
    /// Pictures of a running game, as JPEG files, without holding it up: the graphics card hands them
    /// over when it is done with them and other threads pack them.
    /// </summary>
    internal sealed class StagePicture
    {
        private const int AtOnce = 8;
        private const GraphicsFormat Format = GraphicsFormat.R8G8B8A8_SRGB;

        private readonly SemaphoreSlim _room = new(AtOnce);
        private readonly List<Task> _packing = new();
        private RenderTexture _whole, _small, _single;
        private int  _asked;
        private long _bytes;

        public long Bytes => Interlocked.Read(ref _bytes);
        /// <summary>The last thing that went wrong; empty if nothing did.</summary>
        public volatile string Trouble = "";

        /// <summary>All that is on the screen, bars included, at this width. Only at the end of a frame.</summary>
        public void Screen(string path, int wide, int quality)
        {
            int high = Mathf.RoundToInt(wide * UnityEngine.Screen.height / (float)UnityEngine.Screen.width);
            high -= high % 2;       // a film cannot have an odd line
            Fit(ref _whole, UnityEngine.Screen.width, UnityEngine.Screen.height);
            Fit(ref _small, wide, high);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(_whole);
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(_whole, _small, new Vector2(1f, -1f), new Vector2(0f, 1f));
            else Graphics.Blit(_whole, _small);
            Save(_small, path, quality);
        }

        private static void Fit(ref RenderTexture texture, int wide, int high)
        {
            if (texture != null && texture.width == wide && texture.height == high) return;
            if (texture != null) texture.Release();
            texture = new RenderTexture(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        }

        /// <param name="tones">What each brightness becomes, or null to leave it.</param>
        public void Save(RenderTexture from, string path, int quality, byte[] tones = null)
        {
            if (_asked >= AtOnce) AsyncGPUReadback.WaitAllRequests();
            _asked++;
            // Of a target with several samples a pixel the raw samples would be handed over, side by side.
            if (from.antiAliasing > 1)
            {
                Fit(ref _single, from.width, from.height);
                Graphics.Blit(from, _single);
                from = _single;
            }
            uint wide = (uint)from.width, high = (uint)from.height;
            AsyncGPUReadback.Request(from, 0, Format, answer =>
            {
                _asked--;
                if (answer.hasError) { Trouble = $"{Path.GetFileName(path)} could not be read back."; return; }
                byte[] pixels = answer.GetData<byte>().ToArray();
                _room.Wait();
                _packing.RemoveAll(task => task.IsCompleted);
                _packing.Add(Task.Run(() => Pack(pixels, wide, high, path, quality, tones)));
            });
        }

        private void Pack(byte[] pixels, uint wide, uint high, string path, int quality, byte[] tones)
        {
            try
            {
                if (pixels.Length != wide * high * 4) throw new InvalidDataException($"{Path.GetFileName(path)} came back as {pixels.Length} bytes, not {wide}x{high} pixels.");
                if (tones != null) for (int i = 0; i < pixels.Length; i++) pixels[i] = tones[pixels[i]];
                byte[] packed = ImageConversion.EncodeArrayToJPG(pixels, Format, wide, high, 0, quality);
                File.WriteAllBytes(path, packed);
                Interlocked.Add(ref _bytes, packed.Length);
            }
            catch (Exception ex) { Trouble = ex.Message; }
            finally { _room.Release(); }
        }

        /// <summary>Waits until every picture is on the disk.</summary>
        public void Finish()
        {
            AsyncGPUReadback.WaitAllRequests();
            Task.WaitAll(_packing.ToArray());
        }
    }
}
#endif
