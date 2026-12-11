// Minimal stand-ins for the few UnityEngine members the engine-free game logic touches,
// so that logic and its tests can execute outside the Editor. Never compiled by Unity.
using System;

namespace UnityEngine
{
    public static class Debug
    {
        public static bool isDebugBuild => true;
        public static void Log(object message) { }
        public static void LogWarning(object message) => Console.WriteLine("  [warn] " + message);
        public static void LogError(object message)   => Console.WriteLine("  [error] " + message);
    }

    public static class Mathf
    {
        public static float Pow(float a, float b)  => (float)Math.Pow(a, b);
        public static float Max(float a, float b)  => Math.Max(a, b);
        public static float Min(float a, float b)  => Math.Min(a, b);
        public static float Abs(float a)           => Math.Abs(a);
        public static float Clamp(float v, float lo, float hi) => Math.Clamp(v, lo, hi);
        public static float Clamp01(float v)       => Math.Clamp(v, 0f, 1f);
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }

    public interface ISerializationCallbackReceiver
    {
        void OnBeforeSerialize();
        void OnAfterDeserialize();
    }
}
