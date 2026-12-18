using UnityEditor;
using UnityEditor.Callbacks;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.Map.Editor
{
    internal static class MapEditorMenu
    {
        [MenuItem("Tools/Unfreeze the Eternity/Hex Map Editor")]
        private static void OpenEditorWindow()
        {
            MapEditorWindow.OpenWindow();
        }

        [MenuItem("Tools/Unfreeze the Eternity/Region Editor")]
        private static void OpenRegionEditorWindow()
        {
            RegionEditorWindow.OpenWindow();
        }

        [OnOpenAsset]
        private static bool OpenMapOrRegionAsset(int instanceId, int line)
        {
            UnityEngine.Object opened = EditorUtility.InstanceIDToObject(instanceId);
            MapAsset mapAsset = opened as MapAsset;
            if (mapAsset != null)
            {
                MapEditorWindow.OpenAsset(mapAsset);
                return true;
            }
            RegionAsset regionAsset = opened as RegionAsset;
            if (regionAsset != null)
            {
                RegionEditorWindow.OpenAsset(regionAsset);
                return true;
            }
            return false;
        }
    }
}
