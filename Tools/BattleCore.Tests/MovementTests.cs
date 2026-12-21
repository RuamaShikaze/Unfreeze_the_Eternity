using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;

namespace BattleCore.Tests
{
    internal static class MovementTests
    {
        [Test]
        public static void NormalMoveStopsBeforeOccupiedCell()
        {
            var world = new TestWorld();
            world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance move = world.GiveCard(TestCards.MoveCard("move", 0, 2));

            world.Engine.PlayCard(move.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { world.CellId(1, 0), world.CellId(2, 0) }
            });

            Assert.Equal(world.CellId(0, 0), world.Player.CellId);
        }

        [Test]
        public static void GhostMovePassesThroughEnemyAndStopsOnEmptyCell()
        {
            var world = new TestWorld();
            world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance move = world.GiveCard(TestCards.MoveCard("ghost_move", 0, 2, MovementTraits.Ghost));

            world.Engine.PlayCard(move.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { world.CellId(1, 0), world.CellId(2, 0) }
            });

            Assert.Equal(world.CellId(2, 0), world.Player.CellId);
            Assert.Equal(world.CellId(1, 0), world.Engine.Board.GetUnitAt(world.CellId(1, 0)).CellId);
            Assert.Equal(2, world.EventsOfType(BattleEventType.UnitMoved)[0].Amount);
        }

        [Test]
        public static void GhostCannotStopOnEnemyAndCannotEnterObstacle()
        {
            var world = new TestWorld();
            world.AddEnemy(1, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance stopOnEnemy = world.GiveCard(TestCards.MoveCard("ghost_stop", 0, 1, MovementTraits.Ghost));
            world.Engine.PlayCard(stopOnEnemy.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { world.CellId(1, 0) }
            });
            Assert.Equal(world.CellId(0, 0), world.Player.CellId);

            var wallWorld = new TestWorld();
            TestMaps.MakeImpassable(wallWorld.Map, 1, 0);
            wallWorld.AddEnemy(3, 0, hp: 20);
            wallWorld.Engine.StartBattle();
            ActionInstance throughWall = wallWorld.GiveCard(TestCards.MoveCard("ghost_wall", 0, 2, MovementTraits.Ghost));
            wallWorld.Engine.PlayCard(throughWall.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { wallWorld.CellId(1, 0), wallWorld.CellId(2, 0) }
            });
            Assert.Equal(wallWorld.CellId(0, 0), wallWorld.Player.CellId);
        }

        [Test]
        public static void MoveUsesAtMostMaxSteps()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            ActionInstance move = world.GiveCard(TestCards.MoveCard("move2", 0, 2));

            world.Engine.PlayCard(move.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int>
                {
                    world.CellId(0, 1),
                    world.CellId(0, 2),
                    world.CellId(0, 3)
                }
            });

            Assert.Equal(world.CellId(0, 2), world.Player.CellId);
            Assert.Equal(2, world.EventsOfType(BattleEventType.UnitMoved)[0].Amount);
        }

        [Test]
        public static void SequentialMoveEffectsConsumePathInOrder()
        {
            var world = new TestWorld();
            world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();
            var positions = new List<int>();
            ActionDefinition definition = TestCards.Noop("step_attack_step", 0);
            definition.AddEffect(BasicEffects.MovePath, new MovePathParameters(1));
            definition.AddEffect(new DelegateInstruction(delegate(EffectContext context)
            {
                positions.Add(context.Actor.CellId);
            }));
            definition.AddEffect(BasicEffects.MovePath, new MovePathParameters(1));
            ActionInstance card = world.GiveCard(definition);

            world.Engine.PlayCard(card.InstanceId, new ActionPlayRequest
            {
                MovePath = new List<int> { world.CellId(0, 1), world.CellId(0, 2) }
            });

            Assert.SequenceEqual(new[] { world.CellId(0, 1) }, positions);
            Assert.Equal(world.CellId(0, 2), world.Player.CellId);
        }

        [Test]
        public static void TeleportValidatesLandingAndIgnoresPathObstacles()
        {
            var world = new TestWorld();
            TestMaps.MakeImpassable(world.Map, 1, 0);
            world.AddEnemy(3, 0, hp: 20);
            world.Engine.StartBattle();

            string error;
            Assert.False(world.Engine.TryTeleportUnit(world.Player, world.CellId(1, 0), out error));
            Assert.NotNull(error);
            Assert.True(world.Engine.TryTeleportUnit(world.Player, world.CellId(2, 0), out error));
            Assert.Equal(world.CellId(2, 0), world.Player.CellId);
            Assert.False(world.Engine.TryTeleportUnit(world.Player, 999999, out error));
            BattleUnit blocker = world.AddEnemy(-2, 0, hp: 10);
            Assert.False(world.Engine.TryTeleportUnit(world.Player, blocker.CellId, out error));
        }

        [Test]
        public static void StairsLinkCountsAsOneMovementStep()
        {
            var map = new HexMap("stairs_test", "Stairs Test", 1);
            HexCell lower = map.AddCell(new HexCoord(0, 0), 0);
            HexCell upper = map.AddCell(new HexCoord(0, 0), 1);
            HexCell enemyCell = map.AddCell(new HexCoord(2, 0), 0);
            map.AddLink(lower.Id, upper.Id, MapLinkKinds.Stairs, bidirectional: true, cost: 1);
            var engine = new BattleEngine(map, new BattleRules(), new SeededRandom(5));
            BattleUnit player = engine.AddPlayer("Hero", 40, 0, lower.Id);
            engine.AddEnemy("Enemy", 20, 0, 1, enemyCell.Id);
            engine.StartBattle();
            ActionInstance move = engine.Cards.CreateCardInDrawPile(TestCards.MoveCard("stairs_move", 0, 1));
            engine.Cards.AddToHand(move);

            engine.PlayCard(move.InstanceId, new ActionPlayRequest { MovePath = new List<int> { upper.Id } });

            Assert.Equal(upper.Id, player.CellId);
        }
    }
}
