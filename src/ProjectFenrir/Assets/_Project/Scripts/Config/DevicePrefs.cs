namespace Fenrir.Config
{
    /// <summary>
    /// The names under which small things are kept in PlayerPrefs. All of them go through here so the
    /// automated playthrough can use a set of its own and never meet a real player's.
    /// </summary>
    internal static class DevicePrefs
    {
        internal static string Prefix = "";

        internal static string Key(string name) => Prefix + name;
    }
}
