using System;
using Unfreeze.Eternity.Map;

namespace MapCore.Tests
{
    internal static class SmokeTests
    {
        [Test]
        public static void CanConstructMinimalMap()
        {
            var map = new HexMap("smoke");
            HexCell cell = map.AddCell(new HexCoord(0, 0));
            Assert.Equal(1, cell.Id);
            Assert.Equal(1, map.CellCount);
        }
    }
}
