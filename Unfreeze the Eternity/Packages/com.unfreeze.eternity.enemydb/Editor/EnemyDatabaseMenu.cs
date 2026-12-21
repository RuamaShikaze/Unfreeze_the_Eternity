using UnityEditor;

namespace Unfreeze.Eternity.EnemyDatabase.Editor
{
    internal static class EnemyDatabaseMenu
    {
        [MenuItem("Tools/Unfreeze the Eternity/Enemy Database")]
        private static void OpenEnemyDatabase()
        {
            EnemyDatabaseWindow.OpenWindow();
        }
    }
}
