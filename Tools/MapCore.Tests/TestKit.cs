using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MapCore.Tests
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class TestAttribute : Attribute
    {
    }

    internal sealed class TestFailureException : Exception
    {
        public TestFailureException(string message) : base(message)
        {
        }
    }

    internal static class Assert
    {
        public static void True(bool condition, string message = null)
        {
            if (!condition)
            {
                throw new TestFailureException(message ?? "Expected condition to be true.");
            }
        }

        public static void False(bool condition, string message = null)
        {
            if (condition)
            {
                throw new TestFailureException(message ?? "Expected condition to be false.");
            }
        }

        public static void Equal<T>(T expected, T actual, string message = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Expected <" + Format(expected) + "> but got <" + Format(actual) + ">.");
            }
        }

        public static void NotEqual<T>(T unexpected, T actual, string message = null)
        {
            if (EqualityComparer<T>.Default.Equals(unexpected, actual))
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Did not expect <" + Format(actual) + ">.");
            }
        }

        public static void SequenceEqual<T>(
            IEnumerable<T> expected,
            IEnumerable<T> actual,
            string message = null)
        {
            List<T> expectedList = expected.ToList();
            List<T> actualList = actual.ToList();
            if (expectedList.Count != actualList.Count ||
                !expectedList.SequenceEqual(actualList))
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Expected [" + string.Join(", ", expectedList.Select(Format)) + "] but got [" +
                    string.Join(", ", actualList.Select(Format)) + "].");
            }
        }

        public static void Contains<T>(IEnumerable<T> collection, T item, string message = null)
        {
            if (!collection.Contains(item))
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Expected collection to contain <" + Format(item) + ">.");
            }
        }

        public static void DoesNotContain<T>(IEnumerable<T> collection, T item, string message = null)
        {
            if (collection.Contains(item))
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Did not expect collection to contain <" + Format(item) + ">.");
            }
        }

        public static void Count<T>(int expected, IEnumerable<T> collection, string message = null)
        {
            int actual = collection.Count();
            if (actual != expected)
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Expected count " + expected + " but got " + actual + ".");
            }
        }

        public static void Empty<T>(IEnumerable<T> collection, string message = null)
        {
            Count(0, collection, message);
        }

        public static TException Throws<TException>(Action action, string message = null)
            where TException : Exception
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }
            try
            {
                action();
            }
            catch (TException expected)
            {
                return expected;
            }
            catch (Exception other)
            {
                throw new TestFailureException(
                    (message == null ? string.Empty : message + " ") +
                    "Expected " + typeof(TException).Name + " but got " + other.GetType().Name +
                    ": " + other.Message);
            }
            throw new TestFailureException(
                (message == null ? string.Empty : message + " ") +
                "Expected " + typeof(TException).Name + " but nothing was thrown.");
        }

        public static void Null(object value, string message = null)
        {
            if (value != null)
            {
                throw new TestFailureException(message ?? "Expected null.");
            }
        }

        public static void NotNull(object value, string message = null)
        {
            if (value == null)
            {
                throw new TestFailureException(message ?? "Expected non-null.");
            }
        }

        private static string Format<T>(T value)
        {
            return value == null ? "null" : value.ToString();
        }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : null;
            List<MethodInfo> tests = typeof(Program).Assembly
                .GetTypes()
                .SelectMany(type => type.GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                .Where(method => method.GetCustomAttribute<TestAttribute>() != null)
                .OrderBy(method => method.DeclaringType.FullName, StringComparer.Ordinal)
                .ThenBy(method => method.Name, StringComparer.Ordinal)
                .ToList();

            int passed = 0;
            int failed = 0;
            foreach (MethodInfo test in tests)
            {
                string name = test.DeclaringType.Name + "." + test.Name;
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                try
                {
                    test.Invoke(null, null);
                    passed++;
                    Console.WriteLine("PASS " + name);
                }
                catch (TargetInvocationException invocation)
                {
                    failed++;
                    Exception inner = invocation.InnerException ?? invocation;
                    Console.WriteLine("FAIL " + name);
                    Console.WriteLine("     " + inner.GetType().Name + ": " + inner.Message);
                }
                catch (Exception exception)
                {
                    failed++;
                    Console.WriteLine("FAIL " + name);
                    Console.WriteLine("     " + exception.GetType().Name + ": " + exception.Message);
                }
            }

            Console.WriteLine();
            Console.WriteLine("Passed: " + passed + ", Failed: " + failed);
            if (passed + failed == 0)
            {
                Console.WriteLine("No tests matched.");
                return 2;
            }
            return failed == 0 ? 0 : 1;
        }
    }
}
