#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Fenrir.Stage
{
    /// <summary>
    /// The game's own mix, taken frame by frame in step with the pictures and written as a WAV. Only
    /// what sounds while pictures are taken is kept, so the two stay together.
    /// </summary>
    internal sealed class StageRecordSound : IDisposable
    {
        private const int HeadBytes = 44, BytesEach = 2, StereoChannels = 2;

        private readonly BinaryWriter _file;
        private readonly int _channels, _hertz;
        private int _bytes;

        public StageRecordSound(string path, int rate)
        {
            _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : StereoChannels;
            _hertz    = AudioSettings.outputSampleRate;
            _file     = new BinaryWriter(File.Create(path));
            _file.Write(new byte[HeadBytes]);
            AudioRenderer.Start();
        }

        /// <summary>Call once every frame, wanted or not: what is not taken piles up.</summary>
        public void Take(bool keep)
        {
            int count = AudioRenderer.GetSampleCountForCaptureFrame() * _channels;
            using var samples = new NativeArray<float>(count, Allocator.Temp);
            if (!AudioRenderer.Render(samples) || !keep) return;
            foreach (float sample in samples) _file.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
            _bytes += count * BytesEach;
        }

        public void Dispose()
        {
            AudioRenderer.Stop();
            _file.Seek(0, SeekOrigin.Begin);
            void Word(string four) { foreach (char c in four) _file.Write((byte)c); }
            Word("RIFF"); _file.Write(HeadBytes - 8 + _bytes); Word("WAVE");
            Word("fmt "); _file.Write(16); _file.Write((short)1); _file.Write((short)_channels); _file.Write(_hertz);
            _file.Write(_hertz * _channels * BytesEach); _file.Write((short)(_channels * BytesEach)); _file.Write((short)(BytesEach * 8));
            Word("data"); _file.Write(_bytes);
            _file.Dispose();
        }
    }
}
#endif
