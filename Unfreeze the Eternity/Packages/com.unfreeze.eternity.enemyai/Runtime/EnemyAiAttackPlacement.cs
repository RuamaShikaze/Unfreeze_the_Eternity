using System;
using System.Collections.Generic;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.EnemyAI
{
    internal sealed class PreparedAttackCell
    {
        public PreparedAttackCell(HexCoord coord, double[] values)
        {
            Coord = coord;
            Values = values ?? new double[0];
        }

        public HexCoord Coord { get; }

        public double[] Values { get; }
    }

    internal sealed class PreparedAttackRotation
    {
        public PreparedAttackRotation(int rotation, RegionDefinition region, List<PreparedAttackCell> cells)
        {
            Rotation = rotation;
            Region = region;
            Cells = cells;
            ContainsCenter = false;
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i].Coord.Q == 0 && cells[i].Coord.R == 0)
                {
                    ContainsCenter = true;
                    break;
                }
            }
        }

        public int Rotation { get; }

        public RegionDefinition Region { get; }

        public List<PreparedAttackCell> Cells { get; }

        public bool ContainsCenter { get; }
    }

    internal sealed class PreparedAttackTemplate
    {
        public PreparedAttackTemplate(EnemyAttackTemplateDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Rotations = new PreparedAttackRotation[6];
            for (int rotation = 0; rotation < 6; rotation++)
            {
                var cells = new List<PreparedAttackCell>();
                var region = new RegionDefinition(definition.Id, definition.Name);
                region.Kind = RegionKinds.EnemyAttack;
                region.Anchor = string.IsNullOrEmpty(definition.Anchor)
                    ? RegionAnchors.Target
                    : definition.Anchor;
                region.ObstacleFilter = definition.ObstacleFilter;
                for (int i = 0; i < definition.Cells.Count; i++)
                {
                    EnemyAttackCellDefinition source = definition.Cells[i];
                    if (source == null)
                    {
                        continue;
                    }
                    HexCoord normalized = source.Coord - definition.AttackCenter;
                    HexCoord rotated = EnemyHexRotation.Rotate(normalized, rotation);
                    double[] values = source.Values ?? new double[0];
                    cells.Add(new PreparedAttackCell(rotated, values));
                    RegionCellData data = region.AddCell(rotated);
                    for (int valueIndex = 0; valueIndex < values.Length; valueIndex++)
                    {
                        data.AddValue(values[valueIndex]);
                    }
                }
                Rotations[rotation] = new PreparedAttackRotation(rotation, region, cells);
            }
        }

        public EnemyAttackTemplateDefinition Definition { get; }

        public PreparedAttackRotation[] Rotations { get; }
    }

    internal sealed class EnemyAttackPlacement
    {
        public PreparedAttackRotation Rotation;
        public int CenterCellId;
        public int CenterDistanceToTarget;
        public int DamageScore;
    }

    internal static class EnemyHexRotation
    {
        /// <summary>Rotates axial coordinates one 60-degree step in the same order as HexDirection.</summary>
        public static HexCoord Rotate(HexCoord coord, int steps)
        {
            steps = ((steps % 6) + 6) % 6;
            int q = coord.Q;
            int r = coord.R;
            for (int i = 0; i < steps; i++)
            {
                int nextQ = -r;
                int nextR = q + r;
                q = nextQ;
                r = nextR;
            }
            return new HexCoord(q, r);
        }
    }

    internal static class EnemyAiAttackPlacement
    {
        public static EnemyAttackPlacement FindBest(
            BattleEngine engine,
            BattleUnit target,
            int attackerCellId,
            PreparedAttackTemplate template,
            DamageType damageType,
            int attackDamageBonus,
            bool requireCenterOnTarget)
        {
            if (engine == null || target == null || template == null || !target.IsAlive)
            {
                return null;
            }
            HexMap map = engine.Map;
            HexCell targetCell;
            if (!map.TryGetCell(target.CellId, out targetCell) || !targetCell.IsPlayable)
            {
                return null;
            }
            HexCell attackerCell;
            if (!map.TryGetCell(attackerCellId, out attackerCell))
            {
                return null;
            }

            EnemyAttackPlacement best = null;
            for (int rotationIndex = 0; rotationIndex < template.Rotations.Length; rotationIndex++)
            {
                PreparedAttackRotation rotation = template.Rotations[rotationIndex];
                if (requireCenterOnTarget)
                {
                    if (!rotation.ContainsCenter)
                    {
                        continue;
                    }
                    if (!IsCenterSelectable(map, attackerCellId, target.CellId, template.Definition.Range))
                    {
                        continue;
                    }
                    if (!IsTargetEffective(map, target.CellId, target.CellId,
                            template.Definition.ObstacleFilter))
                    {
                        continue;
                    }
                    for (int cellIndex = 0; cellIndex < rotation.Cells.Count; cellIndex++)
                    {
                        PreparedAttackCell cell = rotation.Cells[cellIndex];
                        if (cell.Coord.Q != 0 || cell.Coord.R != 0)
                        {
                            continue;
                        }
                        int score = EstimateDamage(engine, target, damageType, cell.Values, attackDamageBonus);
                        Consider(ref best, rotation, target.CellId, 0, score);
                    }
                    continue;
                }

                for (int cellIndex = 0; cellIndex < rotation.Cells.Count; cellIndex++)
                {
                    PreparedAttackCell cell = rotation.Cells[cellIndex];
                    HexCoord centerCoord = targetCell.Coord - cell.Coord;
                    HexCell centerCell;
                    if (!map.TryGetCellAt(centerCoord, targetCell.Plane, out centerCell))
                    {
                        continue;
                    }
                    if (!IsCenterSelectable(map, attackerCellId, centerCell.Id, template.Definition.Range))
                    {
                        continue;
                    }
                    if (!IsTargetEffective(map, centerCell.Id, target.CellId,
                            template.Definition.ObstacleFilter))
                    {
                        continue;
                    }
                    int score = EstimateDamage(engine, target, damageType, cell.Values, attackDamageBonus);
                    int centerDistance = centerCell.Coord.DistanceTo(targetCell.Coord);
                    Consider(ref best, rotation, centerCell.Id, centerDistance, score);
                }
            }
            return best;
        }

        private static void Consider(
            ref EnemyAttackPlacement best,
            PreparedAttackRotation rotation,
            int centerCellId,
            int centerDistance,
            int score)
        {
            if (best == null ||
                score > best.DamageScore ||
                (score == best.DamageScore && centerDistance < best.CenterDistanceToTarget) ||
                (score == best.DamageScore && centerDistance == best.CenterDistanceToTarget &&
                 rotation.Rotation < best.Rotation.Rotation) ||
                (score == best.DamageScore && centerDistance == best.CenterDistanceToTarget &&
                 rotation.Rotation == best.Rotation.Rotation && centerCellId < best.CenterCellId))
            {
                best = new EnemyAttackPlacement
                {
                    Rotation = rotation,
                    CenterCellId = centerCellId,
                    CenterDistanceToTarget = centerDistance,
                    DamageScore = score
                };
            }
        }

        /// <summary>
        /// Mirrors ActionTargeting.IsCenterSelectable but evaluates from an arbitrary hypothetical
        /// enemy cell without moving the unit.
        /// </summary>
        public static bool IsCenterSelectable(HexMap map, int attackerCellId, int centerCellId, int range)
        {
            if (map == null || range < 0)
            {
                return false;
            }
            HexCell attackerCell;
            HexCell centerCell;
            if (!map.TryGetCell(attackerCellId, out attackerCell) ||
                !map.TryGetCell(centerCellId, out centerCell))
            {
                return false;
            }
            if (!centerCell.IsPlayable || attackerCell.Plane != centerCell.Plane)
            {
                return false;
            }
            if (attackerCell.Coord.DistanceTo(centerCell.Coord) > range)
            {
                return false;
            }
            if (attackerCellId == centerCellId)
            {
                return true;
            }
            return LineOfSightQuery.HasLineOfAttack(map, attackerCellId, centerCellId);
        }

        public static bool IsTargetEffective(
            HexMap map,
            int centerCellId,
            int targetCellId,
            RegionObstacleFilter filter)
        {
            if (filter == RegionObstacleFilter.None)
            {
                return true;
            }
            HexLineQueryOptions options = filter == RegionObstacleFilter.AttackRange
                ? HexLineQueryOptions.AttackRange
                : HexLineQueryOptions.LineOfSight;
            return LineOfSightQuery.HasLine(map, centerCellId, targetCellId, options);
        }

        /// <summary>
        /// Approximates the damage the target would take from this cell's chronological values,
        /// using the current shield/HP and the battle damage coefficients. Used only to rank
        /// attack placements; it does not mutate state.
        /// </summary>
        public static int EstimateDamage(
            BattleEngine engine,
            BattleUnit target,
            DamageType damageType,
            double[] values,
            int attackDamageBonus)
        {
            if (engine == null || target == null || values == null)
            {
                return 0;
            }
            int shield = target.Shield;
            int hp = target.Hp;
            int total = 0;
            double shieldCoefficient = damageType == DamageType.Emp
                ? engine.Rules.EmpVsShield
                : engine.Rules.NormalVsShield;
            double bodyCoefficient = damageType == DamageType.Emp
                ? engine.Rules.EmpVsBody
                : engine.Rules.NormalVsBody;
            for (int i = 0; i < values.Length; i++)
            {
                int amount = values[i] <= 0 ? 0 : (int)Math.Floor(values[i]);
                if (amount <= 0)
                {
                    continue;
                }
                amount += attackDamageBonus;
                if (amount <= 0)
                {
                    continue;
                }
                if (shield > 0)
                {
                    int shieldPool = Scale(amount, shieldCoefficient);
                    int shieldDamage = Math.Min(shield, shieldPool);
                    int overflow = shieldPool - shieldDamage;
                    shield -= shieldDamage;
                    int body = overflow > 0 ? Scale(overflow, bodyCoefficient) : 0;
                    if (body > hp)
                    {
                        body = hp;
                    }
                    hp -= body;
                    total += shieldDamage + body;
                }
                else
                {
                    int body = Scale(amount, bodyCoefficient);
                    if (body > hp)
                    {
                        body = hp;
                    }
                    hp -= body;
                    total += body;
                }
            }
            return total;
        }

        private static int Scale(int amount, double coefficient)
        {
            if (amount <= 0 || coefficient <= 0)
            {
                return 0;
            }
            return (int)Math.Floor(amount * coefficient + 1e-9);
        }
    }
}
