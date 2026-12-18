using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Regions;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.Battle.Unity
{
    /// <summary>
    /// Thin Unity host. One instance on one GameObject is enough: it builds the pure C# battle
    /// engine from a <see cref="MapAsset"/>, places the debug player/enemies from map slots,
    /// registers the counter character module, and optionally runs a scripted debug turn.
    /// Presentation/UI and the real content pipeline should drive <see cref="Engine"/> through
    /// the public methods instead of adding more gameplay logic here.
    /// </summary>
    public sealed class BattleHost : MonoBehaviour
    {
        [Header("Asset references")]
        [SerializeField] private MapAsset mapAsset = null;
        [SerializeField] private BattleConfigAsset config = null;
        [SerializeField] private RegionAsset debugEnemyAttackRegion = null;

        [Header("Debug scenario")]
        [SerializeField] private string playerSpawnSlot = "player_start";
        [SerializeField] private string[] enemySpawnSlots = new string[] { "enemy_1", "enemy_2" };
        [SerializeField] private int playerMaxHp = 40;
        [SerializeField] private int enemyMaxHp = 20;
        [SerializeField] private int enemyShield = 0;
        [SerializeField] private int enemySpeed = 5;
        [SerializeField] private int enemyMoveBudget = 2;
        [SerializeField] private int randomSeed = 12345;

        [Header("Flow")]
        [SerializeField] private bool startOnStart = true;
        [SerializeField] private bool logEvents = true;
        [SerializeField] private bool runScriptedDemo = false;

        [Header("External construction (scene / flow layer)")]
        [SerializeField] private bool useExternalEngine = false;

        private Action<BattleEvent> _eventLogger;
        private BattleEngine _loggedEngine;

        public BattleEngine Engine { get; private set; }

        public CounterModule Counter { get; private set; }

        /// <summary>
        /// When true, Awake does not build the debug battle and Start does not auto-start it.
        /// A scene/flow layer is expected to call <see cref="InstallExternalEngine"/>.
        /// </summary>
        public bool UsesExternalEngine
        {
            get { return useExternalEngine; }
        }

        /// <summary>
        /// Opts this host into external construction. Call before Awake (usually via another
        /// component with an earlier execution order) when a scene/flow layer owns the engine.
        /// </summary>
        public void SetExternalEngineMode(bool enabled)
        {
            useExternalEngine = enabled;
        }

        /// <summary>
        /// Installs a battle engine built by a scene/flow layer. The host keeps its public
        /// Engine/Counter facade and event logging, but does not create any cards or units itself.
        /// </summary>
        public void InstallExternalEngine(BattleEngine engine, CounterModule counter = null)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }
            DetachEventLogger();
            useExternalEngine = true;
            Engine = engine;
            Counter = counter != null ? counter : engine.GetModule<CounterModule>();
            AttachEventLogger();
        }

        private void Awake()
        {
            if (useExternalEngine)
            {
                return;
            }
            if (mapAsset == null)
            {
                Debug.LogError("[BattleHost] MapAsset is not assigned.", this);
                return;
            }
            BuildEngine();
        }

        private void Start()
        {
            if (useExternalEngine || Engine == null)
            {
                return;
            }
            if (startOnStart)
            {
                StartBattle();
            }
            if (runScriptedDemo)
            {
                StartCoroutine(RunScriptedDemoCoroutine());
            }
        }

        private void OnDestroy()
        {
            DetachEventLogger();
        }

        /// <summary>Builds a fresh engine. Called automatically from Awake when a MapAsset is assigned.</summary>
        public void BuildEngine()
        {
            if (mapAsset == null)
            {
                return;
            }
            HexMap map = mapAsset.ToHexMap();
            BattleRules rules = config != null ? config.ToRules() : new BattleRules();
            Engine = new BattleEngine(map, rules, new SeededRandom(randomSeed));
            Counter = new CounterModule(Engine, 1);
            AttachEventLogger();

            int playerCell;
            if (TryGetSlotCell(map, playerSpawnSlot, out playerCell))
            {
                try
                {
                    Engine.AddPlayer("英雄（调试）", playerMaxHp, 0, playerCell);
                }
                catch (Exception exception)
                {
                    Debug.LogError("[BattleHost] Cannot place player at slot '" + playerSpawnSlot + "': " + exception.Message, this);
                }
            }
            else
            {
                Debug.LogError("[BattleHost] Player spawn slot '" + playerSpawnSlot + "' is missing or empty.", this);
            }

            if (enemySpawnSlots != null)
            {
                for (int i = 0; i < enemySpawnSlots.Length; i++)
                {
                    int enemyCell;
                    if (!TryGetSlotCell(map, enemySpawnSlots[i], out enemyCell))
                    {
                        Debug.LogWarning("[BattleHost] Enemy spawn slot '" + enemySpawnSlots[i] + "' is missing or empty.", this);
                        continue;
                    }
                    try
                    {
                        Engine.AddEnemy("敌人" + (i + 1) + "（调试）", enemyMaxHp, enemyShield, enemySpeed, enemyCell);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogError("[BattleHost] Cannot place enemy at slot '" + enemySpawnSlots[i] + "': " + exception.Message, this);
                    }
                }
            }

            List<ActionDefinition> deck = DebugBattleContent.BuildDebugDeck();
            for (int i = 0; i < deck.Count; i++)
            {
                Engine.Cards.CreateCardInDrawPile(deck[i]);
            }

            RegionDefinition attackRegion = debugEnemyAttackRegion != null
                ? debugEnemyAttackRegion.ToRegion()
                : DebugBattleContent.BuildDebugAttackRegion();
            Engine.SetIntentPlanner(new DebugEnemyIntentPlanner(attackRegion, enemyMoveBudget));
            Debug.Log("[BattleHost] Engine built: " + Engine.Units.Count + " units, " + deck.Count + " debug cards.", this);
        }

        private void AttachEventLogger()
        {
            if (!logEvents || Engine == null || _eventLogger != null)
            {
                return;
            }
            _loggedEngine = Engine;
            _eventLogger = delegate(BattleEvent battleEvent)
            {
                Debug.Log("[Battle] " + battleEvent, this);
            };
            _loggedEngine.Events.Published += _eventLogger;
        }

        private void DetachEventLogger()
        {
            if (_loggedEngine != null && _eventLogger != null)
            {
                _loggedEngine.Events.Published -= _eventLogger;
            }
            _eventLogger = null;
            _loggedEngine = null;
        }

        public void StartBattle()
        {
            if (Engine == null)
            {
                return;
            }
            if (Engine.Phase == BattlePhase.NotStarted)
            {
                Engine.StartBattle();
            }
        }

        public void PlayCard(int cardInstanceId, ActionPlayRequest request = null)
        {
            if (Engine == null)
            {
                return;
            }
            Engine.PlayCard(cardInstanceId, request);
        }

        public void EndTurn()
        {
            if (Engine == null || Engine.IsBattleEnded)
            {
                return;
            }
            Engine.EndPlayerTurn();
        }

        private static bool TryGetSlotCell(HexMap map, string slotName, out int cellId)
        {
            cellId = 0;
            if (string.IsNullOrEmpty(slotName))
            {
                return false;
            }
            MapSlot slot;
            if (!map.TryGetSlot(slotName, out slot) || slot.CellIds.Count == 0)
            {
                return false;
            }
            cellId = slot.CellIds[0];
            return true;
        }

        private IEnumerator RunScriptedDemoCoroutine()
        {
            yield return null;
            if (Engine == null || Engine.IsBattleEnded)
            {
                yield break;
            }
            try
            {
                RunScriptedDemoActions();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void RunScriptedDemoActions()
        {
            ActionInstance mark = FindInHand(DebugBattleContent.MarkId);
            if (mark != null)
            {
                Engine.PlayCard(mark.InstanceId);
                Debug.Log("[BattleHost] Scripted demo played the debug mark card.", this);
            }

            if (!Engine.IsBattleEnded)
            {
                ActionInstance attack = FindInHandByCategory(ActionCategory.Attack);
                if (attack != null)
                {
                    List<BattleUnit> enemies = Engine.GetAliveEnemies();
                    if (attack.HasTag(CounterModule.CounterTag) || enemies.Count == 0)
                    {
                        Engine.PlayCard(attack.InstanceId);
                    }
                    else
                    {
                        Engine.PlayCard(attack.InstanceId, new ActionPlayRequest { TargetUnitId = enemies[0].Id });
                    }
                    Debug.Log("[BattleHost] Scripted demo played " + attack.Definition.Name + ".", this);
                }
            }

            if (!Engine.IsBattleEnded)
            {
                Engine.EndPlayerTurn();
                Debug.Log("[BattleHost] Scripted demo ended the turn.", this);
            }
        }

        private ActionInstance FindInHand(string definitionId)
        {
            IReadOnlyList<ActionInstance> hand = Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Id == definitionId)
                {
                    return hand[i];
                }
            }
            return null;
        }

        private ActionInstance FindInHandByCategory(ActionCategory category)
        {
            IReadOnlyList<ActionInstance> hand = Engine.Cards.Hand;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Definition.Category == category)
                {
                    return hand[i];
                }
            }
            return null;
        }
    }
}
