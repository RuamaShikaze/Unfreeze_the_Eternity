using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;

namespace CardCatalog.Tests
{
    internal static partial class Program
    {
        private static void SecondWaveDiscardAndCost()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            ActionInstance filler1 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance filler2 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            ActionInstance tenshin = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01037"), CardZone.Hand);
            engine.PlayCard(tenshin.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { filler1.InstanceId, filler2.InstanceId }
            });
            Equal(2, CountCards(engine, "01015"), "01037 should generate 2 居合");
            Equal(CardZone.Discard, filler1.Zone, "01037 should discard selected card 1");
            Equal(CardZone.Discard, filler2.Zone, "01037 should discard selected card 2");

            engine = CreateBattle(out player, out enemy);
            ActionInstance chosoku = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01047"), CardZone.Hand);
            ActionInstance rebuild = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01017"), CardZone.Hand);
            engine.PlayCard(rebuild.InstanceId);
            Equal(70, engine.TimeRuler.Current, "01047 discarded resolve should add 20 time");
            True(chosoku.Zone == CardZone.Discard || chosoku.Zone == CardZone.Hand,
                "01047 should remain a real card after discard-playback");

            engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);
            ActionInstance marked = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01048"), CardZone.Hand);
            ActionInstance mikiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { marked.InstanceId }
            });
            Equal(0, engine.CalculateCost(marked), "counter-marked 01048 should cost 0");

            engine = CreateBattle(out player, out enemy);
            ActionInstance f1 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance f2 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            ActionInstance discardSetup = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01037"), CardZone.Hand);
            ActionInstance gotofu = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01049"), CardZone.Hand);
            engine.PlayCard(discardSetup.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { f1.InstanceId, f2.InstanceId }
            });
            Equal(15, engine.CalculateCost(gotofu), "01049 cost should drop by 15 per discarded card");

            engine = CreateBattle(out player, out enemy);
            ActionInstance filler = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance meikyo = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01055"), CardZone.Hand);
            engine.PlayCard(meikyo.InstanceId);
            True(engine.HasPendingDiscard, "01055 should leave a pending discard selection");
            Equal(1, engine.PendingDiscardCount, "01055 pending discard count");
            engine.ResolvePendingDiscard(new List<int> { filler.InstanceId });
            True(!engine.HasPendingDiscard, "pending discard should resolve");
            Equal(CardZone.Discard, filler.Zone, "selected card should be discarded");

            engine = CreateBattle(out player, out enemy);
            filler = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01002"));
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01003"));
            ActionInstance ranko = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01056"), CardZone.Hand);
            engine.PlayCard(ranko.InstanceId);
            True(engine.HasPendingDiscard, "01056 should leave a pending discard selection");
            engine.ResolvePendingDiscard(new List<int> { filler.InstanceId });
        }

        private static void SecondWaveMovementAndDelay()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            ActionInstance tsubame = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01030"), CardZone.Hand);
            engine.PlayCard(tsubame.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(11, enemy.Hp, "01030 damage");
            Equal(CellIdAt(engine.Map, -2, 0), player.CellId, "01030 should retreat 2 cells");
            engine.EndPlayerTurn();
            ActionInstance nidan = FindCard(engine, "01031");
            True(nidan.RecordedCellId.HasValue, "01031 should remember the initial cell");
            engine.PlayCard(nidan.InstanceId);
            Equal(CellIdAt(engine.Map, 0, 0), player.CellId, "01031 should teleport to recorded cell");
            Equal(6, enemy.Hp, "01031 should damage the enemy in radius 1");

            engine = CreateBattle(out player, out enemy);
            ActionInstance echo = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01043"), CardZone.Hand);
            ActionInstance wind = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01007"), CardZone.Hand);
            engine.PlayCard(echo.InstanceId);
            engine.PlayCard(wind.InstanceId);
            Equal(65, engine.TimeRuler.Current, "01043 should double the next Insight effect");

            engine = CreateBattle(out player, out enemy);
            ActionInstance muso = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01046"), CardZone.Hand);
            ActionInstance evade = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01009"), CardZone.Hand);
            engine.PlayCard(muso.InstanceId);
            engine.PlayCard(evade.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int>
                {
                    CellIdAt(engine.Map, -1, 0),
                    CellIdAt(engine.Map, -2, 0),
                    CellIdAt(engine.Map, -3, 0)
                }
            });
            Equal(CellIdAt(engine.Map, -3, 0), player.CellId, "01046 should double movement limits");

            engine = CreateBattle(out player, out enemy);
            ActionInstance filler = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance kage = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01042"), CardZone.Hand);
            engine.PlayCard(kage.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int>
                {
                    CellIdAt(engine.Map, -1, 0),
                    CellIdAt(engine.Map, -2, 0),
                    CellIdAt(engine.Map, -3, 0)
                }
            });
            Equal(CellIdAt(engine.Map, -3, 0), player.CellId, "01042 should move 3 cells");
            True(engine.HasPendingDiscard, "01042 should schedule a discard after moving");
            engine.ResolvePendingDiscard(new List<int> { filler.InstanceId });
            True(!engine.HasPendingDiscard, "01042 discard should resolve");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01001"));
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01002"));
            ActionInstance utsusemi = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01050"), CardZone.Hand);
            engine.PlayCard(utsusemi.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { CellIdAt(engine.Map, -1, 0) }
            });
            Equal(CellIdAt(engine.Map, -1, 0), player.CellId, "01050 should move one cell");
            Equal(2, engine.Cards.Hand.Count, "01050 should draw two cards");
        }

        private static void SecondWaveIaiStances()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            BattleUnit second = engine.AddEnemy("second", 20, 0, 1, CellIdAt(engine.Map, 2, 0));
            ActionInstance washio = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01036"), CardZone.Hand);
            ActionInstance iai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.PlayCard(washio.InstanceId);
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(12, enemy.Hp, "01036 should add 4 to 居合");
            Equal(20, second.Hp, "01036 should not splash");

            engine = CreateBattle(out player, out enemy);
            second = engine.AddEnemy("second", 20, 0, 1, CellIdAt(engine.Map, 2, 0));
            ActionInstance tsukikage = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01034"), CardZone.Hand);
            iai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.PlayCard(tsukikage.InstanceId);
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(16, enemy.Hp, "01034 should still hit the primary target");
            Equal(16, second.Hp, "01034 should splash equal damage to another enemy in radius 2");

            engine = CreateBattle(out player, out enemy);
            ActionInstance hien = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01035"), CardZone.Hand);
            iai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            engine.PlayCard(hien.InstanceId);
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(CellIdAt(engine.Map, 2, 0), player.CellId, "01035 should move behind the target");

            engine = CreateBattle(out player, out enemy);
            ActionInstance niten = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01032"), CardZone.Hand);
            ActionInstance strike = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            engine.PlayCard(niten.InstanceId);
            engine.PlayCard(strike.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(11, enemy.Hp, "01032 should add an equal segment of the other damage type");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Exhaust);
            engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Exhaust);
            ActionInstance setsuna = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01044"), CardZone.Hand);
            engine.PlayCard(setsuna.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(12, enemy.Hp, "01044 should play all exhausted 居合 against the target");
        }

        private static void SecondWaveCounterStances()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            var counter = new CounterModule(engine, 1);
            ActionInstance yomikiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01038"), CardZone.Hand);
            ActionInstance iai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            ActionInstance mikiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            engine.PlayCard(yomikiri.InstanceId);
            engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { iai.InstanceId }
            });
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            engine.Damage.Deal(new DamageSegment
            {
                Target = player,
                Source = enemy,
                Amount = 1,
                Type = DamageType.Normal,
                Origin = DamageOrigin.EnemyAttack
            });
            Equal(1, CountCards(engine, "01015"), "01038 should generate one 居合 on counter success");

            engine = CreateBattle(out player, out enemy);
            counter = new CounterModule(engine, 1);
            ActionInstance tsukuyomi = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01040"), CardZone.Hand);
            iai = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01015"), CardZone.Hand);
            mikiri = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01005"), CardZone.Hand);
            engine.PlayCard(tsukuyomi.InstanceId);
            engine.PlayCard(mikiri.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { iai.InstanceId }
            });
            engine.PlayCard(iai.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            engine.Damage.Deal(new DamageSegment
            {
                Target = player,
                Source = enemy,
                Amount = 1,
                Type = DamageType.Normal,
                Origin = DamageOrigin.EnemyAttack
            });
            Equal(12, enemy.Hp, "01040 should double counter damage");
        }

        private static void SecondWaveIntentAndTriggers()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            engine.SetEnemyIntent(enemy.Id, new EnemyIntent("移动",
                new EnemyMoveStep(CellIdAt(engine.Map, 0, 1))));
            ActionInstance mumyo = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01033"), CardZone.Hand);
            engine.PlayCard(mumyo.InstanceId);
            True(enemy.CurrentIntent == null, "01033 should clear a move intent");
            Equal(CardZone.Exhaust, mumyo.Zone, "01033 should be exhausted");

            engine = CreateBattle(out player, out enemy);
            engine.SetEnemyIntent(enemy.Id, AttackIntent());
            ActionInstance zanshin = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01039"), CardZone.Hand);
            engine.PlayCard(zanshin.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(10, enemy.Hp, "01039 damage");
            Equal(1, CountCards(engine, "01005"), "01039 should gain a 见切 after an attack-intent target survives");

            engine = CreateBattle(out player, out enemy);
            ActionInstance nfc = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01053"), CardZone.Hand);
            ActionInstance followUp = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01041"), CardZone.Hand);
            engine.PlayCard(nfc.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            engine.PlayCard(followUp.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(16, enemy.Hp, "01053 should trigger once when the next card is played");

            engine = CreateBattle(out player, out enemy);
            ActionInstance watagawa = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01045"), CardZone.Hand);
            engine.PlayCard(watagawa.InstanceId);
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01001"));
            engine.Cards.CreateCardInDrawPile(ActionCatalog.GetDefinition("01002"));
            engine.EndPlayerTurn();
            True(engine.HasPendingDiscard, "01045 should defer its start-of-turn discard");
            engine.ResolvePendingDiscard(new List<int> { engine.Cards.Hand[0].InstanceId });
            True(!engine.HasPendingDiscard, "01045 discard should be resolvable");
        }

        private static void SecondWaveAreaAttacks()
        {
            BattleUnit player;
            BattleUnit enemy;
            BattleEngine engine = CreateBattle(out player, out enemy);
            enemy.Shield = 6;
            ActionInstance oscillation = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01051"), CardZone.Hand);
            engine.PlayCard(oscillation.InstanceId, new ActionPlayRequest { TargetCellId = enemy.CellId });
            Equal(0, enemy.Shield, "01051 should break the shield");
            Equal(17, enemy.Hp, "01051 should repeat after one shield break");

            engine = CreateBattle(out player, out enemy);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01007"), CardZone.Hand);
            engine.Cards.CreateCardInZone(ActionCatalog.GetDefinition("01007"), CardZone.Hand);
            ActionInstance beam = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01052"), CardZone.Hand);
            engine.PlayCard(beam.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
            Equal(16, enemy.Hp, "01052 should deal one 5-EMP hit per Insight in hand");

            engine = CreateBattle(out player, out enemy);
            BattleUnit behind = engine.AddEnemy("behind", 20, 0, 1, CellIdAt(engine.Map, -1, 0));
            ActionInstance slash = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01054"), CardZone.Hand);
            engine.PlayCard(slash.InstanceId, new ActionPlayRequest
            {
                TargetCellId = CellIdAt(engine.Map, 2, 0)
            });
            Equal(18, enemy.Hp, "01054 should hit the enemy in the aimed sector");
            Equal(20, behind.Hp, "01054 should not hit the opposite enemy");

            engine = CreateBattle(out player, out enemy);
            BattleUnit big = engine.AddEnemy("big", 50, 0, 1, CellIdAt(engine.Map, 0, 1));
            ActionInstance costFiller1 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01001"), CardZone.Hand);
            ActionInstance costFiller2 = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01002"), CardZone.Hand);
            ActionInstance costSetup = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01037"), CardZone.Hand);
            ActionInstance gotofu = engine.Cards.CreateCardInZone(
                ActionCatalog.GetDefinition("01049"), CardZone.Hand);
            engine.PlayCard(costSetup.InstanceId, new ActionPlayRequest
            {
                SelectedCardIds = new List<int> { costFiller1.InstanceId, costFiller2.InstanceId }
            });
            engine.PlayCard(gotofu.InstanceId, new ActionPlayRequest { TargetCellId = big.CellId });
            Equal(29, big.Hp, "01049 should deal 7 damage three times in its area");
        }

        private static EnemyIntent AttackIntent()
        {
            var region = new RegionDefinition("test_attack_intent");
            region.AddCell(HexCoord.Origin);
            return new EnemyIntent("attack", new EnemyAttackStep(region, DamageType.Normal));
        }
    }
}
