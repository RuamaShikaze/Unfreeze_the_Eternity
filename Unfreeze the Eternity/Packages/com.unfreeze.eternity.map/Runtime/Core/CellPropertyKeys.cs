using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Standard cell property keys and their default values. These are conventions used by
    /// the default queries; any additional <see cref="PropertyKey"/> may be stored on a cell
    /// without changing this class.
    /// </summary>
    public static class CellPropertyKeys
    {
        /// <summary>Text. Semantic terrain identifier; empty by default.</summary>
        public static readonly PropertyKey Terrain = new PropertyKey("cell.terrain");

        /// <summary>Boolean. Whether the cell participates in combat (false for decorative cells). Default true.</summary>
        public static readonly PropertyKey Playable = new PropertyKey("cell.playable");

        /// <summary>Boolean. Whether a unit may enter the cell. Default true.</summary>
        public static readonly PropertyKey Passable = new PropertyKey("cell.passable");

        /// <summary>Integer. Cost of entering the cell. Default 1; must be non-negative.</summary>
        public static readonly PropertyKey MoveCost = new PropertyKey("cell.move_cost");

        /// <summary>Boolean. Whether the cell blocks line-of-sight queries. Default false.</summary>
        public static readonly PropertyKey BlocksLineOfSight = new PropertyKey("cell.blocks_line_of_sight");

        /// <summary>Boolean. Whether the cell blocks attack-range/line-of-effect queries. Default false.</summary>
        public static readonly PropertyKey BlocksAttackRange = new PropertyKey("cell.blocks_attack_range");

        /// <summary>Integer. Elevation label. Default 0; movement rules do not derive from it.</summary>
        public static readonly PropertyKey Elevation = new PropertyKey("cell.elevation");

        /// <summary>Integer. Optional cover value. Default 0; no query in this package interprets it.</summary>
        public static readonly PropertyKey Cover = new PropertyKey("cell.cover");

        private static readonly PropertyKey[] AllStandardKeys =
        {
            Terrain,
            Playable,
            Passable,
            MoveCost,
            BlocksLineOfSight,
            BlocksAttackRange,
            Elevation,
            Cover
        };

        public static IReadOnlyList<PropertyKey> StandardKeys
        {
            get { return AllStandardKeys; }
        }

        public static bool IsStandard(PropertyKey key)
        {
            for (int i = 0; i < AllStandardKeys.Length; i++)
            {
                if (AllStandardKeys[i] == key)
                {
                    return true;
                }
            }
            return false;
        }

        public static PropertyValue GetDefault(PropertyKey key)
        {
            if (key == Terrain) return PropertyValue.FromText(string.Empty);
            if (key == Playable) return PropertyValue.FromBoolean(true);
            if (key == Passable) return PropertyValue.FromBoolean(true);
            if (key == MoveCost) return PropertyValue.FromInteger(1);
            if (key == BlocksLineOfSight) return PropertyValue.FromBoolean(false);
            if (key == BlocksAttackRange) return PropertyValue.FromBoolean(false);
            if (key == Elevation) return PropertyValue.FromInteger(0);
            if (key == Cover) return PropertyValue.FromInteger(0);
            throw new ArgumentException("Not a standard cell property key: " + key, nameof(key));
        }

        public static bool TryGetExpectedKind(PropertyKey key, out PropertyValueKind kind)
        {
            if (key == Terrain) { kind = PropertyValueKind.Text; return true; }
            if (key == Playable || key == Passable || key == BlocksLineOfSight || key == BlocksAttackRange)
            {
                kind = PropertyValueKind.Boolean;
                return true;
            }
            if (key == MoveCost || key == Elevation || key == Cover)
            {
                kind = PropertyValueKind.Integer;
                return true;
            }
            kind = PropertyValueKind.Boolean;
            return false;
        }
    }
}
