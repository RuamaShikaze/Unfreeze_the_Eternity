using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Run;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Click-Play entry point for BattleTest1. On Awake it builds the whole test battle from a
    /// TestBattleConfigAsset: engine (TestMap1 + EnemyAI test enemies + configured or run deck),
    /// active 3D prefab cells, unit prefab views, and the camera rig. The public BuildBattle
    /// method is the reusable interface for the same auto-build path.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class TestBattleRuntime : MonoBehaviour
    {
        [Header("Scene wiring")]
        [SerializeField] private BattleHost host;
        [SerializeField] private TestBattleConfigAsset config;
        [SerializeField] private BattleCameraRig cameraRig;

        [Header("Flow")]
        [SerializeField] private bool buildOnPlay = true;
        [SerializeField] private bool autoStartBattle = true;

        [Header("Deck source")]
        [SerializeField] private bool useRunDeckWhenAvailable = true;

        [Header("Presentation")]
        [SerializeField] private bool showUnitLabels = true;
        [SerializeField] private float unitScale = BattlefieldGeometry.DefaultUnitScale;

        private GameObject _runtimeRoot;
        private BattleEngine _engine;
        private EnemyAiPlanner _planner;
        private CounterModule _counter;
        private Dictionary<int, string> _enemyIdByUnitId;
        private BattleCameraRig _activeCameraRig;

        public BattleEngine Engine
        {
            get { return _engine; }
        }

        public TestBattleConfigAsset Config
        {
            get { return config; }
        }

        public BattleHost Host
        {
            get { return host; }
        }

        /// <summary>True when the last build used the active run deck instead of config.deck.</summary>
        public bool UsedRunDeck { get; private set; }

        private void Awake()
        {
            if (!buildOnPlay)
            {
                return;
            }
            BuildBattle();
        }

        private IEnumerator Start()
        {
            if (!autoStartBattle)
            {
                yield break;
            }
            // Wait one frame so the UI package has finished its Start and subscribed to events.
            yield return null;
            StartBattle();
        }

        /// <summary>
        /// Builds and installs the test battle engine, prefab cells, unit prefab views and camera.
        /// Safe to call from a flow/scene layer; returns null and logs an error when the scene or
        /// config is incomplete.
        /// </summary>
        public BattleEngine BuildBattle()
        {
            if (_engine != null)
            {
                return _engine;
            }
            if (config == null)
            {
                Debug.LogError("[TestBattle] No TestBattleConfigAsset assigned.", this);
                return null;
            }
            if (host == null)
            {
                host = FindObjectOfType<BattleHost>();
            }
            if (host == null)
            {
                Debug.LogError("[TestBattle] No BattleHost in the scene.", this);
                return null;
            }

            host.SetExternalEngineMode(true);
            IReadOnlyList<string> runDeckActionIds = null;
            if (useRunDeckWhenAvailable && RunSession.Current != null)
            {
                runDeckActionIds = RunSession.Current.Deck.ActionIds;
                if (runDeckActionIds.Count == 0)
                {
                    Debug.LogWarning(
                        "[TestBattle] The active run deck is empty; the battle will start with no cards.",
                        this);
                }
            }
            BattleEngine engine;
            EnemyAiPlanner planner;
            CounterModule counter;
            Dictionary<int, string> enemyIds;
            try
            {
                engine = TestBattleEngineFactory.Create(
                    config,
                    out planner,
                    out counter,
                    out enemyIds,
                    runDeckActionIds);
            }
            catch (System.Exception exception)
            {
                Debug.LogError("[TestBattle] Cannot build engine: " + exception.Message, this);
                return null;
            }

            _engine = engine;
            UsedRunDeck = runDeckActionIds != null;
            _planner = planner;
            _counter = counter;
            _enemyIdByUnitId = enemyIds;

            _runtimeRoot = new GameObject("Runtime Battle");
            _runtimeRoot.transform.SetParent(transform, false);

            HexMap map = engine.Map;
            BattlefieldFactory.BuildCells(map, _runtimeRoot.transform, config, true);

            _activeCameraRig = EnsureCameraRig();
            _activeCameraRig.FrameMap(map);

            host.InstallExternalEngine(engine, counter);

            var unitsRoot = new GameObject("Units");
            unitsRoot.transform.SetParent(_runtimeRoot.transform, false);
            BattleUnitPresenter presenter = unitsRoot.AddComponent<BattleUnitPresenter>();
            presenter.Initialize(
                engine,
                config,
                unitsRoot.transform,
                _activeCameraRig.ViewCamera,
                enemyIds,
                planner.Catalog,
                showUnitLabels,
                unitScale);
            if (_activeCameraRig != null && presenter.PlayerAnchor != null)
            {
                _activeCameraRig.SetFollowTarget(presenter.PlayerAnchor);
            }

            Debug.Log(
                "[TestBattle] Auto-build complete: " + engine.Units.Count + " units, " +
                engine.Cards.DrawPile.Count + " cards (" +
                (UsedRunDeck ? "run deck" : "config deck") + "), map " + map.Id + ".",
                this);
            return engine;
        }

        public void StartBattle()
        {
            if (_engine == null || host == null || _engine.Phase != BattlePhase.NotStarted)
            {
                return;
            }
            host.StartBattle();
            Debug.Log("[TestBattle] Battle started.", this);
        }

        private BattleCameraRig EnsureCameraRig()
        {
            if (cameraRig != null && cameraRig.gameObject.activeInHierarchy)
            {
                return cameraRig;
            }
            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                camera = cameraGo.AddComponent<Camera>();
                if (FindObjectOfType<AudioListener>() == null)
                {
                    cameraGo.AddComponent<AudioListener>();
                }
            }
            BattleCameraRig rig = camera.GetComponent<BattleCameraRig>();
            if (rig == null)
            {
                rig = camera.gameObject.AddComponent<BattleCameraRig>();
            }
            cameraRig = rig;
            return rig;
        }
    }
}
