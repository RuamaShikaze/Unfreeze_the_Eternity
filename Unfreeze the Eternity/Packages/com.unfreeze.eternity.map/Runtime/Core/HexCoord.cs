using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Axial hex coordinate. The cube coordinate is derived as S = -Q - R.
    /// All coordinates are integers; rendering and projection own any fractional placement.
    /// </summary>
    [Serializable]
    public readonly struct HexCoord : IEquatable<HexCoord>, IComparable<HexCoord>
    {
        public int Q { get; }
        public int R { get; }
        public int S => -Q - R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public static HexCoord Origin
        {
            get { return new HexCoord(0, 0); }
        }

        public int DistanceTo(HexCoord other)
        {
            return Distance(this, other);
        }

        public static int Distance(HexCoord a, HexCoord b)
        {
            int dq = a.Q - b.Q;
            int dr = a.R - b.R;
            int ds = a.S - b.S;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(ds)) / 2;
        }

        public static HexCoord DirectionOffset(HexDirection direction)
        {
            switch (direction)
            {
                case HexDirection.East: return new HexCoord(1, 0);
                case HexDirection.SouthEast: return new HexCoord(0, 1);
                case HexDirection.SouthWest: return new HexCoord(-1, 1);
                case HexDirection.West: return new HexCoord(-1, 0);
                case HexDirection.NorthWest: return new HexCoord(0, -1);
                case HexDirection.NorthEast: return new HexCoord(1, -1);
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown hex direction.");
            }
        }

        public HexCoord Neighbor(HexDirection direction)
        {
            HexCoord offset = DirectionOffset(direction);
            return new HexCoord(Q + offset.Q, R + offset.R);
        }

        public IReadOnlyList<HexCoord> GetNeighbors()
        {
            var result = new HexCoord[6];
            for (int i = 0; i < 6; i++)
            {
                result[i] = Neighbor((HexDirection)i);
            }
            return result;
        }

        public HexCoord Offset(int dq, int dr)
        {
            return new HexCoord(Q + dq, R + dr);
        }

        public int CompareTo(HexCoord other)
        {
            int q = Q.CompareTo(other.Q);
            return q != 0 ? q : R.CompareTo(other.R);
        }

        public bool Equals(HexCoord other)
        {
            return Q == other.Q && R == other.R;
        }

        public override bool Equals(object obj)
        {
            return obj is HexCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Q * 397) ^ R;
            }
        }

        public override string ToString()
        {
            return "(" + Q + ", " + R + ")";
        }

        public static bool operator ==(HexCoord left, HexCoord right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(HexCoord left, HexCoord right)
        {
            return !left.Equals(right);
        }

        public static HexCoord operator +(HexCoord left, HexCoord right)
        {
            return new HexCoord(left.Q + right.Q, left.R + right.R);
        }

        public static HexCoord operator -(HexCoord left, HexCoord right)
        {
            return new HexCoord(left.Q - right.Q, left.R - right.R);
        }
    }
}
