using UnityEngine;
using Unfreeze.Eternity.Battle.Unity;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Prototype entry point: when a scene containing a BattleHost loads, build the battle-only UI
    /// around it. Formal integration can add BattleUiController directly and disable this hook.
    /// </summary>
    public static class BattleUiBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            BattleHost host = UnityEngine.Object.FindObjectOfType<BattleHost>();
            if (host == null)
            {
                return;
            }
            // Scope note: battle activation and the debug host's scripted demo are owned by the
            // scene/flow layer. The UI layer only attaches its HUD to the existing BattleHost.
            if (UnityEngine.Object.FindObjectOfType<BattleUiController>() != null)
            {
                return;
            }
            var go = new GameObject("Battle UI Controller");
            go.AddComponent<BattleUiController>();
        }

    }
}
