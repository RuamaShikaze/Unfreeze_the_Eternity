using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Run;

namespace RunCore.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            Run("InitialDeckMatchesTestPreset", InitialDeckMatchesTestPreset);
            Run("RunStartConfigRejectsInvalidDeck", RunStartConfigRejectsInvalidDeck);
            Run("DeckViewAddRemoveAndEvents", DeckViewAddRemoveAndEvents);
            Run("RewardCandidatesUseHeroExclusiveLibrary", RewardCandidatesUseHeroExclusiveLibrary);
            Run("RewardOfferHasThreeDistinctEligibleCards", RewardOfferHasThreeDistinctEligibleCards);
            Run("RewardGeneratorIsDeterministicForSameSeed", RewardGeneratorIsDeterministicForSameSeed);
            Run("RewardRarityScheduleUsesProgressTiers", RewardRarityScheduleUsesProgressTiers);
            Run("RarityWeightsControlCardRarity", RarityWeightsControlCardRarity);
            Run("RewardPoolTooSmallFailsClearly", RewardPoolTooSmallFailsClearly);
            Run("ClaimRewardAddsCardAndCurrency", ClaimRewardAddsCardAndCurrency);
            Run("ClaimRewardValidatesSelection", ClaimRewardValidatesSelection);
            Run("OnlyOneRewardCanBePending", OnlyOneRewardCanBePending);
            Run("DeckConsoleAddRemoveSetClearReset", DeckConsoleAddRemoveSetClearReset);
            Run("DeckConsoleValidatesInputs", DeckConsoleValidatesInputs);
            Run("RunSessionLifecycleAndGlobalAccess", RunSessionLifecycleAndGlobalAccess);

            RunSession.EndRun();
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

        private static void InitialDeckMatchesTestPreset()
        {
            RunState run = FreshTestRun();
            Equal("test_hero", run.HeroId, "hero id");
            Equal("01", run.LibraryOwnerHeroId, "library owner");
            Equal(0, run.StagesCleared, "stages cleared");
            Equal(0, run.Currency, "initial currency");
            Equal(10, run.Deck.Count, "initial deck size");
            SequenceEqual(
                new[]
                {
                    "01028", "01014", "01002", "01009", "01001",
                    "01002", "01002", "01009", "01009", "01009"
                },
                run.Deck.ActionIds,
                "initial deck order");
            Equal(3, run.Deck.CountOf("01002"), "01002 count");
            Equal(1, run.Deck.CountOf("01001"), "01001 count");
            Equal(4, run.Deck.CountOf("01009"), "01009 count");
            Equal(1, run.Deck.CountOf("01028"), "01028 count");
            Equal(1, run.Deck.CountOf("01014"), "01014 count");
            SequenceEqual(run.InitialDeckActionIds, run.Deck.ActionIds, "initial deck snapshot");
            Equal("打击", ActionCatalog.GetInfo("01001").NameZh, "excluded starter 1");
            Equal("回避", ActionCatalog.GetInfo("01009").NameZh, "excluded starter 2");
        }

        private static void RunStartConfigRejectsInvalidDeck()
        {
            RunRewardSettings settings = RunRewardSettings.CreateDefault();
            Throws<ArgumentException>(
                delegate
                {
                    new RunStartConfig("test_hero", "01", new[] { "99999" }, settings, 1);
                },
                "unknown initial card");
            Throws<ArgumentException>(
                delegate
                {
                    new RunStartConfig("test_hero", "01", new string[0], settings, 1);
                },
                "empty initial deck");
            Throws<ArgumentException>(
                delegate
                {
                    new RunStartConfig("test_hero", "01", new[] { "01001" }, settings, 1, -1);
                },
                "negative initial currency");
        }

        private static void DeckViewAddRemoveAndEvents()
        {
            var deck = new RunDeck(TestRunContent.InitialDeckActionIds);
            var events = new List<RunDeckChangedEventArgs>();
            deck.Changed += delegate(object sender, RunDeckChangedEventArgs args) { events.Add(args); };

            IList<string> view = (IList<string>)deck.ActionIds;
            True(view.IsReadOnly, "ActionIds should be a read-only view");
            Throws<NotSupportedException>(delegate { view.Add("01003"); }, "read-only view rejects Add");

            deck.Add("01003", 2);
            Equal(12, deck.Count, "count after add");
            Equal(2, deck.CountOf("01003"), "copies after add");
            Equal("01003", deck.ActionIds[11], "add appends");
            Equal(1, events.Count, "add event count");
            Equal(RunDeckChangeKind.Added, events[0].Kind, "add event kind");
            Equal("01003", events[0].ActionId, "add event id");
            Equal(2, events[0].Amount, "add event amount");
            Equal(12, events[0].DeckSize, "add event size");

            True(deck.TryRemove("01003", 1), "remove one");
            Equal(11, deck.Count, "count after remove");
            Equal(1, deck.CountOf("01003"), "copies after remove");
            Equal(RunDeckChangeKind.Removed, events[1].Kind, "remove event kind");
            Equal(1, events[1].Amount, "remove event amount");

            False(deck.TryRemove("01003", 2), "insufficient copies");
            Equal(11, deck.Count, "failed remove leaves count");
            Equal(2, events.Count, "failed remove emits no event");

            True(deck.TryRemoveAt(0), "remove first copy by index");
            Equal(10, deck.Count, "count after remove-at");
            Equal("01014", deck.ActionIds[0], "remove-at shifts the order");
            Equal(3, events.Count, "remove-at event");
            False(deck.TryRemoveAt(999), "out of range remove-at");

            IReadOnlyList<RunDeckCount> counts = deck.GetCounts();
            Equal("01014", counts[0].ActionId, "grouped counts preserve first appearance");
            Equal(1, counts[0].Count, "01014 count after mutation");
            True(ContainsCount(counts, "01009", 4), "01009 still has four copies");

            deck.Clear();
            Equal(0, deck.Count, "clear empties the deck");
            Equal(RunDeckChangeKind.Cleared, events[3].Kind, "clear event kind");
            Equal(10, events[3].Amount, "clear event amount");
            deck.Clear();
            Equal(4, events.Count, "empty clear emits no event");

            Throws<ArgumentException>(delegate { deck.Add("99999"); }, "unknown add");
            Throws<ArgumentOutOfRangeException>(delegate { deck.Add("01001", 0); }, "zero add");
        }

        private static void RewardCandidatesUseHeroExclusiveLibrary()
        {
            RunRewardSettings settings = RunRewardSettings.CreateDefault();
            SequenceEqual(new[] { "01001", "01009" }, settings.ExcludedActionIds, "default exclusions");
            Equal(3, settings.OfferCount, "default offer count");
            True(settings.RequireBattleReady, "default requires battle-ready cards");
            True(settings.ExcludeDerivedCards, "default excludes derived cards");
            True(settings.ExcludeInitialDeckCards, "default excludes initial deck");
            IReadOnlyList<RuntimeActionInfo> candidates = RewardGenerator.GetCandidates(
                "01",
                settings,
                TestRunContent.InitialDeckActionIds);
            Equal(22, candidates.Count, "reward pool size");
            for (int i = 0; i < candidates.Count; i++)
            {
                RuntimeActionInfo info = candidates[i];
                Equal("exclusive", info.LibraryScope, info.Id + " scope");
                Equal("01", info.OwnerHero, info.Id + " owner");
                NotEqual("01001", info.Id, "strike must not be a reward");
                NotEqual("01009", info.Id, "evade must not be a reward");
                True(ActionCatalog.IsSupported(info.Id), info.Id + " must be battle-ready");
                False(HasKeyword(info, "派生牌"), info.Id + " must not be derived");
                False(ContainsId(TestRunContent.InitialDeckActionIds, info.Id),
                    info.Id + " must not be from the initial deck");
            }
            Equal(0, RewardGenerator.GetCandidates(
                "02",
                settings,
                TestRunContent.InitialDeckActionIds).Count,
                "no library for another owner");
            Throws<InvalidOperationException>(
                delegate { RewardGenerator.GetCandidates("01", settings); },
                "initial-deck exclusion requires the initial deck list");
        }

        private static void RewardOfferHasThreeDistinctEligibleCards()
        {
            RunState run = FreshTestRun();
            RewardOffer offer = run.OpenStageClearReward();
            Equal(3, offer.Options.Count, "offer size");
            Equal(1, offer.Progress, "offer progress");
            Equal(run.RewardSettings.CurrencyPerStageReward, offer.CurrencyAmount, "offer currency");
            Equal(1, run.StagesCleared, "stages cleared after offer");
            True(ReferenceEquals(offer, run.PendingReward), "offer is pending");
            True(run.HasPendingReward, "has pending reward");
            True(ReferenceEquals(offer, RunSession.PendingReward), "session exposes pending reward");

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < offer.Options.Count; i++)
            {
                RewardOption option = offer.Options[i];
                True(seen.Add(option.ActionId), "offer cards must be distinct");
                NotEqual("01001", option.ActionId, "excluded strike");
                NotEqual("01009", option.ActionId, "excluded evade");
                True(ActionCatalog.IsSupported(option.ActionId), "offer card must be battle-ready");
                False(HasKeyword(option.Info, "派生牌"), "offer card must not be derived");
                False(ContainsId(TestRunContent.InitialDeckActionIds, option.ActionId),
                    "offer card must not be from the initial deck");
                True(option.Info != null, "option metadata");
                Equal(option.ActionId, option.Info.Id, "option id matches metadata");
                True(!string.IsNullOrEmpty(option.Info.NameZh), "option display name");
            }
        }

        private static void RewardGeneratorIsDeterministicForSameSeed()
        {
            RunRewardSettings settings = RunRewardSettings.CreateDefault();
            RewardOffer first = RewardGenerator.GenerateOffer(
                "01", 2, settings, new SeededRunRandom(4242), TestRunContent.InitialDeckActionIds);
            RewardOffer second = RewardGenerator.GenerateOffer(
                "01", 2, settings, new SeededRunRandom(4242), TestRunContent.InitialDeckActionIds);
            SequenceEqual(OptionIds(first), OptionIds(second), "same seed and progress give same offer");
            Equal(first.CurrencyAmount, second.CurrencyAmount, "same currency");
            Equal(2, first.Progress, "offer progress");
        }

        private static void RewardRarityScheduleUsesProgressTiers()
        {
            RewardRaritySchedule schedule = RewardRaritySchedule.CreateDefault();
            Equal(3, schedule.Tiers.Count, "default tier count");
            Equal(0, schedule.GetTier(0).MinProgress, "tier at progress 0");
            True(ReferenceEquals(schedule.GetTier(0), schedule.GetTier(2)), "progress 2 stays in early tier");
            Equal(3, schedule.GetTier(3).MinProgress, "tier at progress 3");
            True(ReferenceEquals(schedule.GetTier(3), schedule.GetTier(5)), "progress 5 stays in middle tier");
            Equal(6, schedule.GetTier(6).MinProgress, "tier at progress 6");
            True(ReferenceEquals(schedule.GetTier(6), schedule.GetTier(60)), "late tier is not clamped upward");

            RewardRarityTier early = schedule.GetTier(0);
            RewardRarityTier late = schedule.GetTier(6);
            True(WeightOf(early, RunCardRarities.Common) > WeightOf(late, RunCardRarities.Common),
                "common weight decreases with progress");
            True(WeightOf(early, RunCardRarities.Rare) < WeightOf(late, RunCardRarities.Rare),
                "rare weight increases with progress");
        }

        private static void RarityWeightsControlCardRarity()
        {
            var rareOnly = new RewardRaritySchedule(new[]
            {
                new RewardRarityTier(0, new[] { new RarityWeight(RunCardRarities.Rare, 1) })
            });
            var rareSettings = new RunRewardSettings(
                new[] { "01001", "01009" },
                3,
                0,
                rareOnly,
                false,
                false,
                false);
            RewardOffer rareOffer = RewardGenerator.GenerateOffer(
                "01", 0, rareSettings, new SequenceRandom(new[] { 0, 0, 0, 0, 0, 0 }),
                TestRunContent.InitialDeckActionIds);
            for (int i = 0; i < rareOffer.Options.Count; i++)
            {
                Equal(RunCardRarities.Rare, rareOffer.Options[i].Info.Rarity, "rare-only offer");
            }

            var commonUncommon = new RewardRaritySchedule(new[]
            {
                new RewardRarityTier(0, new[]
                {
                    new RarityWeight(RunCardRarities.Common, 1),
                    new RarityWeight(RunCardRarities.Uncommon, 1)
                })
            });
            var settings = new RunRewardSettings(
                new[] { "01001", "01009" },
                3,
                0,
                commonUncommon,
                false,
                false,
                false);
            var sequence = new SequenceRandom(new[] { 0, 0, 1, 0, 0, 0 });
            RewardOffer offer = RewardGenerator.GenerateOffer(
                "01", 0, settings, sequence, TestRunContent.InitialDeckActionIds);
            Equal(RunCardRarities.Common, offer.Options[0].Info.Rarity, "first weighted rarity");
            Equal(RunCardRarities.Uncommon, offer.Options[1].Info.Rarity, "second weighted rarity");
            Equal(RunCardRarities.Common, offer.Options[2].Info.Rarity, "third weighted rarity");
        }

        private static void RewardPoolTooSmallFailsClearly()
        {
            RunRewardSettings settings = RunRewardSettings.CreateDefault();
            Throws<InvalidOperationException>(
                delegate
                {
                    RewardGenerator.GenerateOffer(
                        "02", 1, settings, new SeededRunRandom(1), TestRunContent.InitialDeckActionIds);
                },
                "empty reward pool");
        }

        private static void ClaimRewardAddsCardAndCurrency()
        {
            RunState run = FreshTestRun();
            var claimedEvents = new List<RewardClaimedEventArgs>();
            run.RewardClaimed += delegate(object sender, RewardClaimedEventArgs args) { claimedEvents.Add(args); };

            RewardOffer offer = run.OpenStageClearReward();
            RewardOption chosen = offer.Options[2];
            string actionId = chosen.ActionId;
            int beforeTotal = run.Deck.Count;
            int beforeCopies = run.Deck.CountOf(actionId);
            int beforeCurrency = run.Currency;

            RewardOption claimed = run.ClaimReward(2);
            Equal(actionId, claimed.ActionId, "claimed card");
            Equal(beforeTotal + 1, run.Deck.Count, "one card added");
            Equal(beforeCopies + 1, run.Deck.CountOf(actionId), "chosen copy count");
            Equal(actionId, run.Deck.ActionIds[run.Deck.Count - 1], "chosen card appended");
            Equal(beforeCurrency + offer.CurrencyAmount, run.Currency, "currency added");
            True(run.PendingReward == null, "pending reward cleared");
            Equal(1, claimedEvents.Count, "claimed event count");
            True(ReferenceEquals(offer, claimedEvents[0].Offer), "claimed event offer");
            Equal(actionId, claimedEvents[0].Chosen.ActionId, "claimed event chosen");
            Equal(offer.CurrencyAmount, claimedEvents[0].CurrencyAdded, "claimed event currency");
            Equal(run.Currency, claimedEvents[0].TotalCurrency, "claimed event total currency");

            Throws<InvalidOperationException>(delegate { run.ClaimReward(0); }, "cannot claim twice");
        }

        private static void ClaimRewardValidatesSelection()
        {
            RunState run = FreshTestRun();
            RewardOffer offer = run.OpenStageClearReward();
            int beforeCount = run.Deck.Count;
            int beforeCurrency = run.Currency;

            Throws<InvalidOperationException>(delegate { new RunState(TestRunContent.CreateStartConfig()).ClaimReward(0); },
                "a fresh run has no pending reward");
            Throws<ArgumentOutOfRangeException>(delegate { run.ClaimReward(99); }, "invalid option index");
            Throws<ArgumentException>(delegate { run.ClaimReward("01001"); }, "excluded card is not offered");
            RewardOption ignored;
            False(run.TryClaimReward(99, out ignored), "TryClaimReward rejects invalid index");
            Equal(beforeCount, run.Deck.Count, "invalid claims do not edit deck");
            Equal(beforeCurrency, run.Currency, "invalid claims do not grant currency");
            True(ReferenceEquals(offer, run.PendingReward), "pending offer survives invalid claims");

            RewardOption claimed;
            True(run.TryClaimReward(0, out claimed), "TryClaimReward accepts a valid option");
            Equal(offer.Options[0].ActionId, claimed.ActionId, "TryClaimReward result");
        }

        private static void OnlyOneRewardCanBePending()
        {
            RunState run = FreshTestRun();
            RewardOffer first = run.OpenStageClearReward();
            Throws<InvalidOperationException>(delegate { run.OpenStageClearReward(); }, "second pending reward");
            Equal(1, run.StagesCleared, "failed second offer does not advance progress");
            True(ReferenceEquals(first, run.PendingReward), "first offer remains pending");

            run.ClaimReward(0);
            RewardOffer second = run.OpenStageClearReward();
            Equal(2, run.StagesCleared, "second offer advances progress");
            Equal(2, second.Progress, "second offer progress");
        }

        private static void DeckConsoleAddRemoveSetClearReset()
        {
            RunState run = FreshTestRun();

            DeckConsoleResult result = DeckConsole.Execute(run, "help");
            True(result.Success, "help succeeds");
            True(result.Message.IndexOf("add <", StringComparison.Ordinal) >= 0, "help describes add");

            result = DeckConsole.Execute(run, "add 01002 2");
            True(result.Success && result.ChangedDeck, "add by id");
            Equal(12, run.Deck.Count, "count after add");
            Equal(5, run.Deck.CountOf("01002"), "01002 copies after add");

            result = DeckConsole.Execute(run, "添加 绝空 1");
            True(result.Success && result.ChangedDeck, "add by name with Chinese command");
            Equal(6, run.Deck.CountOf("01002"), "01002 copies after second add");

            result = DeckConsole.Execute(run, "list");
            True(result.Success, "list succeeds");
            True(result.Message.IndexOf("01002 绝空 ×6", StringComparison.Ordinal) >= 0,
                "list shows copies: " + result.Message);
            True(result.Message.IndexOf("共 13 张", StringComparison.Ordinal) >= 0,
                "list shows total: " + result.Message);

            result = DeckConsole.Execute(run, "remove 01002 1");
            True(result.Success && result.ChangedDeck, "remove one");
            Equal(5, run.Deck.CountOf("01002"), "01002 copies after remove");

            result = DeckConsole.Execute(run, "remove 绝空 all");
            True(result.Success && result.ChangedDeck, "remove all");
            Equal(0, run.Deck.CountOf("01002"), "01002 copies after remove all");
            Equal(7, run.Deck.Count, "deck size after removing 01002");

            result = DeckConsole.Execute(run, "set 01003 3");
            True(result.Success && result.ChangedDeck, "set newly supported card");
            Equal(3, run.Deck.CountOf("01003"), "01003 count after set");
            True(result.Message.IndexOf("无战斗定义", StringComparison.Ordinal) < 0,
                "supported card should not warn: " + result.Message);

            result = DeckConsole.Execute(run, "set 01003 0");
            True(result.Success && result.ChangedDeck, "set zero removes card");
            Equal(0, run.Deck.CountOf("01003"), "01003 removed by set 0");
            Equal(7, run.Deck.Count, "deck size after setting 01003 to zero");

            result = DeckConsole.Execute(run, "set 01002 3");
            True(result.Success && result.ChangedDeck, "set by id");
            Equal(3, run.Deck.CountOf("01002"), "01002 set to initial count");
            result = DeckConsole.Execute(run, "set 01002 3");
            True(result.Success && !result.ChangedDeck, "set to same count is a no-op");

            result = DeckConsole.Execute(run, "clear");
            True(result.Success && result.ChangedDeck, "clear deck");
            Equal(0, run.Deck.Count, "deck empty after clear");

            result = DeckConsole.Execute(run, "reset");
            True(result.Success && result.ChangedDeck, "reset to initial deck");
            Equal(10, run.Deck.Count, "initial deck restored");
            SequenceEqual(run.InitialDeckActionIds, run.Deck.ActionIds, "restored deck order");
            result = DeckConsole.Execute(run, "重置");
            True(result.Success && !result.ChangedDeck, "reset is idempotent");
        }

        private static void DeckConsoleValidatesInputs()
        {
            DeckConsoleResult result = DeckConsole.Execute(null, "list");
            False(result.Success, "list without run fails");
            True(result.Message.IndexOf("没有活动闯关", StringComparison.Ordinal) >= 0,
                "no-run message");
            True(DeckConsole.Execute(null, "help").Success, "help works without run");

            RunState run = FreshTestRun();
            False(DeckConsole.Execute(run, "   ").Success, "empty command");
            False(DeckConsole.Execute(run, "nonsense").Success, "unknown command");
            False(DeckConsole.Execute(run, "add 99999").Success, "unknown card");
            False(DeckConsole.Execute(run, "add 01002 zero").Success, "bad count");
            False(DeckConsole.Execute(run, "add 01002 1000").Success, "count too large");
            False(DeckConsole.Execute(run, "remove 01002 100").Success, "remove too many");
            False(DeckConsole.Execute(run, "add 01002 1 2").Success, "extra arguments");
            Equal(10, run.Deck.Count, "invalid commands do not change deck");

            result = DeckConsole.Execute(run, "add 01001 1");
            True(result.Success, "add remaining starter");
            result = DeckConsole.Execute(run, "remove 01001 全部");
            True(result.Success, "Chinese all alias");
            Equal(0, run.Deck.CountOf("01001"), "01001 removed with Chinese all alias");

            result = DeckConsole.Execute(run, "add 1002 1");
            True(result.Success, "short numeric id");
            Equal(4, run.Deck.CountOf("01002"), "short id maps to 01002");
        }

        private static void RunSessionLifecycleAndGlobalAccess()
        {
            RunSession.EndRun();
            var eventLog = new List<string>();
            Action<RunState> started = delegate(RunState state) { eventLog.Add("started:" + state.HeroId); };
            Action<RunState> ended = delegate(RunState state) { eventLog.Add("ended:" + state.HeroId); };
            RunSession.RunStarted += started;
            RunSession.RunEnded += ended;
            try
            {
                RunState first = RunSession.StartTestRun(7);
                True(ReferenceEquals(first, RunSession.Current), "current after start");
                True(RunSession.HasActiveRun, "has active run");
                True(ReferenceEquals(first.Deck, RunSession.Deck), "session exposes deck");
                True(ReferenceEquals(first, RunSession.EnsureTestRun()), "EnsureTestRun keeps current run");
                Equal(1, eventLog.Count, "start event");

                RunState second = RunSession.StartNewRun(TestRunContent.CreateStartConfig(8));
                True(ReferenceEquals(second, RunSession.Current), "current after replacement");
                Equal(3, eventLog.Count, "run event ordering");
                Equal("ended:test_hero", eventLog[1], "replacement ends previous run first");
                Equal("started:test_hero", eventLog[2], "replacement then starts new run");

                RewardOffer offer = second.OpenStageClearReward();
                True(ReferenceEquals(offer, RunSession.PendingReward), "session exposes pending reward");
                second.ClaimReward(0);
                True(RunSession.PendingReward == null, "session pending reward clears after claim");

                RunSession.EndRun();
                True(RunSession.Current == null, "current cleared by EndRun");
                False(RunSession.HasActiveRun, "no active run after EndRun");
                Equal(4, eventLog.Count, "end event");
                Equal("ended:test_hero", eventLog[3], "end event state");
            }
            finally
            {
                RunSession.RunStarted -= started;
                RunSession.RunEnded -= ended;
                RunSession.EndRun();
            }
        }

        private static RunState FreshTestRun()
        {
            RunSession.EndRun();
            return RunSession.StartTestRun(20261218);
        }

        private static List<string> OptionIds(RewardOffer offer)
        {
            var ids = new List<string>(offer.Options.Count);
            for (int i = 0; i < offer.Options.Count; i++)
            {
                ids.Add(offer.Options[i].ActionId);
            }
            return ids;
        }

        private static bool ContainsCount(IReadOnlyList<RunDeckCount> counts, string actionId, int expected)
        {
            for (int i = 0; i < counts.Count; i++)
            {
                if (string.Equals(counts[i].ActionId, actionId, StringComparison.Ordinal) &&
                    counts[i].Count == expected)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsId(IReadOnlyList<string> actionIds, string actionId)
        {
            for (int i = 0; i < actionIds.Count; i++)
            {
                if (string.Equals(actionIds[i], actionId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasKeyword(RuntimeActionInfo info, string keyword)
        {
            if (info == null || info.Keywords == null)
            {
                return false;
            }
            for (int i = 0; i < info.Keywords.Count; i++)
            {
                if (string.Equals(info.Keywords[i], keyword, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static int WeightOf(RewardRarityTier tier, string rarity)
        {
            for (int i = 0; i < tier.Weights.Count; i++)
            {
                if (string.Equals(tier.Weights[i].Rarity, rarity, StringComparison.Ordinal))
                {
                    return tier.Weights[i].Weight;
                }
            }
            return 0;
        }

        private static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }

        private static void False(bool condition, string message)
        {
            if (condition)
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

        private static void NotEqual<T>(T unexpected, T actual, string message)
        {
            if (EqualityComparer<T>.Default.Equals(unexpected, actual))
            {
                throw new Exception(message + ": did not expect <" + actual + ">");
            }
        }

        private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
        {
            var left = new List<T>(expected);
            var right = new List<T>(actual);
            if (left.Count != right.Count)
            {
                throw new Exception(message + ": expected count " + left.Count + " but got " + right.Count);
            }
            for (int i = 0; i < left.Count; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(left[i], right[i]))
                {
                    throw new Exception(
                        message + ": expected <" + left[i] + "> at " + i + " but got <" + right[i] + ">");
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
            catch (Exception exception)
            {
                throw new Exception(
                    message + ": expected " + typeof(TException).Name + " but got " + exception.GetType().Name +
                    ": " + exception.Message);
            }
            throw new Exception(message + ": expected " + typeof(TException).Name + " but no exception was thrown");
        }

        private sealed class SequenceRandom : IRunRandomSource
        {
            private readonly int[] _values;
            private int _index;

            public SequenceRandom(int[] values)
            {
                _values = values;
            }

            public int NextInt(int maxExclusive)
            {
                if (maxExclusive <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(maxExclusive));
                }
                if (_index >= _values.Length)
                {
                    throw new InvalidOperationException("Scripted random values exhausted.");
                }
                int value = _values[_index++];
                if (value < 0 || value >= maxExclusive)
                {
                    throw new InvalidOperationException(
                        "Scripted random " + value + " is outside [0, " + maxExclusive + ").");
                }
                return value;
            }
        }
    }
}
