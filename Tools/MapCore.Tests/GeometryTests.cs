using System;
using System.Collections.Generic;
using System.Linq;
using Unfreeze.Eternity.Map;

namespace MapCore.Tests
{
    internal static class GeometryTests
    {
        [Test]
        public static void NeighborOffsetsAndDistance()
        {
            HexCoord origin = HexCoord.Origin;
            var expected = new[]
            {
                new HexCoord(1, 0),
                new HexCoord(0, 1),
                new HexCoord(-1, 1),
                new HexCoord(-1, 0),
                new HexCoord(0, -1),
                new HexCoord(1, -1)
            };
            for (int i = 0; i < 6; i++)
            {
                Assert.Equal(expected[i], origin.Neighbor((HexDirection)i));
            }
            IReadOnlyList<HexCoord> neighbors = origin.GetNeighbors();
            Assert.SequenceEqual(expected, neighbors);

            Assert.Equal(0, origin.DistanceTo(origin));
            Assert.Equal(1, origin.DistanceTo(new HexCoord(1, -1)));
            Assert.Equal(2, HexCoord.Distance(origin, new HexCoord(2, -1)));
            Assert.Equal(3, HexCoord.Distance(new HexCoord(-2, 1), new HexCoord(1, 0)));
            Assert.Equal(HexDirection.West, HexMath.Opposite(HexDirection.East));
            Assert.Equal(HexDirection.NorthWest, HexMath.Opposite(HexDirection.SouthEast));
            Assert.Equal(new HexCoord(2, -3), new HexCoord(1, -1) + new HexCoord(1, -2));
            Assert.True(new HexCoord(1, 2) == new HexCoord(1, 2));
            Assert.True(new HexCoord(1, 2) != new HexCoord(2, 1));
        }

        [Test]
        public static void DiskHasExpectedCells()
        {
            for (int radius = 0; radius <= 5; radius++)
            {
                IReadOnlyList<HexCoord> disk = HexMath.GetDisk(HexCoord.Origin, radius);
                Assert.Equal(1 + 3 * radius * (radius + 1), disk.Count, "radius " + radius);
                Assert.Equal(disk.Count, new HashSet<HexCoord>(disk).Count);
                Assert.Contains(disk, HexCoord.Origin);
                for (int i = 0; i < disk.Count; i++)
                {
                    Assert.True(disk[i].DistanceTo(HexCoord.Origin) <= radius);
                }
            }

            IReadOnlyList<HexCoord> offset = HexMath.GetDisk(new HexCoord(4, -2), 2);
            Assert.Equal(19, offset.Count);
            Assert.Contains(offset, new HexCoord(4, -2));
            Assert.True(offset.All(coord => coord.DistanceTo(new HexCoord(4, -2)) <= 2));
        }

        [Test]
        public static void RingsPartitionTheDisk()
        {
            var all = new HashSet<HexCoord>();
            all.Add(HexCoord.Origin);
            for (int radius = 1; radius <= 4; radius++)
            {
                IReadOnlyList<HexCoord> ring = HexMath.GetRing(HexCoord.Origin, radius);
                Assert.Equal(6 * radius, ring.Count, "ring " + radius);
                for (int i = 0; i < ring.Count; i++)
                {
                    Assert.Equal(radius, ring[i].DistanceTo(HexCoord.Origin));
                    Assert.True(all.Add(ring[i]), "ring cells must not overlap");
                }
            }

            Assert.Equal(HexMath.GetDisk(HexCoord.Origin, 4).Count, all.Count);
            Assert.SequenceEqual(new[] { HexCoord.Origin }, HexMath.GetRing(HexCoord.Origin, 0));
        }

        [Test]
        public static void LinesAreContinuousAndUnique()
        {
            var endpoints = new[]
            {
                new HexCoord(0, 0),
                new HexCoord(3, -2),
                new HexCoord(-3, 1),
                new HexCoord(2, 2),
                new HexCoord(-4, -1),
                new HexCoord(0, 5)
            };

            for (int i = 0; i < endpoints.Length; i++)
            {
                for (int j = 0; j < endpoints.Length; j++)
                {
                    HexCoord from = endpoints[i];
                    HexCoord to = endpoints[j];
                    IReadOnlyList<HexCoord> line = HexMath.GetLine(from, to);
                    int distance = HexCoord.Distance(from, to);
                    Assert.Equal(distance + 1, line.Count, from + " -> " + to);
                    Assert.Equal(from, line[0]);
                    Assert.Equal(to, line[line.Count - 1]);
                    Assert.Equal(line.Count, new HashSet<HexCoord>(line).Count, "duplicates in " + from + " -> " + to);
                    for (int k = 1; k < line.Count; k++)
                    {
                        Assert.Equal(1, line[k - 1].DistanceTo(line[k]), "gap in " + from + " -> " + to);
                    }
                }
            }
        }

        [Test]
        public static void AxisLineMatchesCoordinates()
        {
            IReadOnlyList<HexCoord> line = HexMath.GetLine(new HexCoord(0, 0), new HexCoord(0, 3));
            Assert.SequenceEqual(
                new[] { new HexCoord(0, 0), new HexCoord(0, 1), new HexCoord(0, 2), new HexCoord(0, 3) },
                line);
            Assert.SequenceEqual(new[] { new HexCoord(2, 2) }, HexMath.GetLine(new HexCoord(2, 2), new HexCoord(2, 2)));
        }

        [Test]
        public static void AllLinesInsideSmallDiskAreValid()
        {
            IReadOnlyList<HexCoord> disk = HexMath.GetDisk(new HexCoord(1, -1), 2);
            for (int i = 0; i < disk.Count; i++)
            {
                for (int j = 0; j < disk.Count; j++)
                {
                    HexCoord from = disk[i];
                    HexCoord to = disk[j];
                    IReadOnlyList<HexCoord> line = HexMath.GetLine(from, to);
                    Assert.Equal(HexCoord.Distance(from, to) + 1, line.Count, from + " -> " + to);
                    Assert.Equal(from, line[0]);
                    Assert.Equal(to, line[line.Count - 1]);
                    Assert.Equal(line.Count, new HashSet<HexCoord>(line).Count, "duplicates in " + from + " -> " + to);
                    for (int k = 1; k < line.Count; k++)
                    {
                        Assert.Equal(1, line[k - 1].DistanceTo(line[k]), "gap in " + from + " -> " + to);
                    }
                }
            }
        }

        [Test]
        public static void NegativeRadiusAndUnknownDirectionsAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => HexMath.GetDisk(HexCoord.Origin, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => HexMath.GetRing(HexCoord.Origin, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => HexCoord.Origin.Neighbor((HexDirection)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => HexMath.Opposite((HexDirection)(-1)));
        }
    }
}
