using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.EnemyAI;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Keeps unit prefab instances in sync with the BattleEngine: creates one wrapper per living
    /// unit, moves it on cell changes, hides it on death, and optionally adds a billboard label
    /// with name/HP. It owns only the 3D unit presentation; UI owns HUD/tooltips/popups.
    /// </summary>
    public sealed class BattleUnitPresenter : MonoBehaviour
    {
        private sealed class UnitView
        {
            public BattleUnit Unit;
            public GameObject Root;
            public GameObject Visual;
            public TextMesh Label;
            public string LabelText;
            public int CellId;
            public bool Alive;
        }

        private BattleEngine _engine;
        private TestBattleConfigAsset _config;
        private Transform _unitsRoot;
        private Camera _camera;
        private EnemyAiCatalog _enemyCatalog;
        private Dictionary<int, string> _enemyIdByUnitId;
        private readonly Dictionary<int, UnitView> _views = new Dictionary<int, UnitView>();
        private Font _font;
        private bool _labelsEnabled;
        private float _unitScale = BattlefieldGeometry.DefaultUnitScale;
        private Transform _playerAnchor;

        /// <summary>Runtime wrapper of the player unit, used as the camera's orbit/follow target.</summary>
        public Transform PlayerAnchor
        {
            get { return _playerAnchor; }
        }

        public void Initialize(
            BattleEngine engine,
            TestBattleConfigAsset config,
            Transform unitsRoot,
            Camera camera,
            Dictionary<int, string> enemyIdByUnitId,
            EnemyAiCatalog enemyCatalog,
            bool labelsEnabled,
            float unitScale)
        {
            _engine = engine;
            _config = config;
            _unitsRoot = unitsRoot;
            _camera = camera;
            _enemyIdByUnitId = enemyIdByUnitId ?? new Dictionary<int, string>();
            _enemyCatalog = enemyCatalog;
            _labelsEnabled = labelsEnabled;
            _unitScale = unitScale;
            if (_labelsEnabled)
            {
                _font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" },
                    32);
                if (_font == null)
                {
                    _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
            }
            Sync();
        }

        private void LateUpdate()
        {
            Sync();
        }

        private void Sync()
        {
            if (_engine == null || _config == null || _unitsRoot == null)
            {
                return;
            }
            IReadOnlyList<BattleUnit> units = _engine.Units;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                UnitView view;
                if (!_views.TryGetValue(unit.Id, out view))
                {
                    if (!unit.IsAlive)
                    {
                        continue;
                    }
                    view = CreateView(unit);
                    if (view == null)
                    {
                        continue;
                    }
                    _views.Add(unit.Id, view);
                }

                if (unit.IsAlive != view.Alive)
                {
                    view.Alive = unit.IsAlive;
                    if (view.Root != null)
                    {
                        view.Root.SetActive(unit.IsAlive);
                    }
                }
                if (!unit.IsAlive)
                {
                    continue;
                }

                if (view.CellId != unit.CellId)
                {
                    HexCell cell;
                    if (_engine.Map.TryGetCell(unit.CellId, out cell))
                    {
                        view.CellId = unit.CellId;
                        view.Root.transform.position =
                            BattlefieldGeometry.CellToWorld(cell) +
                            Vector3.up * BattlefieldGeometry.CellTopOffset;
                    }
                }

                if (_labelsEnabled && view.Label != null)
                {
                    string text = BuildLabel(unit);
                    if (text != view.LabelText)
                    {
                        view.LabelText = text;
                        view.Label.text = text;
                    }
                    if (_camera != null)
                    {
                        view.Label.transform.rotation = _camera.transform.rotation;
                    }
                }
            }
        }

        private UnitView CreateView(BattleUnit unit)
        {
            GameObject prefab = ResolvePrefab(unit);
            if (prefab == null)
            {
                Debug.LogWarning(
                    "[TestBattle] No unit prefab is configured for unit #" + unit.Id + " '" + unit.Name + "'.",
                    this);
                return null;
            }
            HexCell cell;
            if (!_engine.Map.TryGetCell(unit.CellId, out cell))
            {
                return null;
            }

            GameObject wrapper = BattlefieldFactory.CreateUnitWrapper(
                _unitsRoot,
                "Unit_" + unit.Id + "_" + unit.Name,
                BattlefieldGeometry.CellToWorld(cell));
            GameObject visual = Object.Instantiate(prefab, wrapper.transform);
            visual.name = prefab.name;
            BattlefieldFactory.AlignUnitInstance(visual, wrapper.transform, _unitScale);

            var view = new UnitView
            {
                Unit = unit,
                Root = wrapper,
                Visual = visual,
                CellId = unit.CellId,
                Alive = true
            };
            if (unit.Kind == UnitKind.Player)
            {
                _playerAnchor = wrapper.transform;
            }
            if (_labelsEnabled)
            {
                view.Label = CreateLabel(wrapper.transform, unit);
                if (view.Label != null)
                {
                    view.LabelText = BuildLabel(unit);
                    view.Label.text = view.LabelText;
                }
            }
            return view;
        }

        private GameObject ResolvePrefab(BattleUnit unit)
        {
            if (unit.Kind == UnitKind.Player)
            {
                return _config.heroPrefab;
            }
            string enemyId;
            if (_enemyIdByUnitId.TryGetValue(unit.Id, out enemyId))
            {
                return _config.GetEnemyPrefab(enemyId);
            }
            if (_enemyCatalog != null)
            {
                EnemyDefinition definition;
                if (_enemyCatalog.TryGetEnemyByName(unit.Name, out definition))
                {
                    return _config.GetEnemyPrefab(definition.Id);
                }
            }
            return null;
        }

        private TextMesh CreateLabel(Transform parent, BattleUnit unit)
        {
            if (_font == null)
            {
                return null;
            }
            var labelGo = new GameObject("Label");
            labelGo.layer = 0;
            labelGo.transform.SetParent(parent, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.86f, 0f);
            TextMesh text = labelGo.AddComponent<TextMesh>();
            text.font = _font;
            text.fontSize = 64;
            text.characterSize = 0.035f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = unit.Team == Team.Player
                ? new Color(0.93f, 0.86f, 0.58f, 1f)
                : new Color(1f, 0.70f, 0.68f, 1f);
            MeshRenderer renderer = labelGo.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = _font.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            if (_camera != null)
            {
                labelGo.transform.rotation = _camera.transform.rotation;
            }
            return text;
        }

        private static string BuildLabel(BattleUnit unit)
        {
            return unit.Name + " " + unit.Hp + "/" + unit.MaxHp +
                   (unit.Shield > 0 ? " 盾" + unit.Shield : string.Empty);
        }
    }
}
