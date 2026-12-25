// ตัวรันเทสต์แบบง่าย: หาเมธอดที่มี [Test] แล้วรันทีละตัว รายงานผล
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.TestHost
{
    public static class Runner
    {
        public static int Main(string[] args)
        {
            string root = args.Length > 0 ? args[0] : FindProjectRoot();
            UnityHost.ProjectRoot = root;
            Directory.CreateDirectory(Application.persistentDataPath);
            UnityHost.ScratchDirectory = Path.Combine(Application.persistentDataPath, "scratch");
            Directory.CreateDirectory(UnityHost.ScratchDirectory);

            string filter = args.Length > 1 ? args[1] : null;
            Assembly assembly = typeof(Runner).Assembly;
            var failures = new List<string>();
            int passed = 0;
            var watch = Stopwatch.StartNew();

            foreach (Type type in assembly.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                MethodInfo[] tests = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .Where(method => method.GetCustomAttribute<TestAttribute>() != null || method.GetCustomAttributes<TestCaseAttribute>().Any())
                    .OrderBy(method => method.Name, StringComparer.Ordinal).ToArray();
                if (tests.Length == 0) continue;
                if (filter != null && !type.Name.Contains(filter)) continue;

                MethodInfo setup = type.GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(method => method.GetCustomAttribute<SetUpAttribute>() != null);
                MethodInfo teardown = type.GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(method => method.GetCustomAttribute<TearDownAttribute>() != null);
                foreach (MethodInfo test in tests)
                {
                    object[][] cases = test.GetCustomAttributes<TestCaseAttribute>().Select(attribute => attribute.Arguments).ToArray();
                    if (cases.Length == 0) cases = new object[][] { null };
                    foreach (object[] arguments in cases)
                    {
                    string name = type.Name + "." + test.Name + (arguments == null ? "" : "(" + string.Join(", ", arguments.Select(a => a == null ? "null" : a.ToString())) + ")");
                    try
                    {
                        object instance = Activator.CreateInstance(type);
                        setup?.Invoke(instance, null);
                        test.Invoke(instance, arguments);
                        teardown?.Invoke(instance, null);
                        passed++;
                    }
                    catch (Exception ex)
                    {
                        Exception inner = ex is TargetInvocationException invocation && invocation.InnerException != null ? invocation.InnerException : ex;
                        failures.Add(name + "\n    " + inner.GetType().Name + ": " + inner.Message.Replace("\n", "\n    "));
                    }
                    }
                }
            }

            watch.Stop();
            foreach (string failure in failures) Console.WriteLine("FAILED " + failure);
            Console.WriteLine();
            Report(failures.Count, passed, watch.ElapsedMilliseconds);
            return failures.Count == 0 ? 0 : 1;
        }

        static void Report(int failed, int passed, long milliseconds)
        {
            Console.WriteLine(failed == 0
                ? "Passed! - Failed: 0, Passed: " + passed + ", Total: " + (passed + failed) + " (" + milliseconds + " ms)"
                : "Failed! - Failed: " + failed + ", Passed: " + passed + ", Total: " + (passed + failed) + " (" + milliseconds + " ms)");
        }

        static string FindProjectRoot()
        {
            string directory = Directory.GetCurrentDirectory();
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "HollowChoir"))) directory = Path.GetDirectoryName(directory);
            return directory ?? Directory.GetCurrentDirectory();
        }
    }
}
