using Fenrir.Config;
using UnityEngine;

namespace Fenrir.Presentation
{
    /// <summary>
    /// For players whom a moving view makes unwell. A property of the device, not of the run, so it lives
    /// in PlayerPrefs and not in the save. Nothing the player has to read is lost with it.
    /// </summary>
    public static class ComfortSettings
    {
        public const string ViewKey = "fenrir_view_moves";
        private const int   Still = 0, Moving = 1;
        private const float StillShare = 0.15f;

        // Kept in memory because every blow asks.
        private static bool? _viewMoves;

        /// <summary>Blows given and taken knock the view about.</summary>
        public static bool ViewMoves
        {
            get => _viewMoves ??= PlayerPrefs.GetInt(DevicePrefs.Key(ViewKey), Moving) != Still;
            set
            {
                _viewMoves = value;
                PlayerPrefs.SetInt(DevicePrefs.Key(ViewKey), value ? Moving : Still);
                PlayerPrefs.Save();
            }
        }

        /// <summary>How much of a knock or a shake is shown.</summary>
        public static float ViewShare => ViewMoves ? 1f : StillShare;
    }
}
