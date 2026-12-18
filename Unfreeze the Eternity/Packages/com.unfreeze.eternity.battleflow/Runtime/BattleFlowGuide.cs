using System.Collections;
using System.Text;
using UnityEngine;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Optional runtime teaching assistant for one battle. It observes the existing
    /// <see cref="BattleHost"/> instance and never builds content on its own. Hotkeys:
    /// F6 starts the battle, F7 ends the player turn, F8 collapses/expands the overlay.
    /// This is a tutorial aid, not the production battle HUD.
    /// </summary>
    public sealed class BattleFlowGuide : MonoBehaviour
    {
        [Header("Overlay")]
        [SerializeField] private bool showOverlay = true;
        [SerializeField] private bool autoStartBattle = false;
        [SerializeField] private KeyCode startBattleKey = KeyCode.F6;
        [SerializeField] private KeyCode endTurnKey = KeyCode.F7;
        [SerializeField] private KeyCode toggleOverlayKey = KeyCode.F8;
        [SerializeField] private int visibleEventCount = 7;

        private BattleHost _host;
        private BattleEngine _engine;
        private bool _overlayVisible;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _eventStyle;
        private BattleEvent _latestEvent;

        private void Awake()
        {
            _overlayVisible = showOverlay;
        }

        private IEnumerator Start()
        {
            _host = FindObjectOfType<BattleHost>();
            if (_host == null)
            {
                Debug.LogWarning("[BattleFlowGuide] No BattleHost in the scene; guide disabled.", this);
                enabled = false;
                yield break;
            }

            float waited = 0f;
            while (_host.Engine == null && waited < 5f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            _engine = _host.Engine;
            if (_engine == null)
            {
                Debug.LogError("[BattleFlowGuide] BattleHost.Engine is null; guide disabled.", this);
                enabled = false;
                yield break;
            }

            _engine.Events.Published += OnBattleEvent;
            Debug.Log("[BattleFlowGuide] Ready. F6 start battle, F7 end turn, F8 toggle overlay.", this);
            if (autoStartBattle)
            {
                StartBattle();
            }
        }

        private void OnDestroy()
        {
            if (_engine != null)
            {
                _engine.Events.Published -= OnBattleEvent;
            }
        }

        private void OnBattleEvent(BattleEvent battleEvent)
        {
            _latestEvent = battleEvent;
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleOverlayKey))
            {
                _overlayVisible = !_overlayVisible;
            }
            if (Input.GetKeyDown(startBattleKey))
            {
                StartBattle();
            }
            if (Input.GetKeyDown(endTurnKey))
            {
                EndTurn();
            }
        }

        public void StartBattle()
        {
            if (_host == null || _engine == null || _engine.Phase != BattlePhase.NotStarted)
            {
                return;
            }
            _host.StartBattle();
        }

        public void EndTurn()
        {
            if (_host == null || _engine == null || _engine.Phase != BattlePhase.PlayerTurn || _engine.IsBattleEnded)
            {
                return;
            }
            _host.EndTurn();
        }

        private void OnGUI()
        {
            if (!_overlayVisible || _engine == null)
            {
                return;
            }
            EnsureStyles();

            // Designed for the UI prototype's 1920x1080 reference resolution: sit below the
            // top-left hero panel and above the bottom hand strip, so the tutorial overlay
            // does not cover the HUD.
            var area = new Rect(16f, 384f, 468f, 352f);
            GUI.Box(area, string.Empty);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, area.width - 20f, area.height - 16f));

            GUILayout.Label("战斗生命周期引导（F8 收起）", _titleStyle);
            GUILayout.Label(
                "阶段 " + PhaseLabel(_engine.Phase) +
                "　回合 " + _engine.TurnNumber +
                "　时尺 " + _engine.TimeRuler.Current +
                "　手牌 " + _engine.Cards.Hand.Count,
                _bodyStyle);
            GUILayout.Label(
                "牌堆：抽 " + _engine.Cards.DrawPile.Count +
                "　弃 " + _engine.Cards.DiscardPile.Count +
                "　消耗 " + _engine.Cards.ExhaustPile.Count,
                _bodyStyle);

            GUILayout.Space(2f);
            GUILayout.Label(NextStepText(), _bodyStyle);
            GUILayout.Space(2f);

            GUILayout.BeginHorizontal();
            if (_engine.Phase == BattlePhase.NotStarted)
            {
                if (GUILayout.Button("开始战斗 [F6]"))
                {
                    StartBattle();
                }
            }
            if (_engine.Phase == BattlePhase.PlayerTurn && !_engine.IsBattleEnded)
            {
                if (GUILayout.Button("结束玩家回合 [F7]"))
                {
                    EndTurn();
                }
            }
            GUILayout.EndHorizontal();

            if (_engine.Phase == BattlePhase.Ended)
            {
                GUILayout.Label("战斗结束：" + OutcomeLabel(_engine.Outcome), _bodyStyle);
            }

            GUILayout.Space(4f);
            GUILayout.Label("最近事件", _bodyStyle);
            StringBuilder builder = new StringBuilder();
            int count = _engine.Events.Events.Count;
            int first = Mathf.Max(0, count - Mathf.Max(1, visibleEventCount));
            for (int i = first; i < count; i++)
            {
                builder.AppendLine(ShortEvent(_engine.Events.Events[i]));
            }
            if (count == 0)
            {
                builder.AppendLine("（还没有事件；按 F6 让引擎开始第 1 回合）");
            }
            GUILayout.Label(builder.ToString().TrimEnd(), _eventStyle);

            GUILayout.EndArea();
        }

        private string NextStepText()
        {
            switch (_engine.Phase)
            {
                case BattlePhase.NotStarted:
                    return "下一步：开始战斗。引擎会进入第 1 回合：重置时尺 → 回合开始触发 → 抽 5 → 锁定敌方意图。";
                case BattlePhase.PlayerTurn:
                    return "下一步：在 UI 中拖拽手牌，或结束回合。结束回合 = 弃手牌 → 敌方阶段 → 整轮结束清理 → 下一回合。";
                case BattlePhase.EnemyPhase:
                    return "敌方阶段：按速度从高到低执行锁定意图；每个意图按声明顺序运行。";
                case BattlePhase.Ended:
                    return "战斗已结束" +
                           (_latestEvent != null ? "（最近事件：" + _latestEvent.Message + "）" : string.Empty) +
                           "。战斗结束判定由 BattleEngine.EvaluateBattleEnd 处理；UI 会显示结果遮罩。";
                default:
                    return string.Empty;
            }
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            _bodyStyle = new GUIStyle(GUI.skin.label)
            {
                wordWrap = true,
                richText = true
            };
            _eventStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = false,
                clipping = TextClipping.Clip,
                richText = false
            };
        }

        private static string ShortEvent(BattleEvent battleEvent)
        {
            return "#" + battleEvent.Sequence + " T" + battleEvent.Turn + " [" + battleEvent.Phase + "] " +
                   battleEvent.Type + " — " + battleEvent.Message;
        }

        private static string PhaseLabel(BattlePhase phase)
        {
            switch (phase)
            {
                case BattlePhase.NotStarted:
                    return "未开始";
                case BattlePhase.PlayerTurn:
                    return "玩家回合";
                case BattlePhase.EnemyPhase:
                    return "敌方阶段";
                case BattlePhase.Ended:
                    return "已结束";
                default:
                    return phase.ToString();
            }
        }

        private static string OutcomeLabel(BattleOutcome outcome)
        {
            switch (outcome)
            {
                case BattleOutcome.PlayerVictory:
                    return "胜利";
                case BattleOutcome.PlayerDefeat:
                    return "失败";
                case BattleOutcome.EndedExternally:
                    return "由外部结束";
                default:
                    return "未决";
            }
        }
    }
}
