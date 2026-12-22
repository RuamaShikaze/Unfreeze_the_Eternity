using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.BattleUI;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Run;

internal static class Program
{
    private static int _failures;

    private static int Main()
    {
        TestCardReferences();
        TestHandSelectionSpec();
        TestCounterMoveHint();
        TestLifecycleRunState();
        TestMovedAttackPreview();
        TestEnemyAiAttackPreview();
        Console.WriteLine(_failures == 0 ? "BattleUi logic preview tests: all passed" : "BattleUi logic preview tests: " + _failures + " failed");
        return _failures == 0 ? 0 : 1;
    }

    private static void TestLifecycleRunState()
    {
        RunSession.EndRun();
        LifecycleRunState.ResetLevelProgress();
        Check(LifecycleRunState.UnlockedLevelIndex == 1, "lifecycle: new run starts at level 1");

        IReadOnlyList<LifecycleLevelInfo> levels = LifecycleRunState.GetLevels();
        Check(levels.Count == 5, "lifecycle: five placeholder levels are exposed");
        Check(levels.Count == 5 && levels[0].Unlocked && !levels[1].Unlocked,
            "lifecycle: only level 1 starts unlocked");
        Check(!LifecycleRunState.TrySetCurrentLevel(2), "lifecycle: locked level cannot be selected");
        Check(LifecycleRunState.TrySetCurrentLevel(1), "lifecycle: unlocked level can be selected");

        Check(!RunSession.HasActiveRun, "lifecycle: no run session is active before start");
        RunState run = RunSession.StartTestRun();
        Check(run != null && RunSession.HasActiveRun && run.Deck.Count == 10 && run.Currency == 0,
            "lifecycle: start creates a fresh run with the test deck");

        RewardOffer offer = run.OpenStageClearReward();
        Check(offer != null && offer.Options.Count == 3,
            "lifecycle: stage clear reward has three card choices");
        Check(offer != null && offer.CurrencyAmount > 0 &&
              offer.Options[0].Info != null && !string.IsNullOrEmpty(offer.Options[0].Info.NameZh),
            "lifecycle: reward exposes currency and catalog card data");
        Check(run.PendingReward == offer, "lifecycle: reward becomes the pending run reward");

        int deckBefore = run.Deck.Count;
        int currencyBefore = run.Currency;
        RewardOption chosen = null;
        bool claimed = run.TryClaimReward(0, out chosen);
        Check(claimed && chosen != null, "lifecycle: reward can be claimed");
        Check(claimed && run.Deck.Count == deckBefore + 1 &&
              chosen != null && run.Deck.CountOf(chosen.ActionId) > 0,
            "lifecycle: claimed card is added to the run deck");
        Check(claimed && run.Currency == currencyBefore + offer.CurrencyAmount &&
              run.PendingReward == null,
            "lifecycle: claimed reward pays currency and clears pending");

        LifecycleRunState.CompleteLevel(1);
        Check(LifecycleRunState.IsLevelCleared(1) &&
              LifecycleRunState.UnlockedLevelIndex == 2,
            "lifecycle: clearing a level unlocks the next");
        Check(LifecycleRunState.TrySetCurrentLevel(2),
            "lifecycle: newly unlocked level can be selected");

        run = RunSession.StartTestRun();
        LifecycleRunState.ResetLevelProgress();
        Check(run != null && run.Deck.Count == 10 && run.Currency == 0 &&
              run.PendingReward == null,
            "lifecycle: starting a new run resets deck, currency and pending reward");
        Check(LifecycleRunState.UnlockedLevelIndex == 1 &&
              !LifecycleRunState.IsLevelCleared(1),
            "lifecycle: starting a new run clears the placeholder level progress");

        RunSession.EndRun();
        Check(!RunSession.HasActiveRun, "lifecycle: ending a run clears the active run");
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
        Check(CardInfoFormatter.EffectSummary(ActionCatalog.GetDefinition("01005")).Contains("逆构标记"),
            "card reference: counter-mark primitive has a readable summary");
        Check(CardInfoFormatter.TargetModeLabel(ActionCatalog.GetInfo("01001")).Contains("单体敌方"),
            "card reference: catalog target label describes the target mode");
        Check(CardInfoFormatter.CategoryLabel(ActionCategory.Status) == "状态"
                && CardInfoFormatter.CategoryLabel(ActionCategory.Quest) == "任务"
                && CardInfoFormatter.CategoryLabel(ActionCategory.Story) == "剧情"
                && CardInfoFormatter.CategoryLabel(ActionCategory.Special) == "特殊"
                && CardInfoFormatter.CategoryLabel(ActionCategory.Assist) == "协助者",
            "card category labels: new classification labels");
    }

    private static void TestHandSelectionSpec()
    {
        HandSelectionSpec markSpec = HandSelectionSpec.Analyze(ActionCatalog.GetDefinition("01005"));
        Check(markSpec != null && markSpec.HasSelection && markSpec.UsesMarkCounter,
            "hand selection: 见切 requires hand selection UI");
        Check(markSpec != null && !markSpec.NeedsSelectionForRangeFormula &&
              markSpec.MinimumCount == 0 && markSpec.MaximumCount == 1,
            "hand selection: 见切 allows one optional marked card");
        Check(markSpec != null && markSpec.Describe().Contains("最多 1 张"),
            "hand selection: 见切 describes its selection limit");
        Check(HandSelectionSpec.Analyze(ActionCatalog.GetDefinition("01001")) == null,
            "hand selection: unrelated cards need no selection UI");

        var dynamicDefinition = new ActionDefinition
        {
            Id = "test_dynamic_selection",
            Name = "动态射程测试",
            TargetMode = TargetMode.Cell,
            Range = 0,
            RangeFormula = ActionRangeFormula.SelectedCardCount()
        };
        dynamicDefinition.AddEffect(
            BasicEffects.ExhaustSelectedHandCards,
            new ExhaustSelectedHandCardsParameters("x", 1, -1));
        HandSelectionSpec dynamicSpec = HandSelectionSpec.Analyze(dynamicDefinition);
        Check(dynamicSpec != null && dynamicSpec.NeedsSelectionForRangeFormula &&
              dynamicSpec.UsesExhaustSelected,
            "hand selection: selected count can drive target range");
        Check(dynamicSpec != null && dynamicSpec.MinimumCount == 1 && dynamicSpec.MaximumCount == -1,
            "hand selection: exhaust-selected minimum and unlimited maximum are exposed");

        var nestedDefinition = new ActionDefinition
        {
            Id = "test_nested_selection",
            Name = "嵌套选牌测试",
            TargetMode = TargetMode.Cell,
            Range = 0
        };
        nestedDefinition.AddEffect(
            BasicEffects.Sequence,
            new SequenceEffectParameters(new[]
            {
                new EffectUse(
                    BasicEffects.ExhaustSelectedHandCards,
                    new ExhaustSelectedHandCardsParameters("x", 1, 2))
            }));
        HandSelectionSpec nestedSpec = HandSelectionSpec.Analyze(nestedDefinition);
        Check(nestedSpec != null && nestedSpec.UsesExhaustSelected &&
              nestedSpec.MinimumCount == 1 && nestedSpec.MaximumCount == 2,
            "hand selection: requirements inside high-order effects are found");

        var manualMarkDefinition = new ActionDefinition
        {
            Id = "test_manual_mark",
            Name = "手动逆构测试",
            TargetMode = TargetMode.Self,
            Range = 0
        };
        manualMarkDefinition.AddEffect(
            CounterEffects.MarkCounter,
            new MarkCounterParameters(false));
        HandSelectionSpec manualMarkSpec = HandSelectionSpec.Analyze(manualMarkDefinition);
        Check(manualMarkSpec != null && manualMarkSpec.UsesMarkCounter &&
              manualMarkSpec.MinimumCount == 0 && manualMarkSpec.MaximumCount == 1,
            "hand selection: a manual mark card still exposes optional one-card selection");

        HandSelectionSpec discardSpec = HandSelectionSpec.Analyze(ActionCatalog.GetDefinition("01037"));
        Check(discardSpec != null && discardSpec.UsesDiscardSelected &&
              discardSpec.MinimumCount == 2 && discardSpec.MaximumCount == 2 &&
              discardSpec.DescribePurpose() == "选择要丢弃的手牌",
            "hand selection: 转心架势 exposes a strict two-card discard selection");
        HandSelectionSpec deferredSpec = HandSelectionSpec.ForDeferredDiscard(2);
        Check(deferredSpec != null && deferredSpec.IsDeferredDiscard &&
              deferredSpec.UsesDiscardSelected &&
              deferredSpec.MinimumCount == 2 && deferredSpec.MaximumCount == 2,
            "hand selection: deferred discard exposes its own selection contract");
    }

    private static void TestCounterMoveHint()
    {
        HexMap map = BuildDiskMap(3);
        int playerCell = FindCell(map, 0, 0);
        int enemyCell = FindCell(map, 2, 0);
        BattleEngine engine = new BattleEngine(map, new BattleRules(), new SeededRandom(3));
        engine.AddPlayer("P", 40, 0, playerCell);
        engine.AddEnemy("E", 20, 0, 1, enemyCell);
        engine.StartBattle();
        var counter = new CounterModule(engine, 1);
        ActionInstance card = engine.Cards.CreateCardInZone(
            ActionCatalog.GetDefinition("01009"), CardZone.Hand);
        Check(counter.MarkForCounter(card), "counter move: 回避 can be marked");

        string tooltip = CardInfoFormatter.FullTooltip(engine, card, counter);
        Check(tooltip.Contains("准备说明"),
            "counter move: marked movement card explains that its path executes on trigger");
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
            EnemyAiSpawner.Spawn(engine, planner, "0101", enemyCell);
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
