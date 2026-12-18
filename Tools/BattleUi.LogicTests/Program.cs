using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.BattleUI;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        TestCardReferences();
        TestMovedAttackPreview();
        TestEnemyAiAttackPreview();
        Console.WriteLine(_failures == 0 ? "BattleUi logic preview tests: all passed" : "BattleUi logic preview tests: " + _failures + " failed");
        return _failures == 0 ? 0 : 1;
    }

    private static void TestCardReferences()
    {
        ActionDefinition kanpaku = ActionCatalog.GetDefinition("01028");
        IReadOnlyList<ActionDefinition> references = CardInfoFormatter.GetReferencedCards(kanpaku);
        Check(references.Count == 1 && references[0].Id == "01005",
            "card reference: 看破 names 见切");
        Check(CardInfoFormatter.Description(kanpaku).Contains("见切"),
            "card reference: 看破 description includes 见切");

        ActionDefinition nakato = ActionCatalog.GetDefinition("01014");
        references = CardInfoFormatter.GetReferencedCards(nakato);
        Check(references.Count == 1 && references[0].Id == "01015",
            "card reference: 纳刀架势 names 居合");
        Check(CardInfoFormatter.Description(nakato).Contains("居合"),
            "card reference: 纳刀架势 description includes 居合");

        ActionDefinition strike = ActionCatalog.GetDefinition("01001");
        Check(CardInfoFormatter.GetReferencedCards(strike).Count == 0,
            "card reference: card without references has none");
        Check(CardInfoFormatter.CostPreviewLabel(strike) == "15",
            "card reference: preview cost label comes from the runtime catalog");
        Check(CardInfoFormatter.EffectSummary(kanpaku).Contains("见切"),
            "card reference: generated-card fallback summary names 见切");
    }

    private static void TestMovedAttackPreview()
    {
        HexMap map = BuildDiskMap(4);
        int playerCell = FindCell(map, 0, 0);
        int enemyCell = FindCell(map, 4, 0);
        int destination = FindCell(map, 2, 0);
        BattleEngine engine = new BattleEngine(map, new BattleRules(), new SeededRandom(7));
        engine.AddPlayer("P", 40, 0, playerCell);
        BattleUnit enemy = engine.AddEnemy("E", 20, 0, 5, enemyCell);
        engine.StartBattle();

        RegionDefinition region = new RegionDefinition("test_preview_attack", "preview");
        foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, 1))
        {
            RegionCellData data = region.AddCell(coord);
            if (coord.Q == 0 && coord.R == 0)
            {
                data.AddValue(3);
                data.AddValue(3);
            }
            else
            {
                data.AddValue(2);
            }
        }
        engine.SetEnemyIntent(enemy.Id, new EnemyIntent(
            "advance-attack",
            new EnemyMoveStep(destination),
            new EnemyAttackStep(region, DamageType.Normal)));

        List<EnemyIntentPreview> previews = IntentPreviewBuilder.Build(engine);
        Check(previews.Count == 1, "moved attack: one enemy preview");
        if (previews.Count != 1)
        {
            return;
        }
        EnemyIntentPreview preview = previews[0];
        Check(preview.MoveSegments.Count == 1, "moved attack: movement segment predicted");
        Check(preview.MoveSegments.Count == 1 && preview.MoveSegments[0].ToCellId == destination, "moved attack: destination predicted");
        Check(preview.HasAttack, "moved attack: attack detected");
        Check(preview.IconText == "攻", "moved attack: attack icon");
        Check(preview.Hits.Count == 7, "moved attack: attack cells resolved at the post-move anchor");
        Check(preview.FinalCellId == destination, "moved attack: final cell is the destination");

        IntentThreatHit centerHit = null;
        for (int i = 0; i < preview.Hits.Count; i++)
        {
            if (preview.Hits[i].CellId == destination)
            {
                centerHit = preview.Hits[i];
                break;
            }
        }
        Check(centerHit != null, "moved attack: anchor cell is in the threat footprint");
        if (centerHit != null)
        {
            Check(Math.Abs(centerHit.TotalValue - 6d) < 0.0001d, "moved attack: multi-value cells sum chronologically");
            Check(centerHit.Segments == 2, "moved attack: segment count preserved");
        }
    }

    private static void TestEnemyAiAttackPreview()
    {
        HexMap map = BuildDiskMap(5);
        int playerCell = FindCell(map, 0, 0);
        int enemyCell = FindCell(map, 3, 0);
        EnemyAiCatalog catalog = EnemyAiTestContent.CreateCatalog();

        for (int seed = 1; seed <= 40; seed++)
        {
            BattleEngine engine = new BattleEngine(map, new BattleRules(), new SeededRandom(seed));
            engine.AddPlayer("P", 40, 0, playerCell);
            EnemyAiPlanner planner = new EnemyAiPlanner(catalog);
            engine.SetIntentPlanner(planner);
            EnemyAiSpawner.Spawn(engine, planner, "shi_xu_xun_wei", enemyCell);
            engine.StartBattle();

            List<EnemyIntentPreview> previews = IntentPreviewBuilder.Build(engine);
            if (previews.Count == 0)
            {
                continue;
            }
            EnemyIntentPreview preview = previews[0];
            if (!preview.HasAttack)
            {
                continue;
            }

            Check(preview.Hits.Count > 0, "enemyai: custom attack step exposes a usable preview");
            Check(preview.IconText == "攻", "enemyai: attack intent icon");
            for (int i = 0; i < preview.MoveSegments.Count; i++)
            {
                Check(preview.MoveSegments[i].ToCellId > 0, "enemyai: movement destination is known");
            }
            Console.WriteLine("EnemyAI attack preview found with seed " + seed + ", hits=" + preview.Hits.Count +
                              ", moves=" + preview.MoveSegments.Count);
            return;
        }
        Fail("enemyai: no attack intent appeared across 40 deterministic seeds");
    }

    private static HexMap BuildDiskMap(int radius)
    {
        var map = new HexMap("preview_test", "Preview Test", 1);
        foreach (HexCoord coord in HexMath.GetDisk(HexCoord.Origin, radius))
        {
            map.AddCell(coord);
        }
        return map;
    }

    private static int FindCell(HexMap map, int q, int r)
    {
        HexCell cell;
        if (!map.TryGetCellAt(new HexCoord(q, r), out cell))
        {
            throw new InvalidOperationException("Missing cell (" + q + "," + r + ").");
        }
        return cell.Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition)
        {
            Fail(name);
        }
        else
        {
            Console.WriteLine("PASS " + name);
        }
    }

    private static void Fail(string message)
    {
        _failures++;
        Console.WriteLine("FAIL " + message);
    }
}
