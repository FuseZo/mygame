// NUnit เท่าที่เทสต์ของโปรเจกต์นี้ใช้: [Test], [SetUp], Assert.That แบบ constraint และ Assert.Throws
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TestCaseAttribute : Attribute
    {
        public object[] Arguments { get; }
        public TestCaseAttribute(params object[] arguments) { Arguments = arguments; }
    }
    [AttributeUsage(AttributeTargets.Method)] public sealed class SetUpAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class TearDownAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Class)] public sealed class TestFixtureAttribute : Attribute { }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    public abstract class Constraint
    {
        public abstract bool Matches(object actual);
        public abstract string Describe();
        public ConstraintJoin And => new ConstraintJoin(this, true);
        public ConstraintJoin Or => new ConstraintJoin(this, false);
        public Constraint Within(double tolerance) => new WithinConstraint(this, tolerance);
    }

    /// <summary>Is.GreaterThan(0).And.LessThan(1) และ Does.Contain("a").Or.Contain("b")</summary>
    public sealed class ConstraintJoin
    {
        readonly Constraint _left;
        readonly bool _both;
        public ConstraintJoin(Constraint left, bool both) { _left = left; _both = both; }
        public Constraint EqualTo(object expected) => Join(Is.EqualTo(expected));
        public Constraint SameAs(object expected) => Join(Is.SameAs(expected));
        public Constraint GreaterThan(object expected) => Join(Is.GreaterThan(expected));
        public Constraint GreaterThanOrEqualTo(object expected) => Join(Is.GreaterThanOrEqualTo(expected));
        public Constraint LessThan(object expected) => Join(Is.LessThan(expected));
        public Constraint LessThanOrEqualTo(object expected) => Join(Is.LessThanOrEqualTo(expected));
        public Constraint Contain(object expected) => Join(Does.Contain(expected));
        public Constraint Contains(object expected) => Join(Does.Contain(expected));
        public Constraint StartWith(string expected) => Join(Does.StartWith(expected));
        public Constraint EndWith(string expected) => Join(Does.EndWith(expected));
        public Constraint Empty => Join(Is.Empty);
        public Constraint Null => Join(Is.Null);
        public Constraint True => Join(Is.True);
        public Constraint False => Join(Is.False);
        public Constraint Zero => Join(Is.Zero);
        public Constraint Within(double tolerance) => _left.Within(tolerance);
        Constraint Join(Constraint right) => new BothConstraint(_left, right, _both);
    }

    /// <summary>ยอมให้ต่างกันได้ไม่เกิน tolerance ใช้กับตัวเลข</summary>
    sealed class WithinConstraint : Constraint
    {
        readonly Constraint _inner;
        readonly double _tolerance;
        public WithinConstraint(Constraint inner, double tolerance) { _inner = inner; _tolerance = tolerance; }

        public override bool Matches(object actual)
        {
            var equal = _inner as EqualConstraint;
            if (equal == null) return _inner.Matches(actual);
            if (actual == null || equal.Expected == null) return false;
            try
            {
                return Math.Abs(Convert.ToDouble(actual, CultureInfo.InvariantCulture) - Convert.ToDouble(equal.Expected, CultureInfo.InvariantCulture)) <= _tolerance;
            }
            catch (Exception)
            {
                return _inner.Matches(actual);
            }
        }

        public override string Describe() => _inner.Describe() + " +-" + _tolerance.ToString(CultureInfo.InvariantCulture);
    }

    sealed class BothConstraint : Constraint
    {
        readonly Constraint _left, _right;
        readonly bool _both;
        public BothConstraint(Constraint left, Constraint right, bool both) { _left = left; _right = right; _both = both; }
        public override bool Matches(object actual) => _both ? _left.Matches(actual) && _right.Matches(actual) : _left.Matches(actual) || _right.Matches(actual);
        public override string Describe() => _left.Describe() + (_both ? " and " : " or ") + _right.Describe();
    }

    public sealed class NotConstraint : Constraint
    {
        readonly Constraint _inner;
        public NotConstraint(Constraint inner) { _inner = inner; }
        public override bool Matches(object actual) => !_inner.Matches(actual);
        public override string Describe() => "not " + _inner.Describe();
    }

    public static class Is
    {
        public static Constraint True => new PredicateConstraint("True", value => value is bool b && b);
        public static Constraint False => new PredicateConstraint("False", value => value is bool b && !b);
        public static Constraint Zero => new EqualConstraint(0);
        public static Constraint Empty => new PredicateConstraint("Empty", value => value != null && (value is IEnumerable list ? !list.Cast<object>().Any() : value is string s && s.Length == 0));
        public static Constraint Null => new PredicateConstraint("null", value => value == null);
        public static Constraint EqualTo(object expected) => new EqualConstraint(expected);
        public static Constraint SameAs(object expected) => new PredicateConstraint("same as " + Show(expected), value => ReferenceEquals(value, expected));
        public static Constraint EquivalentTo(IEnumerable expected) => new EquivalentConstraint(expected);
        public static Constraint GreaterThan(object expected) => new CompareConstraint(expected, "> ");
        public static Constraint GreaterThanOrEqualTo(object expected) => new CompareConstraint(expected, ">= ");
        public static Constraint LessThan(object expected) => new CompareConstraint(expected, "< ");
        public static Constraint LessThanOrEqualTo(object expected) => new CompareConstraint(expected, "<= ");
        public static Constraint InRange(object from, object to) => new PredicateConstraint("in range " + Show(from) + " to " + Show(to),
            value => Compare(value, from) >= 0 && Compare(value, to) <= 0);
        public static Constraint SupersetOf(IEnumerable expected) => new PredicateConstraint("superset of " + Show(expected),
            value => Items(expected).All(item => Items(value).Any(other => Equals(item, other))));
        public static Constraint SubsetOf(IEnumerable expected) => new PredicateConstraint("subset of " + Show(expected),
            value => Items(value).All(item => Items(expected).Any(other => Equals(item, other))));
        public static NotBuilder Not => new NotBuilder(false);
        public static NotBuilder All => new NotBuilder(true);
        public static Constraint NotEqualTo(object expected) => new NotConstraint(new EqualConstraint(expected));

        internal static IEnumerable<object> Items(object value)
        {
            var list = new List<object>();
            if (value is IEnumerable items && !(value is string)) foreach (object item in items) list.Add(item);
            return list;
        }

        internal static int Compare(object a, object b)
        {
            if (a is IComparable comparable && a.GetType() == b.GetType()) return comparable.CompareTo(b);
            return System.Convert.ToDouble(a, CultureInfo.InvariantCulture).CompareTo(System.Convert.ToDouble(b, CultureInfo.InvariantCulture));
        }

        internal static string Show(object value)
        {
            if (value == null) return "null";
            if (value is string s) return "\"" + s + "\"";
            var list = value as IEnumerable;
            if (list != null) return "<" + string.Join(", ", Items(value).Select(Show)) + ">";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Is.Not.X และ Is.All.X</summary>
    public sealed class NotBuilder
    {
        readonly bool _all;
        public NotBuilder(bool all) { _all = all; }
        public Constraint True => Wrap(Is.True);
        public Constraint False => Wrap(Is.False);
        public Constraint Null => Wrap(Is.Null);
        public Constraint Empty => Wrap(Is.Empty);
        public Constraint Zero => Wrap(Is.Zero);
        public Constraint EqualTo(object expected) => Wrap(Is.EqualTo(expected));
        public Constraint Contain(object expected) => Wrap(Does.Contain(expected));
        public Constraint InstanceOf<T>() => Wrap(new PredicateConstraint("instance of " + typeof(T).Name, value => value is T));
        Constraint Wrap(Constraint inner) => _all ? (Constraint)new AllConstraint(inner) : new NotConstraint(inner);
    }

    public static class Does
    {
        public static NotBuilder Not => new NotBuilder(false);
        public static Constraint Contain(object expected) => new PredicateConstraint("contain " + Is.Show(expected), value => Contains(value, expected));
        public static Constraint StartWith(string expected) => new PredicateConstraint("start with " + Is.Show(expected), value => value is string s && s.StartsWith(expected, StringComparison.Ordinal));
        public static Constraint EndWith(string expected) => new PredicateConstraint("end with " + Is.Show(expected), value => value is string s && s.EndsWith(expected, StringComparison.Ordinal));

        internal static bool Contains(object value, object expected)
        {
            if (value is string s) return s.Contains(Convert.ToString(expected, CultureInfo.InvariantCulture));
            return Is.Items(value).Any(item => Equals(item, expected) || Convert.ToString(item, CultureInfo.InvariantCulture) == Convert.ToString(expected, CultureInfo.InvariantCulture));
        }
    }

    public static class Has
    {
        public static Constraint CountEqualTo(int expected) => new PredicateConstraint("count " + expected, value => Is.Items(value).Count() == expected);
    }

    public static class Contains
    {
        public static Constraint Item(object expected) => Does.Contain(expected);
        public static Constraint Key(object expected) => new PredicateConstraint("key " + Is.Show(expected), value => value is IDictionary map && map.Contains(expected));
    }

    sealed class PredicateConstraint : Constraint
    {
        readonly string _name;
        readonly Func<object, bool> _test;
        public PredicateConstraint(string name, Func<object, bool> test) { _name = name; _test = test; }
        public override bool Matches(object actual) => _test(actual);
        public override string Describe() => _name;
    }

    sealed class EqualConstraint : Constraint
    {
        readonly object _expected;
        public object Expected => _expected;
        public EqualConstraint(object expected) { _expected = expected; }
        public override bool Matches(object actual) => Same(actual, _expected);
        public override string Describe() => Is.Show(_expected);

        internal static bool Same(object actual, object expected)
        {
            if (actual == null || expected == null) return actual == null && expected == null;
            if (actual is string || expected is string) return Convert.ToString(actual, CultureInfo.InvariantCulture) == Convert.ToString(expected, CultureInfo.InvariantCulture);
            if (actual is IEnumerable leftItems && expected is IEnumerable rightItems && !(actual is IDictionary))
            {
                var left = Is.Items(actual).ToList();
                var right = Is.Items(expected).ToList();
                if (left.Count != right.Count) return false;
                for (int i = 0; i < left.Count; i++) if (!Same(left[i], right[i])) return false;
                return true;
            }

            if (Is.Items(actual).Any() && !Is.Items(expected).Any() && !(actual is ValueType)) return false;
            if (actual.GetType() != expected.GetType() && Is.Items(actual).Any() != Is.Items(expected).Any()) return false;
            if (actual is IComparable && expected is IComparable && actual.GetType() == expected.GetType()) return ((IComparable)actual).CompareTo(expected) == 0;
            if (Is.Items(actual).Any() && Is.Items(expected).Any())
            {
                var left = Is.Items(actual).ToList();
                var right = Is.Items(expected).ToList();
                if (left.Count != right.Count) return false;
                for (int i = 0; i < left.Count; i++) if (!Same(left[i], right[i])) return false;
                return true;
            }

            return Equals(actual, expected) || Convert.ToString(actual, CultureInfo.InvariantCulture) == Convert.ToString(expected, CultureInfo.InvariantCulture);
        }
    }

    sealed class CompareConstraint : Constraint
    {
        readonly object _expected;
        readonly string _operator;
        public CompareConstraint(object expected, string op) { _expected = expected; _operator = op; }
        public override bool Matches(object actual)
        {
            if (actual == null || _expected == null) return false;
            int order = Is.Compare(actual, _expected);
            switch (_operator)
            {
                case "> ": return order > 0;
                case ">= ": return order >= 0;
                case "< ": return order < 0;
                default: return order <= 0;
            }
        }

        public override string Describe() => _operator + Is.Show(_expected);
    }

    sealed class EquivalentConstraint : Constraint
    {
        readonly IEnumerable _expected;
        public EquivalentConstraint(IEnumerable expected) { _expected = expected; }
        public override bool Matches(object actual)
        {
            var left = Is.Items(actual).Select(item => Convert.ToString(item, CultureInfo.InvariantCulture)).OrderBy(item => item, StringComparer.Ordinal).ToList();
            var right = Is.Items(_expected).Select(item => Convert.ToString(item, CultureInfo.InvariantCulture)).OrderBy(item => item, StringComparer.Ordinal).ToList();
            return left.Count == right.Count && left.SequenceEqual(right);
        }

        public override string Describe() => "equivalent to " + Is.Show(_expected);
    }

    sealed class AllConstraint : Constraint
    {
        readonly Constraint _inner;
        public AllConstraint(Constraint inner) { _inner = inner; }
        public override bool Matches(object actual) => Is.Items(actual).All(_inner.Matches);
        public override string Describe() => "all " + _inner.Describe();
    }

    /// <summary>Assert.That(() =&gt; code(), Throws.TypeOf&lt;T&gt;()) แบบ NUnit ของจริง</summary>
    public delegate object ActualValueDelegate();
    public delegate void TestDelegate();

    public static class Throws
    {
        public static Constraint TypeOf<T>() where T : Exception => new ThrowsConstraint(typeof(T));
        public static Constraint Nothing => new ThrowsConstraint(null);
    }

    sealed class ThrowsConstraint : Constraint
    {
        readonly Type _type;
        public ThrowsConstraint(Type type) { _type = type; }
        public override bool Matches(object actual) => _type == null ? actual == null : _type.IsInstanceOfType(actual);
        public override string Describe() => _type == null ? "no exception" : "an exception of type " + _type.Name;
    }

    public static class Assert
    {
        public static void That(TestDelegate code, Constraint constraint, string message = null)
        {
            That((ActualValueDelegate)(() => { code(); return null; }), constraint, message);
        }

        public static void That(ActualValueDelegate code, Constraint constraint, string message = null)
        {
            object actual = null;
            try { code(); }
            catch (Exception ex) { actual = ex; }
            if (constraint.Matches(actual)) return;
            throw new AssertionException((message == null ? "" : message + ": ") + "expected " + constraint.Describe()
                + " but was " + (actual == null ? "no exception" : Is.Show(actual)));
        }

        public static void That(object actual, Constraint constraint, string message = null)
        {
            if (constraint.Matches(actual)) return;
            throw new AssertionException((message == null ? "" : message + ": ") + "expected " + constraint.Describe() + " but was " + Is.Show(actual));
        }

        public static void That(bool condition, string message = null)
        {
            if (!condition) throw new AssertionException(message ?? "expected true but was false");
        }

        public static void IsTrue(bool condition, string message = null) => That(condition, message);
        public static void IsFalse(bool condition, string message = null) => That(!condition, message);
        public static void AreEqual(object expected, object actual, string message = null) => That(actual, Is.EqualTo(expected), message);
        public static void IsNotNull(object value, string message = null) => That(value, new NotConstraint(Is.Null), message);

        public static T Throws<T>(Action action, string message = null) where T : Exception
        {
            try
            {
                action();
            }
            catch (T expected)
            {
                return expected;
            }
            catch (Exception other)
            {
                throw new AssertionException((message == null ? "" : message + ": ") + "expected " + typeof(T).Name + " but got " + other.GetType().Name + ": " + other.Message);
            }

            throw new AssertionException((message == null ? "" : message + ": ") + "expected " + typeof(T).Name + " but nothing was thrown");
        }

        public static void Fail(string message) => throw new AssertionException(message);
        public static void Pass()
        {
        }
    }
}
