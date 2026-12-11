// A small subset of the NUnit API, enough to execute the EditMode tests outside the Editor.
// The real suite still runs under Unity Test Runner with real NUnit; this only removes the
// need for an Editor licence to exercise engine-free logic.
using System;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class SetUpAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class TearDownAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Class)]  public sealed class TestFixtureAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        public object[] Arguments { get; }
        public TestCaseAttribute(params object[] arguments) => Arguments = arguments ?? new object[] { null };
    }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public delegate void TestDelegate();

    public static class Assert
    {
        private static void Fail(string detail, string message)
            => throw new AssertionException(string.IsNullOrEmpty(message) ? detail : $"{message} ({detail})");

        public static void AreEqual(object expected, object actual, string message = null)
        {
            if (!Equals(expected, actual)) Fail($"expected <{expected}> but was <{actual}>", message);
        }

        public static void AreEqual(float expected, float actual, float delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta) Fail($"expected <{expected}> +/-{delta} but was <{actual}>", message);
        }

        public static void AreEqual(double expected, double actual, double delta, string message = null)
        {
            if (Math.Abs(expected - actual) > delta) Fail($"expected <{expected}> +/-{delta} but was <{actual}>", message);
        }

        public static void AreNotEqual(object expected, object actual, string message = null)
        {
            if (Equals(expected, actual)) Fail($"did not expect <{actual}>", message);
        }

        public static void IsTrue(bool condition, string message = null)  { if (!condition) Fail("expected true", message); }
        public static void IsFalse(bool condition, string message = null) { if (condition)  Fail("expected false", message); }
        public static void IsNull(object value, string message = null)    { if (value != null) Fail($"expected null but was <{value}>", message); }
        public static void IsNotNull(object value, string message = null) { if (value == null) Fail("expected non-null", message); }

        public static void Greater<T>(T a, T b, string message = null) where T : IComparable<T>
        { if (a.CompareTo(b) <= 0) Fail($"expected <{a}> greater than <{b}>", message); }
        public static void GreaterOrEqual<T>(T a, T b, string message = null) where T : IComparable<T>
        { if (a.CompareTo(b) < 0) Fail($"expected <{a}> at least <{b}>", message); }
        public static void Less<T>(T a, T b, string message = null) where T : IComparable<T>
        { if (a.CompareTo(b) >= 0) Fail($"expected <{a}> less than <{b}>", message); }
        public static void LessOrEqual<T>(T a, T b, string message = null) where T : IComparable<T>
        { if (a.CompareTo(b) > 0) Fail($"expected <{a}> at most <{b}>", message); }

        public static T Throws<T>(TestDelegate code, string message = null) where T : Exception
        {
            try { code(); }
            catch (T expected) { return expected; }
            catch (Exception other) { Fail($"expected {typeof(T).Name} but got {other.GetType().Name}: {other.Message}", message); }
            Fail($"expected {typeof(T).Name} but nothing was thrown", message);
            return null;
        }

        public static void DoesNotThrow(TestDelegate code, string message = null)
        {
            try { code(); }
            catch (Exception ex) { Fail($"unexpected {ex.GetType().Name}: {ex.Message}", message); }
        }
    }
}
