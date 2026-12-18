using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Map;

namespace CardCatalog.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Run("MetadataAllActions", MetadataAllActions);
            Run("MetadataLookupAndUnsupported", MetadataLookupAndUnsupported);
            Run("DefinitionStructure", DefinitionStructure);
            Run("GeneratedCardsReferenceSharedDefinitions", GeneratedCardsReferenceSharedDefinitions);
            Run("PlayStrikeAndVoidStrike", PlayStrikeAndVoidStrike);
            Run("PlayEvade", PlayEvade);
            Run("PlayGenerateActions", PlayGenerateActions);
            Run("PlayMikiriMarksSelectedCard", PlayMikiriMarksSelectedCard);

            Console.WriteLine();
            Console.WriteLine("PASSED=" + _passed + " FAILED=" + _failed);
            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("PASS " + name);
            }
            catch (Exception exception)
            {
                _failed++;
                Console.WriteLine("FAIL " + name + ": " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static void MetadataAllActions()
        {
            Equal(29, ActionCatalog.All.Count, "all metadata count");
            Equal("0.2", ActionCatalog.SchemaVersion, "schema version");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ActionCatalog.All.Count; i++)
            {
                RuntimeActionInfo info = ActionCatalog.All[i];
                True(!string.IsNullOrWhiteSpace(info.Id), "id should be present");
                True(seen.Add(info.Id), "duplicate action id " + info.Id);
                True(!string.IsNullOrWhiteSpace(info.NameZh), info.Id + " name_zh");
                True(!string.IsNullOrWhiteSpace(info.NameEn), info.Id + " name_en");
                True(!string.IsNullOrWhiteSpace(info.Rarity), info.Id + " rarity");
                True(!string.IsNullOrWhiteSpace(info.Description), info.Id + " description");
            }
        }

        private static void MetadataLookupAndUnsupported()
        {
            RuntimeActionInfo strike;
            True(ActionCatalog.TryGetInfo("01001", out strike), "01001 should exist");
            Equal("打击", strike.NameZh, "01001 name_zh");
            Equal(ActionCategory.Attack, strike.Category, "01001 category");
            Equal(CardCostKind.Fixed, strike.CostKind, "01001 cost kind");
            Equal(15, strike.BaseCost, "01001 base cost");
            Equal(TargetMode.SingleEnemy, strike.TargetMode, "01001 target mode");
            Equal(3, strike.Range, "01001 range");

            RuntimeActionInfo slashGale = ActionCatalog.GetInfo("01003");
            Equal(CardCostKind.X, slashGale.CostKind, "01003 X cost");
            Equal(0, slashGale.BaseCost, "01003 base cost placeholder");
            Equal("X", slashGale.CostDisplay, "01003 cost display");
            Equal("disk_r1_attack", slashGale.AreaTemplateId, "01003 area template");
            True(!ActionCatalog.IsSupported("01003"), "01003 is metadata-only");

            RuntimeActionInfo voidBlade = ActionCatalog.GetInfo("01025");
            Equal("draw_pile_empty", voidBlade.PlayRestriction, "01025 play restriction");

            RuntimeActionInfo ignored;
            True(!ActionCatalog.TryGetInfo("99999", out ignored), "unknown id");
            True(!ActionCatalog.TryGetInfo("", out ignored), "empty id");
            True(!ActionCatalog.TryGetDefinition("01003", out ActionDefinition definition), "01003 definition");
            Throws<KeyNotFoundException>(() => ActionCatalog.GetDefinition("01003"), "metadata-only definition throws");
        }

        private static void DefinitionStructure()
        {
            Equal(7, ActionCatalog.SupportedIds.Count, "supported id count");
            SequenceEqual(
                new[] { "01001", "01002", "01005", "01009", "01014", "01015", "01028" },
                ActionCatalog.SupportedIds,
                "supported id list");

            ActionDefinition strike = ActionCatalog.GetDefinition("01001");
            Equal("01001", strike.Id, "strike id");
            Equal("打击", strike.Name, "strike name");
            Equal(15, strike.BaseCost, "strike cost");
            Equal(TargetMode.SingleEnemy, strike.TargetMode, "strike target");
            Equal(3, strike.Range, "strike range");
            Equal(1, strike.Effects.Count, "strike effect count");
            True(strike.Effects[0] is DamageTargetInstruction, "strike damage instruction");
            Equal(DamageType.Emp, ((DamageTargetInstruction)strike.Effects[0]).Type, "strike damage type");

            ActionDefinition voidStrike = ActionCatalog.GetDefinition("01002");
            True(voidStrike.Effects[0] is DamageTargetInstruction, "void strike damage instruction");
            Equal(DamageType.Normal, ((DamageTargetInstruction)voidStrike.Effects[0]).Type, "void strike damage type");

            ActionDefinition evade = ActionCatalog.GetDefinition("01009");
            True(evade.Effects[0] is MovePathInstruction, "evade move instruction");
            Equal(3, ((MovePathInstruction)evade.Effects[0]).MaxSteps, "evade max steps");

            ActionDefinition iai = ActionCatalog.GetDefinition("01015");
            Equal(0, iai.BaseCost, "iai cost");
            Equal(1, iai.Range, "iai range");
            True(iai.Exhaust, "iai exhaust");
            Equal(1, iai.Effects.Count, "iai effect count");

            ActionDefinition mikiri = ActionCatalog.GetDefinition("01005");
            True(mikiri.Exhaust, "mikiri exhaust");
            True(mikiri.Effects[0] is DelegateInstruction, "mikiri custom instruction");

            Dictionary<string, ActionDefinition> map = ActionCatalog.CreateSupportedDefinitionMap();
            Equal(7, map.Count, "definition map count");
            True(ReferenceEquals(map["01001"], strike), "definition map shares strike instance");
            True(ReferenceEquals(map["01015"], iai), "definition map shares iai instance");
        }

        private static void GeneratedCardsReferenceSharedDefinitions()
        {
            ActionDefinition nakato = ActionCatalog.GetDefinition("01014");
            True(nakato.Effects[0] is GenerateCardsInstruction, "01014 generate instruction");
            GenerateCardsInstruction generateIai = (GenerateCardsInstruction)nakato.Effects[0];
            Equal(3, generateIai.Count, "01014 generate count");
            True(ReferenceEquals(generateIai.Definition, ActionCatalog.GetDefinition("01015")),
                "01014 should reference the shared 01015 definition");

            ActionDefinition kanpaku = ActionCatalog.GetDefinition("01028");
            True(kanpaku.Effects[0] is GenerateCardsInstruction, "01028 generate instruction");
            GenerateCardsInstruction generateMikiri = (GenerateCardsInstruction)kanpaku.Effects[0];
            Equal(2, generateMikiri.Count, "01028 generate count");
            True(ReferenceEquals(generateMikiri.Definition, ActionCatalog.GetDefinition("01005")),
                "01028 should reference the shared 01005 definition");
        }

        private static void PlayStrikeAndVoidStrike()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);

            ActionInstance strike = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(17, enemy.Hp, "strike should deal 6 EMP base (3 body damage)");

            ActionInstance voidStrike = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            engine.PlayCard(voidStrike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(11, enemy.Hp, "void strike should deal 6 normal damage");
        }

        private static void PlayEvade()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);

            int destination = CellIdAt(engine.Map, 0, -2);
            ActionInstance evade = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01009"), CardZone.Hand);
            engine.PlayCard(evade.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int>
                {
                    CellIdAt(engine.Map, 0, -1),
                    destination,
                }
            });
            Equal(destination, player.CellId, "evade should move up to 3 cells");
        }

        private static void PlayGenerateActions()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            engine.TimeRuler.Set(100);

            ActionInstance nakato = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01014"), CardZone.Hand);
            engine.PlayCard(nakato.InstanceId);
            Equal(3, CountCards(engine, "01015"), "01014 should generate 3 iai");

            engine.TimeRuler.Set(100);
            ActionInstance kanpaku = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01028"), CardZone.Hand);
            engine.PlayCard(kanpaku.InstanceId);
            Equal(2, CountCards(engine, "01005"), "01028 should generate 2 mikiri");

            ActionInstance iai = FindCard(engine, "01015");
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(16, enemy.Hp, "iai should deal 4 normal damage");
        }

        private static void PlayMikiriMarksSelectedCard()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);

            ActionInstance target = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance mikiri = engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { target.InstanceId }
            });
            True(counter.IsMarked(target), "01005 should mark the selected hand card");
        }

        private static BattleEngine CreateBattle(out BattleUnit player, out BattleUnit enemy)
        {
            var map = new HexMap("catalog_test", "Catalog Test", 1);
            foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, 3))
            {
                map.AddCell(coord);
            }
            var engine = new BattleEngine(map);
            player = engine.AddPlayer("test_hero", 50, 0, CellIdAt(map, 0, 0));
            enemy = engine.AddEnemy("test_enemy", 20, 0, 1, CellIdAt(map, 1, 0));
            engine.StartBattle();
            return engine;
        }

        private static int CellIdAt(HexMap map, int q, int r)
        {
            HexCell cell;
            if (!map.TryGetCellAt(new HexCoord(q, r), 0, out cell))
            {
                throw new InvalidOperationException("Missing test map cell (" + q + ", " + r + ").");
            }
            return cell.Id;
        }

        private static int CountCards(BattleEngine engine, string definitionId)
        {
            int count = 0;
            for (int i = 0; i < engine.Cards.Hand.Count; i++)
            {
                if (engine.Cards.Hand[i].Definition.Id == definitionId)
                {
                    count++;
                }
            }
            return count;
        }

        private static ActionInstance FindCard(BattleEngine engine, string definitionId)
        {
            for (int i = 0; i < engine.Cards.Hand.Count; i++)
            {
                if (engine.Cards.Hand[i].Definition.Id == definitionId)
                {
                    return engine.Cards.Hand[i];
                }
            }
            throw new InvalidOperationException("Missing hand card " + definitionId + ".");
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(message + ": expected <" + expected + "> but got <" + actual + ">");
            }
        }

        private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
        {
            var left = new List<T>(expected);
            var right = new List<T>(actual);
            if (left.Count != right.Count)
            {
                throw new Exception(message + ": count " + left.Count + " != " + right.Count);
            }
            for (int i = 0; i < left.Count; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(left[i], right[i]))
                {
                    throw new Exception(message + ": item " + i + " differs");
                }
            }
        }

        private static void Throws<TException>(Action action, string message) where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            catch (Exception other)
            {
                throw new Exception(message + ": expected " + typeof(TException).Name + " but got " + other.GetType().Name);
            }
            throw new Exception(message + ": expected " + typeof(TException).Name);
        }
    }
}
