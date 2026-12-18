using UnityEngine;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// The prefab diorama in BattleTutorial.unity is an edit-time aid only. At Play, the UI
    /// package builds its own runtime world (layers 8/9), so hide this preview GameObject before
    /// it can be seen or picked by anything else. Keeping this component on the root makes the
    /// editor-time preview and the runtime presentation layer separate lifecycles.
    /// </summary>
    public sealed class BattlePreviewVisibility : MonoBehaviour
    {
        [SerializeField] private bool hideWhenPlaying = true;

        private void Awake()
        {
            if (hideWhenPlaying)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
