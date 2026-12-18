using UnityEngine;

namespace Unfreeze.Eternity.BattleUI
{
    public sealed class BillboardView : MonoBehaviour
    {
        public Camera ViewCamera;

        private void LateUpdate()
        {
            if (ViewCamera != null)
            {
                transform.rotation = ViewCamera.transform.rotation;
            }
        }
    }
}
