using System;
using System.Collections.Generic;
using System.Linq;
using Unfreeze.Eternity.Map;

namespace MapCore.Tests
{
    internal static class PropertyTests
    {
        [Test]
        public static void PropertyValuesPreserveKindAndConvert()
        {
            PropertyValue boolean = true;
            PropertyValue integer = 12;
            PropertyValue number = 1.5d;
            PropertyValue text = "hello";

            Assert.Equal(PropertyValueKind.Boolean, boolean.Kind);
            Assert.Equal(PropertyValueKind.Integer, integer.Kind);
            Assert.Equal(PropertyValueKind.Number, number.Kind);
            Assert.Equal(PropertyValueKind.Text, text.Kind);
            Assert.True(boolean.AsBoolean());
            Assert.Equal(12, integer.AsInteger());
            Assert.Equal(1.5d, number.AsNumber());
            Assert.Equal("hello", text.AsText());

            int i;
            string s;
            bool b;
            double d;
            Assert.True(integer.TryGetInteger(out i));
            Assert.True(boolean.TryGetBoolean(out b));
            Assert.True(number.TryGetNumber(out d));
            Assert.True(text.TryGetText(out s));
            Assert.Equal(true, b);
            Assert.Equal(12, i);
            Assert.Equal(1.5d, d);
            Assert.Equal("hello", s);
            Assert.False(text.TryGetBoolean(out b));
            Assert.False(integer.TryGetText(out s));

            Assert.Throws<InvalidOperationException>(() => text.AsBoolean());
            Assert.Throws<InvalidOperationException>(() => boolean.AsInteger());
            Assert.Throws<InvalidOperationException>(() => number.AsText());
            Assert.True(PropertyValue.FromText("a") == "a");
            Assert.True(PropertyValue.FromText("a") != "b");
            Assert.Equal(PropertyValue.FromInteger(3).GetHashCode(), PropertyValue.FromInteger(3).GetHashCode());
        }

        [Test]
        public static void PropertyBagSupportsTypedExtensibleProperties()
        {
            var keyA = new PropertyKey("a.height");
            var keyM = new PropertyKey("m.flag");
            var keyZ = new PropertyKey("z.name");
            var bag = new PropertyBag();
            bag.SetInteger(keyA, 4);
            bag.SetBoolean(keyM, true);
            bag.SetText(keyZ, "sand");
            bag.SetNumber(new PropertyKey("n.ratio"), 0.25d);

            Assert.Equal(4, bag.Count);
            Assert.Equal(4, bag.GetInteger(keyA, 99));
            Assert.True(bag.GetBoolean(keyM, false));
            Assert.Equal("sand", bag.GetText(keyZ, "fallback"));
            Assert.Equal(99, bag.GetInteger(new PropertyKey("missing"), 99));
            Assert.False(bag.GetBoolean(new PropertyKey("missing"), false));
            Assert.Equal(0.25d, bag.GetNumber(new PropertyKey("n.ratio"), 0d));

            Assert.SequenceEqual(
                new[] { "a.height", "m.flag", "n.ratio", "z.name" },
                bag.Keys.Select(key => key.Value));

            PropertyValue original = bag.Get(keyA);
            Assert.Throws<InvalidOperationException>(() => bag.GetBoolean(keyA, false));
            Assert.Throws<InvalidOperationException>(() => bag.GetText(keyM, string.Empty));
            Assert.Throws<KeyNotFoundException>(() => bag.Get(new PropertyKey("missing")));
            Assert.Throws<ArgumentException>(() => bag.Set(default(PropertyKey), true));
            Assert.Throws<ArgumentException>(() => bag.TryGetValue(default(PropertyKey), out original));

            PropertyBag clone = bag.Clone();
            clone.SetInteger(keyA, 100);
            Assert.Equal(4, bag.GetInteger(keyA, 0));
            Assert.Equal(100, clone.GetInteger(keyA, 0));
            clone.Remove(keyM);
            Assert.False(clone.ContainsKey(keyM));
            Assert.True(bag.ContainsKey(keyM));
            clone.Clear();
            Assert.Equal(0, clone.Count);
        }

        [Test]
        public static void PropertyBagRejectsDuplicateKeys()
        {
            var key = new PropertyKey("k");
            var entries = new[]
            {
                new KeyValuePair<PropertyKey, PropertyValue>(key, PropertyValue.FromBoolean(true)),
                new KeyValuePair<PropertyKey, PropertyValue>(key, PropertyValue.FromBoolean(false))
            };
            Assert.Throws<ArgumentException>(() => new PropertyBag(entries));
        }

        [Test]
        public static void StandardCellKeysHaveDefaultsAndKinds()
        {
            IReadOnlyList<PropertyKey> keys = CellPropertyKeys.StandardKeys;
            Assert.Equal(8, keys.Count);
            foreach (PropertyKey key in keys)
            {
                Assert.True(CellPropertyKeys.IsStandard(key));
                PropertyValueKind expected;
                Assert.True(CellPropertyKeys.TryGetExpectedKind(key, out expected));
                PropertyValue fallback = CellPropertyKeys.GetDefault(key);
                Assert.Equal(expected, fallback.Kind, key.ToString());
            }

            Assert.Equal(string.Empty, CellPropertyKeys.GetDefault(CellPropertyKeys.Terrain).AsText());
            Assert.True(CellPropertyKeys.GetDefault(CellPropertyKeys.Playable).AsBoolean());
            Assert.True(CellPropertyKeys.GetDefault(CellPropertyKeys.Passable).AsBoolean());
            Assert.Equal(1, CellPropertyKeys.GetDefault(CellPropertyKeys.MoveCost).AsInteger());
            Assert.False(CellPropertyKeys.GetDefault(CellPropertyKeys.BlocksLineOfSight).AsBoolean());
            Assert.False(CellPropertyKeys.GetDefault(CellPropertyKeys.BlocksAttackRange).AsBoolean());
            Assert.Equal(0, CellPropertyKeys.GetDefault(CellPropertyKeys.Elevation).AsInteger());
            Assert.Equal(0, CellPropertyKeys.GetDefault(CellPropertyKeys.Cover).AsInteger());

            var custom = new PropertyKey("custom.value");
            Assert.False(CellPropertyKeys.IsStandard(custom));
            Assert.Throws<ArgumentException>(() => CellPropertyKeys.GetDefault(custom));
            Assert.False(CellPropertyKeys.TryGetExpectedKind(custom, out _));
        }

        [Test]
        public static void PropertyKeysRejectBlankValues()
        {
            Assert.Throws<ArgumentException>(() => new PropertyKey(null));
            Assert.Throws<ArgumentException>(() => new PropertyKey(""));
            Assert.Throws<ArgumentException>(() => new PropertyKey("   "));
            var a = new PropertyKey("a");
            var b = new PropertyKey("b");
            Assert.True(a.CompareTo(b) < 0);
            Assert.True(a != b);
            Assert.Equal("a", a.ToString());
        }
    }
}
