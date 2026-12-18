using UnityEditor;

namespace Unfreeze.Eternity.CardDatabase.Editor
{
    internal static class CardDatabaseMenu
    {
        [MenuItem("Tools/Unfreeze the Eternity/Card Database")]
        private static void OpenCardDatabase()
        {
            CardDatabaseWindow.OpenWindow();
        }
    }
}
