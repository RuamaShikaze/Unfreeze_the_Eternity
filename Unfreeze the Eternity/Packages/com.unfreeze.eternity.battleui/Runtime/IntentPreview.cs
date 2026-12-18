using System;
using System.Collections.Generic;
using System.Reflection;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.BattleUI
{
    internal sealed class IntentThreatHit
    {
        public int CellId;
        public int SourceUnitId;
        public string SourceName;
        public DamageType DamageType;
        public double TotalValue;
        public int Segments;
        public int SourceCellId;
    }

    internal sealed class IntentMoveSegment
    {
        public int FromCellId;
        public int ToCellId;
    }

    internal sealed class EnemyIntentPreview
    {
        public BattleUnit Enemy;
        public EnemyIntent Intent;
        public string IntentName = "待机";
        public string IconText = "待";
        public bool HasAttack;
        public bool HasShield;
        public bool HasBuff;
        public int FinalCellId;
        public readonly List<IntentMoveSegment> MoveSegments = new List<IntentMoveSegment>();
        public readonly List<IntentThreatHit> Hits = new List<IntentThreatHit>();
    }

    /// <summary>
    /// Read-only intent preview used by the UI. It walks the locked enemy intent in execution
    /// order, resolves each attack region at the position where the attack will happen, and keeps
    /// source/step information for hover breakdowns. It intentionally does not predict player
    /// damage coefficients or trigger interactions.
    /// </summary>
    internal static class IntentPreviewBuilder
    {
        public static List<EnemyIntentPreview> Build(BattleEngine engine)
        {
            var previews = new List<EnemyIntentPreview>();
            IReadOnlyList<BattleUnit> units = engine.Units;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit enemy = units[i];
                if (!enemy.IsAlive || enemy.Team != Team.Enemy)
                {
                    continue;
                }
                previews.Add(BuildOne(engine, enemy));
            }
            return previews;
        }

        private static EnemyIntentPreview BuildOne(BattleEngine engine, BattleUnit enemy)
        {
            var preview = new EnemyIntentPreview
            {
                Enemy = enemy,
                Intent = enemy.CurrentIntent,
                IntentName = enemy.CurrentIntent == null ? "待机" : LocalizeIntentName(enemy.CurrentIntent.Name),
                FinalCellId = enemy.CellId
            };

            if (enemy.CurrentIntent == null || enemy.CurrentIntent.IsEmpty)
            {
                preview.IconText = "待";
                return preview;
            }

            int previewCellId = enemy.CellId;
            IReadOnlyList<IEnemyIntentStep> steps = enemy.CurrentIntent.Steps;
            for (int stepIndex = 0; stepIndex < steps.Count; stepIndex++)
            {
                IEnemyIntentStep step = steps[stepIndex];
                if (step == null)
                {
                    continue;
                }

                int moveDestination;
                if (TryGetMoveDestination(step, out moveDestination))
                {
                    preview.MoveSegments.Add(new IntentMoveSegment
                    {
                        FromCellId = previewCellId,
                        ToCellId = moveDestination
                    });
                    previewCellId = moveDestination;
                    preview.FinalCellId = previewCellId;
                    continue;
                }

                string typeName = step.GetType().Name;
                if (typeName.IndexOf("Move", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // A move-like custom step without a readable destination still counts for the
                    // icon, but the UI cannot draw a destination.
                    continue;
                }

                RegionDefinition region;
                int anchorCellId;
                DamageType damageType;
                if (TryGetAttack(step, previewCellId, out region, out anchorCellId, out damageType))
                {
                    preview.HasAttack = true;
                    AddAttackHits(engine, preview, region, anchorCellId, previewCellId, damageType);
                    continue;
                }

                if (typeName.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preview.HasShield = true;
                }
                else if (typeName.IndexOf("Buff", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preview.HasBuff = true;
                }
            }

            preview.IconText = preview.HasAttack
                ? "攻"
                : preview.HasShield
                    ? "盾"
                    : preview.HasBuff
                        ? "强"
                        : preview.MoveSegments.Count > 0
                            ? "移"
                            : "?";
            return preview;
        }

        private static bool TryGetMoveDestination(IEnemyIntentStep step, out int destinationCellId)
        {
            destinationCellId = 0;
            EnemyMoveStep moveStep = step as EnemyMoveStep;
            if (moveStep != null)
            {
                destinationCellId = moveStep.DestinationCellId;
                return destinationCellId > 0;
            }

            string typeName = step.GetType().Name;
            if (typeName.IndexOf("Move", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return false;
            }
            PropertyInfo property = GetPublicProperty(step.GetType(), "DestinationCellId");
            if (property == null || property.PropertyType != typeof(int))
            {
                return false;
            }
            object value = property.GetValue(step, null);
            if (!(value is int))
            {
                return false;
            }
            destinationCellId = (int)value;
            return destinationCellId > 0;
        }

        private static bool TryGetAttack(
            IEnemyIntentStep step,
            int previewCellId,
            out RegionDefinition region,
            out int anchorCellId,
            out DamageType damageType)
        {
            region = null;
            anchorCellId = previewCellId;
            damageType = DamageType.Normal;

            EnemyAttackStep coreAttack = step as EnemyAttackStep;
            if (coreAttack != null)
            {
                region = coreAttack.Region;
                damageType = coreAttack.DamageType;
                return region != null;
            }

            PropertyInfo regionProperty = GetPublicProperty(step.GetType(), "Region");
            if (regionProperty != null)
            {
                region = regionProperty.GetValue(step, null) as RegionDefinition;
            }
            if (region == null)
            {
                return false;
            }

            PropertyInfo centerProperty = GetPublicProperty(step.GetType(), "CenterCellId");
            if (centerProperty != null && centerProperty.PropertyType == typeof(int))
            {
                object centerValue = centerProperty.GetValue(step, null);
                if (centerValue is int && (int)centerValue > 0)
                {
                    anchorCellId = (int)centerValue;
                }
            }

            PropertyInfo damageProperty = GetPublicProperty(step.GetType(), "DamageType");
            if (damageProperty != null && damageProperty.PropertyType == typeof(DamageType))
            {
                object damageValue = damageProperty.GetValue(step, null);
                if (damageValue is DamageType)
                {
                    damageType = (DamageType)damageValue;
                }
            }
            return true;
        }

        private static void AddAttackHits(
            BattleEngine engine,
            EnemyIntentPreview preview,
            RegionDefinition region,
            int anchorCellId,
            int sourceCellId,
            DamageType damageType)
        {
            if (region == null || anchorCellId <= 0)
            {
                return;
            }
            RegionPlacementResult placement = RegionPlacementQuery.Resolve(engine.Map, region, anchorCellId);
            IReadOnlyList<RegionPlacement> cells = placement.EffectiveCells;
            for (int i = 0; i < cells.Count; i++)
            {
                RegionPlacement cell = cells[i];
                RegionCellData data = cell.Data;
                if (data == null || data.ValueCount == 0)
                {
                    continue;
                }
                double total = 0d;
                for (int valueIndex = 0; valueIndex < data.ValueCount; valueIndex++)
                {
                    if (data.Values[valueIndex] > 0d)
                    {
                        total += data.Values[valueIndex];
                    }
                }
                if (total <= 0d)
                {
                    continue;
                }
                preview.Hits.Add(new IntentThreatHit
                {
                    CellId = cell.MapCellId,
                    SourceUnitId = preview.Enemy.Id,
                    SourceName = preview.Enemy.Name,
                    DamageType = damageType,
                    TotalValue = total,
                    Segments = data.ValueCount,
                    SourceCellId = sourceCellId
                });
            }
        }

        private static PropertyInfo GetPublicProperty(Type type, string name)
        {
            return type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        }

        private static string LocalizeIntentName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "意图";
            }
            switch (name)
            {
                case "attack":
                    return "攻击";
                case "advance":
                    return "移动";
                case "advance-attack":
                    return "移动 → 攻击";
                default:
                    return name;
            }
        }
    }
}
