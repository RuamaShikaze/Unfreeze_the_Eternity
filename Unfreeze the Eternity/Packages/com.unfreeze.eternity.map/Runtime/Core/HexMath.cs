using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.Map
{
    /// <summary>
    /// Pure hex geometry helpers. No map or presentation state is read here.
    /// </summary>
    public static class HexMath
    {
        private static readonly HexDirection[] AllDirections =
        {
            HexDirection.East,
            HexDirection.SouthEast,
            HexDirection.SouthWest,
            HexDirection.West,
            HexDirection.NorthWest,
            HexDirection.NorthEast
        };

        public static IReadOnlyList<HexDirection> Directions
        {
            get { return AllDirections; }
        }

        public static HexDirection Opposite(HexDirection direction)
        {
            ValidateDirection(direction);
            return (HexDirection)(((int)direction + 3) % 6);
        }

        /// <summary>
        /// Inclusive disk around center. Result order is deterministic: ascending Q, then R.
        /// </summary>
        public static IReadOnlyList<HexCoord> GetDisk(HexCoord center, int radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Radius must be non-negative.");
            }

            int capacity = 1 + 3 * radius * (radius + 1);
            var result = new List<HexCoord>(capacity);
            for (int dq = -radius; dq <= radius; dq++)
            {
                int rMin = Math.Max(-radius, -dq - radius);
                int rMax = Math.Min(radius, -dq + radius);
                for (int dr = rMin; dr <= rMax; dr++)
                {
                    result.Add(new HexCoord(center.Q + dq, center.R + dr));
                }
            }
            return result;
        }

        /// <summary>
        /// Exactly the ring at distance radius. Radius zero yields the center itself.
        /// </summary>
        public static IReadOnlyList<HexCoord> GetRing(HexCoord center, int radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Radius must be non-negative.");
            }
            if (radius == 0)
            {
                return new[] { center };
            }

            var result = new List<HexCoord>(6 * radius);
            HexCoord current = center;
            for (int i = 0; i < radius; i++)
            {
                current = current.Neighbor(HexDirection.NorthWest);
            }

            for (int side = 0; side < 6; side++)
            {
                HexDirection direction = (HexDirection)side;
                for (int step = 0; step < radius; step++)
                {
                    result.Add(current);
                    current = current.Neighbor(direction);
                }
            }
            return result;
        }

        /// <summary>
        /// Inclusive hex line from <paramref name="from"/> to <paramref name="to"/> using cube
        /// interpolation and rounding. The returned list always starts at from and ends at to.
        /// </summary>
        public static IReadOnlyList<HexCoord> GetLine(HexCoord from, HexCoord to)
        {
            int distance = HexCoord.Distance(from, to);
            var result = new List<HexCoord>(distance + 1);
            if (distance == 0)
            {
                result.Add(from);
                return result;
            }

            for (int i = 0; i <= distance; i++)
            {
                double t = (double)i / distance;
                double q = from.Q + (to.Q - from.Q) * t;
                double r = from.R + (to.R - from.R) * t;
                double s = from.S + (to.S - from.S) * t;
                HexCoord coord = RoundCube(q, r, s);
                if (result.Count == 0 || result[result.Count - 1] != coord)
                {
                    result.Add(coord);
                }
            }
            return result;
        }

        public static HexCoord RoundCube(double q, double r, double s)
        {
            int rq = (int)Math.Round(q, MidpointRounding.AwayFromZero);
            int rr = (int)Math.Round(r, MidpointRounding.AwayFromZero);
            int rs = (int)Math.Round(s, MidpointRounding.AwayFromZero);

            double qDiff = Math.Abs(rq - q);
            double rDiff = Math.Abs(rr - r);
            double sDiff = Math.Abs(rs - s);

            if (qDiff > rDiff && qDiff > sDiff)
            {
                rq = -rr - rs;
            }
            else if (rDiff > sDiff)
            {
                rr = -rq - rs;
            }
            else
            {
                rs = -rq - rr;
            }

            // rs is the discarded cube component; return the axial coordinates.
            return new HexCoord(rq, rr);
        }

        private static void ValidateDirection(HexDirection direction)
        {
            if ((int)direction < 0 || (int)direction > 5)
            {
                throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown hex direction.");
            }
        }
    }
}
