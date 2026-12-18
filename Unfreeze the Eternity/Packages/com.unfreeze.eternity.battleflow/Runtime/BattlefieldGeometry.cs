using UnityEngine;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Shared 3D layout for the prefab battlefield. The projection matches the map package's
    /// axial coordinates and the UI overlay's hexagonal hint mesh.
    /// </summary>
    public static class BattlefieldGeometry
    {
        public const float HexRadius = 0.55f;
        public const float PlaneHeight = 0.85f;
        public const float TileScale = 1.1f;
        public const float TileYaw = 30f;
        public const float CellTopOffset = 0.06f;
        public const float DefaultUnitScale = 0.55f;

        public const string KindMoveable = "Moveable";
        public const string KindInmoveable = "Inmoveable";
        public const string KindPrevent = "Prevent";
        public const string KindShow = "Show";

        public static Vector3 CellToWorld(HexCell cell)
        {
            float x = Mathf.Sqrt(3f) * HexRadius * (cell.Coord.Q + cell.Coord.R * 0.5f);
            float z = 1.5f * HexRadius * cell.Coord.R;
            float y = cell.Plane * PlaneHeight;
            return new Vector3(x, y, z);
        }

        public static string GetCellKind(HexCell cell)
        {
            if (!cell.IsPlayable)
            {
                return KindShow;
            }
            if (!cell.IsPassable)
            {
                return KindInmoveable;
            }
            if (cell.BlocksLineOfSight || cell.BlocksAttackRange)
            {
                return KindPrevent;
            }
            return KindMoveable;
        }
    }
}
