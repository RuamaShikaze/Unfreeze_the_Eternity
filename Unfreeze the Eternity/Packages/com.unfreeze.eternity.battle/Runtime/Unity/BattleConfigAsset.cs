using UnityEngine;
using Unfreeze.Eternity.Battle;

namespace Unfreeze.Eternity.Battle.Unity
{
    /// <summary>
    /// Inspector-tunable rules. Create with Assets &gt; Create &gt; Unfreeze the Eternity &gt; Battle Config.
    /// This asset only feeds <see cref="BattleRules"/>; card content and enemy data stay in code
    /// (or future content assets) owned by their sessions.
    /// </summary>
    [CreateAssetMenu(menuName = "Unfreeze the Eternity/Battle Config", fileName = "BattleConfig")]
    public sealed class BattleConfigAsset : ScriptableObject
    {
        [Header("Time ruler")]
        [SerializeField] private int baseTimeRuler = 50;
        [SerializeField] private int timeRulerCap = 999;

        [Header("Cards")]
        [SerializeField] private int handLimit = 10;
        [SerializeField] private int openingDraw = 5;

        [Header("Damage coefficients")]
        [SerializeField] private float normalVsBody = 1f;
        [SerializeField] private float normalVsShield = 0.5f;
        [SerializeField] private float empVsBody = 0.5f;
        [SerializeField] private float empVsShield = 1f;

        public BattleRules ToRules()
        {
            return new BattleRules
            {
                BaseTimeRuler = baseTimeRuler,
                TimeRulerCap = timeRulerCap,
                HandLimit = handLimit,
                OpeningDraw = openingDraw,
                NormalVsBody = normalVsBody,
                NormalVsShield = normalVsShield,
                EmpVsBody = empVsBody,
                EmpVsShield = empVsShield
            };
        }
    }
}
