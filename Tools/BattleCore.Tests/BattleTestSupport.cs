using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace BattleCore.Tests
{
    internal static class TestMaps
    {
        public static HexMap Open(int radius = 3)
        {
            var map = new HexMap("battle_test", "Battle Test", 1);
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, radius))
            {
                map.AddCell(coord);
            }
            return map;
        }

        public static int CellIdAt(HexMap map, int q, int r)
        {
            HexCell cell;
            if (!map.TryGetCellAt(new HexCoord(q, r), 0, out cell))
            {
                throw new InvalidOperationException("Test map has no cell at (" + q + ", " + r + ").");
            }
            return cell.Id;
        }

        public static void MakeWall(HexMap map, int q, int r, bool blocksAttackRange = true, bool blocksLineOfSight = true)
        {
            HexCell cell = map.GetCell(CellIdAt(map, q, r));
            cell.Properties.SetBoolean(CellPropertyKeys.Passable, false);
            cell.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, blocksAttackRange);
            cell.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, blocksLineOfSight);
        }

        public static void MakeImpassable(HexMap map, int q, int r)
        {
            HexCell cell = map.GetCell(CellIdAt(map, q, r));
            cell.Properties.SetBoolean(CellPropertyKeys.Passable, false);
        }
    }

    internal static class TestCards
    {
        public static ActionDefinition Noop(string id = "noop", int cost = 0, TargetMode mode = TargetMode.Self, int range = 0)
        {
            return new ActionDefinition
            {
                Id = id,
                Name = id,
                Category = ActionCategory.Insight,
                BaseCost = cost,
                TargetMode = mode,
                Range = range
            };
        }

        public static ActionDefinition DamageSingle(
            string id,
            int cost,
            int amount,
            DamageType type = DamageType.Normal,
            int range = 5,
            ActionCategory category = ActionCategory.Attack,
            bool exhaust = false)
        {
            var def = new ActionDefinition
            {
                Id = id,
                Name = id,
                Category = category,
                BaseCost = cost,
                TargetMode = TargetMode.SingleEnemy,
                Range = range,
                Exhaust = exhaust
            };
            def.AddEffect(BasicEffects.DamageSingle, new DamageSingleParameters(amount, type));
            return def;
        }

        public static ActionDefinition DamageArea(
            string id,
            int cost,
            RegionDefinition area,
            int amount,
            DamageType type = DamageType.Normal,
            int range = 5,
            TargetMode mode = TargetMode.Cell)
        {
            var def = new ActionDefinition
            {
                Id = id,
                Name = id,
                Category = ActionCategory.Attack,
                BaseCost = cost,
                TargetMode = mode,
                Range = range,
                Area = area
            };
            def.AddEffect(BasicEffects.DamageArea, new DamageAreaParameters(amount, type));
            return def;
        }

        public static ActionDefinition MoveCard(string id, int cost, int maxSteps, MovementTraits traits = MovementTraits.None)
        {
            var def = new ActionDefinition
            {
                Id = id,
                Name = id,
                Category = ActionCategory.Insight,
                BaseCost = cost,
                TargetMode = TargetMode.Self,
                MovementTraits = traits
            };
            def.AddEffect(BasicEffects.MovePath, new MovePathParameters(maxSteps));
            return def;
        }

        public static RegionDefinition Disk(string id, int radius, params double[] values)
        {
            var region = new RegionDefinition(id, id);
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, radius))
            {
                RegionCellData data = region.AddCell(coord);
                if (values != null)
                {
                    for (int i = 0; i < values.Length; i++)
                    {
                        data.AddValue(values[i]);
                    }
                }
            }
            return region;
        }

        public static RegionDefinition Cells(string id, params RegionCellSpec[] cells)
        {
            var region = new RegionDefinition(id, id);
            for (int i = 0; i < cells.Length; i++)
            {
                RegionCellData data = region.AddCell(cells[i].Coord);
                for (int valueIndex = 0; valueIndex < cells[i].Values.Length; valueIndex++)
                {
                    data.AddValue(cells[i].Values[valueIndex]);
                }
            }
            return region;
        }
    }

    internal sealed class RegionCellSpec
    {
        public RegionCellSpec(int q, int r, params double[] values)
        {
            Coord = new HexCoord(q, r);
            Values = values ?? new double[0];
        }

        public HexCoord Coord { get; }

        public double[] Values { get; }
    }

    internal sealed class TestWorld
    {
        public TestWorld(int radius = 3, BattleRules rules = null, int seed = 17, bool addPlayer = true)
        {
            Map = TestMaps.Open(radius);
            Rules = rules ?? new BattleRules();
            Engine = new BattleEngine(Map, Rules, new SeededRandom(seed));
            if (addPlayer)
            {
                Player = Engine.AddPlayer("Hero", 40, 0, TestMaps.CellIdAt(Map, 0, 0));
            }
        }

        public HexMap Map { get; }
        public BattleRules Rules { get; }
        public BattleEngine Engine { get; }
        public BattleUnit Player { get; private set; }

        public BattleUnit AddPlayer(string name, int maxHp, int shield, int q, int r)
        {
            Player = Engine.AddPlayer(name, maxHp, shield, TestMaps.CellIdAt(Map, q, r));
            return Player;
        }

        public BattleUnit AddEnemy(int q, int r, int hp = 20, int shield = 0, int speed = 1, string name = null, MovementTraits traits = MovementTraits.None)
        {
            int id = Engine.Units.Count + 1;
            return Engine.AddUnit(name ?? ("Enemy" + id), Team.Enemy, UnitKind.Enemy, hp, shield, speed,
                TestMaps.CellIdAt(Map, q, r), traits);
        }

        public ActionInstance GiveCard(ActionDefinition definition)
        {
            ActionInstance card = Engine.Cards.CreateCard(definition);
            Engine.Cards.AddToHand(card);
            return card;
        }

        public ActionInstance PutInDrawPile(ActionDefinition definition, bool top = false)
        {
            return Engine.Cards.CreateCardInDrawPile(definition, top);
        }

        public void FillDeck(int count, string id = "filler", int cost = 0)
        {
            ActionDefinition filler = TestCards.Noop(id, cost);
            for (int i = 0; i < count; i++)
            {
                Engine.Cards.CreateCardInDrawPile(filler);
            }
        }

        public int CellId(int q, int r)
        {
            return TestMaps.CellIdAt(Map, q, r);
        }

        public List<BattleEvent> EventsOfType(BattleEventType type)
        {
            var result = new List<BattleEvent>();
            IReadOnlyList<BattleEvent> events = Engine.Events.Events;
            for (int i = 0; i < events.Count; i++)
            {
                if (events[i].Type == type)
                {
                    result.Add(events[i]);
                }
            }
            return result;
        }
    }
}
