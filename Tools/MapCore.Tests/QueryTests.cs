using System;
using System.Collections.Generic;
using System.Linq;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;

namespace MapCore.Tests
{
    internal static class QueryTests
    {
        [Test]
        public static void TopologyUsesPlanesAndDirectedLinks()
        {
            var map = new HexMap("topology");
            HexCell a = map.AddCell(new HexCoord(0, 0));          // 1
            HexCell east = map.AddCell(new HexCoord(1, 0));      // 2
            HexCell se = map.AddCell(new HexCoord(0, 1));        // 3
            HexCell west = map.AddCell(new HexCoord(-1, 0));     // 4
            HexCell upper = map.AddCell(new HexCoord(1, 0), 1);  // 5

            Assert.SequenceEqual(
                new[] { east.Id, se.Id, west.Id },
                MapTopologyQuery.GetNeighborCells(map, a.Id).Select(cell => cell.Id));
            Assert.SequenceEqual(
                new[] { east.Id, se.Id, west.Id },
                MapTopologyQuery.GetAdjacentCellIds(map, a.Id));
            Assert.Empty(MapTopologyQuery.GetNeighborCells(map, upper.Id));

            MapLink link = map.AddLink(east.Id, upper.Id, MapLinkKinds.Stairs, true, 1);
            Assert.SequenceEqual(
                new[] { a.Id, se.Id, upper.Id },
                MapTopologyQuery.GetAdjacentCellIds(map, east.Id));

            IReadOnlyList<MapEdge> fromEast = MapTopologyQuery.GetOutgoingEdges(map, east.Id);
            Assert.Equal(3, fromEast.Count);
            Assert.Equal(se.Id, fromEast[0].ToCellId);
            Assert.Equal(a.Id, fromEast[1].ToCellId);
            Assert.Equal(upper.Id, fromEast[2].ToCellId);
            Assert.True(fromEast[0].LinkId == null);
            Assert.True(fromEast[1].LinkId == null);
            Assert.Equal(link.Id, fromEast[2].LinkId);

            IReadOnlyList<MapEdge> fromUpper = MapTopologyQuery.GetOutgoingEdges(map, upper.Id);
            Assert.Equal(1, fromUpper.Count);
            Assert.Equal(east.Id, fromUpper[0].ToCellId);
            Assert.Equal(link.Id, fromUpper[0].LinkId);

            Assert.Empty(MapTopologyQuery.GetNeighborCells(map, upper.Id));
            Assert.SequenceEqual(new[] { east.Id }, MapTopologyQuery.GetAdjacentCellIds(map, upper.Id));
            Assert.Throws<KeyNotFoundException>(() => MapTopologyQuery.GetOutgoingEdges(map, 999));
            Assert.Throws<ArgumentNullException>(() => MapTopologyQuery.GetNeighborCells(null, 1));
        }

        [Test]
        public static void PathfindingChoosesCheaperRouteAndHonorsPassability()
        {
            HexMap map = BuildWeightedMap();
            PathResult result = PathfindingQuery.FindPath(map, 1, 3);

            Assert.True(result.Found);
            Assert.Equal(1, result.StartCellId);
            Assert.Equal(3, result.TargetCellId);
            Assert.Equal(5, result.TotalCost);
            Assert.SequenceEqual(new[] { 1, 4, 5, 3 }, result.CellIds);
            Assert.Equal(3, result.Steps.Count);
            Assert.Equal(2, result.Steps[0].Cost);
            Assert.Equal(1, result.Steps[0].FromCellId);
            Assert.Equal(4, result.Steps[0].ToCellId);
            Assert.Equal(2, result.Steps[1].Cost);
            Assert.Equal(4, result.Steps[1].FromCellId);
            Assert.Equal(5, result.Steps[1].ToCellId);
            Assert.Equal(1, result.Steps[2].Cost);
            Assert.Equal(5, result.Steps[2].FromCellId);
            Assert.Equal(3, result.Steps[2].ToCellId);
            Assert.False(result.Steps[0].IsLink);
            Assert.Equal(result.TotalCost, result.Steps.Sum(step => step.Cost));

            map.GetCell(4).Properties.SetBoolean(CellPropertyKeys.Passable, false);
            result = PathfindingQuery.FindPath(map, 1, 3);
            Assert.True(result.Found);
            Assert.Equal(6, result.TotalCost);
            Assert.SequenceEqual(new[] { 1, 2, 3 }, result.CellIds);

            PathResult trivial = PathfindingQuery.FindPath(map, 1, 1);
            Assert.True(trivial.Found);
            Assert.Equal(0, trivial.TotalCost);
            Assert.SequenceEqual(new[] { 1 }, trivial.CellIds);
            Assert.Empty(trivial.Steps);

            map.GetCell(3).Properties.SetBoolean(CellPropertyKeys.Passable, false);
            PathResult blocked = PathfindingQuery.FindPath(map, 1, 3);
            Assert.False(blocked.Found);
            Assert.Equal(0, blocked.TotalCost);
            Assert.Empty(blocked.CellIds);
            Assert.Empty(blocked.Steps);

            Assert.Throws<KeyNotFoundException>(() => PathfindingQuery.FindPath(map, 999, 1));
            Assert.Throws<KeyNotFoundException>(() => PathfindingQuery.FindPath(map, 1, 999));
            Assert.Throws<ArgumentNullException>(() => PathfindingQuery.FindPath(null, 1, 2));
        }

        [Test]
        public static void PathfindingUsesDynamicRulesForOccupancyAndBridgeCells()
        {
            HexMap map = BuildWeightedMap();
            var rules = new TestTraversalRules();
            rules.BlockedCells.Add(4);

            PathResult result = PathfindingQuery.FindPath(map, 1, 3, rules);
            Assert.True(result.Found);
            Assert.Equal(6, result.TotalCost);
            Assert.SequenceEqual(new[] { 1, 2, 3 }, result.CellIds);

            HexMap chain = new HexMap("chain");
            HexCell a = chain.AddCell(new HexCoord(0, 0));
            HexCell b = chain.AddCell(new HexCoord(1, 0));
            HexCell c = chain.AddCell(new HexCoord(2, 0));
            var bridgeRules = new TestTraversalRules();
            bridgeRules.NonStoppableCells.Add(b.Id);

            PathResult throughBridge = PathfindingQuery.FindPath(chain, a.Id, c.Id, bridgeRules);
            Assert.True(throughBridge.Found);
            Assert.SequenceEqual(new[] { a.Id, b.Id, c.Id }, throughBridge.CellIds);

            PathResult toBridge = PathfindingQuery.FindPath(chain, a.Id, b.Id, bridgeRules);
            Assert.False(toBridge.Found);

            var noStopRules = new TestTraversalRules();
            noStopRules.AllowStop = false;
            Assert.False(PathfindingQuery.FindPath(chain, a.Id, c.Id, noStopRules).Found);

            var negativeCostRules = new TestTraversalRules();
            negativeCostRules.CellCostOverrides[c.Id] = -1;
            Assert.Throws<InvalidOperationException>(() =>
                PathfindingQuery.FindPath(chain, a.Id, c.Id, negativeCostRules));
        }

        [Test]
        public static void PathfindingTraversesDirectedAndBidirectionalLinksWithoutAddingCellCost()
        {
            var map = new HexMap("links");
            HexCell a = map.AddCell(new HexCoord(0, 0), 0);
            HexCell b = map.AddCell(new HexCoord(0, 0), 1);

            MapLink upward = map.AddLink(b.Id, a.Id, MapLinkKinds.Stairs, false, 3);
            Assert.False(PathfindingQuery.FindPath(map, a.Id, b.Id).Found);
            PathResult down = PathfindingQuery.FindPath(map, b.Id, a.Id);
            Assert.True(down.Found);
            Assert.Equal(3, down.TotalCost);
            Assert.SequenceEqual(new[] { b.Id, a.Id }, down.CellIds);
            Assert.Equal(1, down.Steps.Count);
            Assert.Equal(upward.Id, down.Steps[0].LinkId);
            Assert.Equal(3, down.Steps[0].Cost);
            Assert.Equal(3, down.TotalCost);

            MapLink bothWays = map.AddLink(a.Id, b.Id, MapLinkKinds.Teleport, true, 2);
            PathResult up = PathfindingQuery.FindPath(map, a.Id, b.Id);
            Assert.True(up.Found);
            Assert.Equal(2, up.TotalCost);
            Assert.SequenceEqual(new[] { a.Id, b.Id }, up.CellIds);
            Assert.Equal(1, up.Steps.Count);
            Assert.Equal(bothWays.Id, up.Steps[0].LinkId);

            PathResult cheaperDown = PathfindingQuery.FindPath(map, b.Id, a.Id);
            Assert.Equal(2, cheaperDown.TotalCost, "the cheaper bidirectional link should win over the cost-3 link");
            Assert.Equal(bothWays.Id, cheaperDown.Steps[0].LinkId);

            ReachableResult reachable = ReachabilityQuery.GetReachable(map, a.Id, 2);
            Assert.SequenceEqual(new[] { a.Id, b.Id }, reachable.CellIds);
            Assert.Equal(2, reachable.CostByCell[b.Id]);
            ReachableResult shortBudget = ReachabilityQuery.GetReachable(map, a.Id, 1);
            Assert.SequenceEqual(new[] { a.Id }, shortBudget.CellIds);
        }

        [Test]
        public static void PathfindingTieBreakIsDeterministic()
        {
            var map = new HexMap("ties");
            HexCell a = map.AddCell(new HexCoord(0, 0)); // 1
            map.AddCell(new HexCoord(1, 0));             // 2
            map.AddCell(new HexCoord(0, 1));             // 3
            map.AddCell(new HexCoord(1, 1));             // 4

            PathResult result = PathfindingQuery.FindPath(map, a.Id, 4);
            Assert.True(result.Found);
            Assert.Equal(2, result.TotalCost);
            Assert.SequenceEqual(new[] { 1, 2, 4 }, result.CellIds);
            for (int i = 0; i < 5; i++)
            {
                PathResult repeated = PathfindingQuery.FindPath(map, a.Id, 4);
                Assert.SequenceEqual(result.CellIds, repeated.CellIds);
            }
        }

        [Test]
        public static void ReachabilityHonorsBudgetStoppabilityAndUnreachableCells()
        {
            var map = new HexMap("reach");
            HexCell a = map.AddCell(new HexCoord(0, 0));
            HexCell b = map.AddCell(new HexCoord(1, 0));
            HexCell c = map.AddCell(new HexCoord(2, 0));
            HexCell blocked = map.AddCell(new HexCoord(0, 1));
            map.AddCell(new HexCoord(9, 0));
            blocked.Properties.SetBoolean(CellPropertyKeys.Passable, false);

            var rules = new TestTraversalRules();
            rules.NonStoppableCells.Add(b.Id);
            ReachableResult result = ReachabilityQuery.GetReachable(map, a.Id, 2, rules);

            Assert.SequenceEqual(new[] { a.Id, c.Id }, result.CellIds);
            Assert.Equal(2, result.CostByCell.Count);
            Assert.Equal(0, result.CostByCell[a.Id]);
            Assert.Equal(2, result.CostByCell[c.Id]);
            Assert.False(result.Contains(b.Id), "a non-stoppable bridge must not be listed as a destination");
            Assert.True(result.Contains(c.Id), "a cell reachable through the bridge must still be listed");
            int cost;
            Assert.True(result.TryGetCost(c.Id, out cost));
            Assert.Equal(2, cost);
            Assert.False(result.TryGetCost(b.Id, out cost));
            Assert.Equal(0, cost);

            ReachableResult budgetOne = ReachabilityQuery.GetReachable(map, a.Id, 1, rules);
            Assert.SequenceEqual(new[] { a.Id }, budgetOne.CellIds);
            ReachableResult budgetZero = ReachabilityQuery.GetReachable(map, a.Id, 0);
            Assert.SequenceEqual(new[] { a.Id }, budgetZero.CellIds);
            ReachableResult largeBudget = ReachabilityQuery.GetReachable(map, a.Id, 100);
            Assert.DoesNotContain(largeBudget.CellIds, blocked.Id);
            Assert.Equal(3, largeBudget.CellIds.Count, "only S, the bridge, and C are reachable; distant cells are not");

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ReachabilityQuery.GetReachable(map, a.Id, -1));
            Assert.Throws<KeyNotFoundException>(() =>
                ReachabilityQuery.GetReachable(map, 999, 1));

            var negativeRules = new TestTraversalRules();
            negativeRules.CellCostOverrides[c.Id] = -2;
            Assert.Throws<InvalidOperationException>(() =>
                ReachabilityQuery.GetReachable(map, a.Id, 10, negativeRules));
        }

        [Test]
        public static void RangeQueriesResolvePlayableCellsWithoutFilteringPassability()
        {
            var map = new HexMap("range");
            IReadOnlyList<HexCoord> disk = HexMath.GetDisk(new HexCoord(0, 0), 2);
            for (int i = 0; i < disk.Count; i++)
            {
                map.AddCell(disk[i]);
            }
            HexCell center = map.GetCellAt(new HexCoord(0, 0));
            HexCell decorative = map.GetCellAt(new HexCoord(1, 0));
            HexCell impassable = map.GetCellAt(new HexCoord(0, 1));
            decorative.Properties.SetBoolean(CellPropertyKeys.Playable, false);
            impassable.Properties.SetBoolean(CellPropertyKeys.Passable, false);

            IReadOnlyList<HexCell> radius = RangeQuery.GetCellsInRadius(map, center.Id, 2);
            Assert.Equal(18, radius.Count);
            Assert.True(radius.All(cell => cell.IsPlayable));
            Assert.Contains(radius, impassable);
            Assert.DoesNotContain(radius, decorative);
            for (int i = 1; i < radius.Count; i++)
            {
                int previousDistance = radius[i - 1].Coord.DistanceTo(center.Coord);
                int currentDistance = radius[i].Coord.DistanceTo(center.Coord);
                Assert.True(previousDistance <= currentDistance, "radius result must be ordered by distance");
                if (previousDistance == currentDistance)
                {
                    Assert.True(radius[i - 1].Coord.CompareTo(radius[i].Coord) <= 0,
                        "same-distance cells must be ordered by Q then R");
                }
            }

            Assert.Equal(19, RangeQuery.GetCellsInRadius(map, center.Id, 2, true).Count);

            IReadOnlyList<HexCell> ring = RangeQuery.GetCellsInRing(map, center.Id, 1);
            Assert.Equal(5, ring.Count);
            Assert.DoesNotContain(ring, decorative);
            Assert.Contains(ring, impassable);
            Assert.Equal(6, RangeQuery.GetCellsInRing(map, center.Id, 1, true).Count);
            Assert.SequenceEqual(new[] { center.Id }, RangeQuery.GetCellsInRing(map, center.Id, 0).Select(cell => cell.Id));

            IReadOnlyList<HexCell> region = RangeQuery.GetCellsInRegion(
                map,
                0,
                new[]
                {
                    new HexCoord(1, 0),
                    new HexCoord(0, 1),
                    new HexCoord(9, 9),
                    new HexCoord(0, 1)
                });
            Assert.SequenceEqual(new[] { impassable.Id }, region.Select(cell => cell.Id));
            IReadOnlyList<HexCell> allRegion = RangeQuery.GetCellsInRegion(
                map,
                0,
                new[] { new HexCoord(1, 0), new HexCoord(0, 1), new HexCoord(9, 9) },
                true);
            Assert.SequenceEqual(new[] { impassable.Id, decorative.Id }, allRegion.Select(cell => cell.Id));

            Assert.Throws<ArgumentOutOfRangeException>(() => RangeQuery.GetCellsInRadius(map, center.Id, -1));
            Assert.Throws<KeyNotFoundException>(() => RangeQuery.GetCellsInRadius(map, 999, 1));
            Assert.Throws<ArgumentNullException>(() => RangeQuery.GetCellsInRegion(map, 0, null));
        }

        [Test]
        public static void LineOfSightDistinguishesBlockingKindsAndTargets()
        {
            var map = new HexMap("line");
            HexCell origin = map.AddCell(new HexCoord(0, 0)); // 1
            HexCell middle = map.AddCell(new HexCoord(1, 0)); // 2
            HexCell target = map.AddCell(new HexCoord(2, 0)); // 3
            HexCell far = map.AddCell(new HexCoord(3, 0));    // 4
            HexCell otherPlane = map.AddCell(new HexCoord(2, 0), 1); // 5

            middle.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            Assert.False(LineOfSightQuery.HasLineOfAttack(map, origin.Id, target.Id));
            Assert.True(LineOfSightQuery.HasLineOfSight(map, origin.Id, target.Id));
            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, target.Id, HexLineQueryOptions.AttackRange));

            Assert.True(LineOfSightQuery.HasLineOfAttack(map, origin.Id, middle.Id),
                "a blocking target cell is still a valid target by default");
            var targetBlocks = new HexLineQueryOptions(cell => cell.BlocksAttackRange, true);
            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, middle.Id, targetBlocks));

            middle.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, false);
            target.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            Assert.True(LineOfSightQuery.HasLineOfAttack(map, origin.Id, target.Id));
            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, target.Id, targetBlocks));
            Assert.False(LineOfSightQuery.HasLineOfAttack(map, origin.Id, far.Id),
                "a blocking cell between origin and far cell blocks the line");

            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, otherPlane.Id, HexLineQueryOptions.LineOfSight));
            Assert.False(LineOfSightQuery.HasLineToCoordinate(
                map,
                origin.Id,
                new HexCoord(2, 0),
                1,
                HexLineQueryOptions.LineOfSight));

            middle.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);
            Assert.False(LineOfSightQuery.HasLineOfSight(map, origin.Id, far.Id));

            var dynamicOptions = new HexLineQueryOptions(cell => cell.Id == middle.Id);
            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, far.Id, dynamicOptions));
            middle.Properties.SetBoolean(new PropertyKey("smoke"), true);
            var smokeOptions = HexLineQueryOptions.FromProperty(new PropertyKey("smoke"));
            Assert.False(LineOfSightQuery.HasLine(map, origin.Id, far.Id, smokeOptions));

            var gapped = new HexMap("gapped");
            HexCell from = gapped.AddCell(new HexCoord(0, 0));
            HexCell to = gapped.AddCell(new HexCoord(2, 0));
            Assert.True(LineOfSightQuery.HasLineOfAttack(gapped, from.Id, to.Id),
                "missing intermediate cells are not blockers");

            Assert.Throws<KeyNotFoundException>(() => LineOfSightQuery.HasLine(map, 999, target.Id));
            Assert.Throws<ArgumentNullException>(() =>
                LineOfSightQuery.FilterVisible(null, origin.Id, new[] { new HexCoord(0, 0) }));
            Assert.Throws<ArgumentNullException>(() => new HexLineQueryOptions(null));
        }

        [Test]
        public static void AttackRangeFilterPreservesRawShapeAndBlockerTargets()
        {
            var map = new HexMap("attack");
            IReadOnlyList<HexCoord> disk = HexMath.GetDisk(new HexCoord(0, 0), 2);
            for (int i = 0; i < disk.Count; i++)
            {
                map.AddCell(disk[i]);
            }
            HexCell origin = map.GetCellAt(new HexCoord(0, 0));
            HexCell obstacle = map.GetCellAt(new HexCoord(1, 0));
            obstacle.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
            map.GetCellAt(new HexCoord(0, 1)).Properties.SetBoolean(CellPropertyKeys.Passable, false);

            var raw = new[]
            {
                new HexCoord(2, 0),   // blocked by obstacle at (1,0)
                new HexCoord(1, 0),   // the obstacle itself is kept
                new HexCoord(0, 1),   // adjacent, non-passable but still attackable
                new HexCoord(1, -1),  // adjacent
                new HexCoord(2, 0),   // duplicate, removed
                new HexCoord(2, -1)   // line does not cross (1,0)
            };
            IReadOnlyList<HexCoord> filtered = LineOfSightQuery.FilterAttackRange(map, origin.Id, raw);
            Assert.SequenceEqual(
                new[]
                {
                    new HexCoord(1, 0),
                    new HexCoord(0, 1),
                    new HexCoord(1, -1),
                    new HexCoord(2, -1)
                },
                filtered);

            IReadOnlyList<HexCoord> visible = LineOfSightQuery.FilterVisible(
                map,
                origin.Id,
                new[] { new HexCoord(2, 0), new HexCoord(2, -1) });
            Assert.SequenceEqual(
                new[] { new HexCoord(2, 0), new HexCoord(2, -1) },
                visible);
        }

        private static HexMap BuildWeightedMap()
        {
            var map = new HexMap("weighted");
            map.AddCell(new HexCoord(0, 0)); // 1 start
            HexCell b = map.AddCell(new HexCoord(1, 0)); // 2
            b.Properties.SetInteger(CellPropertyKeys.MoveCost, 5);
            map.AddCell(new HexCoord(2, 0)); // 3 target
            HexCell d = map.AddCell(new HexCoord(0, 1)); // 4
            d.Properties.SetInteger(CellPropertyKeys.MoveCost, 2);
            HexCell e = map.AddCell(new HexCoord(1, 1)); // 5
            e.Properties.SetInteger(CellPropertyKeys.MoveCost, 2);
            return map;
        }
    }
}
