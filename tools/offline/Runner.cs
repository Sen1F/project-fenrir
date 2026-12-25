using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public static class OfflineTestRunner
{
    public static int Main(string[] args)
    {
        string filter = args.Length > 0 ? args[0] : null;
        int passed = 0;
        var failures = new List<string>();

        var fixtures = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract &&
                        t.GetMethods().Any(m => m.IsDefined(typeof(TestAttribute)) || m.IsDefined(typeof(TestCaseAttribute))))
            .OrderBy(t => t.FullName);

        foreach (Type fixture in fixtures)
        {
            if (filter != null && !fixture.Name.Contains(filter)) continue;

            MethodInfo[] methods  = fixture.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            MethodInfo   setUp    = methods.FirstOrDefault(m => m.IsDefined(typeof(SetUpAttribute)));
            MethodInfo   tearDown = methods.FirstOrDefault(m => m.IsDefined(typeof(TearDownAttribute)));
            int before = passed + failures.Count;

            foreach (MethodInfo method in methods.OrderBy(m => m.Name))
            {
                var cases = new List<object[]>();
                if (method.IsDefined(typeof(TestAttribute))) cases.Add(Array.Empty<object>());
                foreach (TestCaseAttribute testCase in method.GetCustomAttributes<TestCaseAttribute>())
                    cases.Add(testCase.Arguments);

                foreach (object[] arguments in cases)
                {
                    string name = $"{fixture.Name}.{method.Name}" +
                                  (arguments.Length > 0 ? $"({string.Join(", ", arguments)})" : "");
                    try
                    {
                        object instance = Activator.CreateInstance(fixture);
                        setUp?.Invoke(instance, null);
                        try { method.Invoke(instance, Convert(arguments, method)); }
                        finally { tearDown?.Invoke(instance, null); }
                        passed++;
                    }
                    catch (TargetInvocationException ex)
                    {
                        Exception inner = ex.InnerException ?? ex;
                        failures.Add($"{name}\n      {inner.GetType().Name}: {inner.Message}");
                    }
                }
            }

            Console.WriteLine($"{fixture.Name,-34} {passed + failures.Count - before} tests");
        }

        Console.WriteLine();
        foreach (string failure in failures) Console.WriteLine("FAIL  " + failure);
        Console.WriteLine($"{passed} passed, {failures.Count} failed");
        return failures.Count == 0 ? 0 : 1;
    }

    private static object[] Convert(object[] arguments, MethodInfo method)
    {
        ParameterInfo[] parameters = method.GetParameters();
        var converted = new object[arguments.Length];
        for (int i = 0; i < arguments.Length; i++)
        {
            Type target = parameters[i].ParameterType;
            converted[i] = arguments[i] == null || target.IsInstanceOfType(arguments[i]) || target.IsEnum
                ? arguments[i]
                : System.Convert.ChangeType(arguments[i], target);
        }
        return converted;
    }
}
