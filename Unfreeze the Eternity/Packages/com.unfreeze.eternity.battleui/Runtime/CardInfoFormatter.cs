using System;
using System.Collections.Generic;
using System.Text;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Cards;
using Unfreeze.Eternity.Map.Regions;

namespace Unfreeze.Eternity.BattleUI
{
    internal static class CardInfoFormatter
    {
        private static Dictionary<string, RuntimeActionInfo> _catalogByName;

        public static string CategoryLabel(ActionCategory category)
        {
            switch (category)
            {
                case ActionCategory.Attack:
                    return "攻击";
                case ActionCategory.Insight:
                    return "灵光";
                case ActionCategory.Equipment:
                    return "武备";
                case ActionCategory.Status:
                    return "状态";
                case ActionCategory.Quest:
                    return "任务";
                case ActionCategory.Story:
                    return "剧情";
                case ActionCategory.Special:
                    return "特殊";
                case ActionCategory.Assist:
                    return "协助者";
                default:
                    return category.ToString();
            }
        }

        public static string TargetModeLabel(ActionDefinition definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }
            switch (definition.TargetMode)
            {
                case TargetMode.Self:
                    return "自身";
                case TargetMode.SingleEnemy:
                    return "单体敌方 · 射程 " + RangeLabel(definition);
                case TargetMode.Cell:
                    return "指定格 · 射程 " + RangeLabel(definition);
                default:
                    return definition.TargetMode.ToString();
            }
        }

        private static string RangeLabel(ActionDefinition definition)
        {
            if (definition.RangeFormula == null)
            {
                return definition.Range.ToString();
            }
            ActionRangeFormula formula = definition.RangeFormula;
            string text = formula.Multiplier == 1 ? "x" : formula.Multiplier + "x";
            if (formula.Offset > 0)
            {
                text += "+" + formula.Offset;
            }
            else if (formula.Offset < 0)
            {
                text += formula.Offset;
            }
            return text;
        }

        public static string TargetModeLabel(RuntimeActionInfo info)
        {
            if (info == null)
            {
                return string.Empty;
            }
            string label;
            switch (info.TargetMode)
            {
                case TargetMode.Self:
                    label = "自身";
                    break;
                case TargetMode.SingleEnemy:
                    label = "单体敌方";
                    break;
                case TargetMode.Cell:
                    label = "指定格";
                    break;
                default:
                    label = info.TargetMode.ToString();
                    break;
            }
            if (info.Range.HasValue)
            {
                label += " · 射程 " + info.Range.Value;
            }
            else if (!string.IsNullOrEmpty(info.RangeFormula))
            {
                label += " · " + info.RangeFormula;
            }
            return label;
        }

        public static bool IsMarked(ActionInstance card, CounterModule counter)
        {
            return counter != null && card != null && counter.IsMarked(card);
        }

        public static int DisplayCost(BattleEngine engine, ActionInstance card)
        {
            if (card == null)
            {
                return 0;
            }
            if (engine == null)
            {
                return card.Definition.CostKind == CardCostKind.X ? 0 : card.Definition.BaseCost;
            }
            return engine.CalculateCost(card);
        }

        public static string CostLabel(BattleEngine engine, ActionInstance card)
        {
            if (card == null)
            {
                return "?";
            }
            if (card.Definition.CostKind == CardCostKind.X)
            {
                return "X";
            }
            return DisplayCost(engine, card).ToString();
        }

        public static bool TryGetRuntimeInfo(ActionDefinition definition, out RuntimeActionInfo info)
        {
            info = null;
            return definition != null &&
                   !string.IsNullOrEmpty(definition.Id) &&
                   ActionCatalog.TryGetInfo(definition.Id, out info);
        }

        public static string CostPreviewLabel(ActionDefinition definition)
        {
            if (definition == null)
            {
                return "?";
            }
            if (definition.CostKind == CardCostKind.X)
            {
                return "X";
            }
            RuntimeActionInfo info;
            if (TryGetRuntimeInfo(definition, out info) && !string.IsNullOrEmpty(info.CostDisplay))
            {
                return info.CostDisplay;
            }
            return definition.BaseCost.ToString();
        }

        public static string Description(ActionDefinition definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }
            RuntimeActionInfo info;
            if (TryGetRuntimeInfo(definition, out info) && !string.IsNullOrEmpty(info.Description))
            {
                return info.Description;
            }
            return EffectSummary(definition);
        }

        public static bool CanAfford(BattleEngine engine, ActionInstance card)
        {
            if (engine == null || card == null)
            {
                return false;
            }
            return engine.TimeRuler.CanAfford(DisplayCost(engine, card));
        }

        public static string TagLine(ActionInstance card, CounterModule counter)
        {
            var tags = new List<string>();
            if (card == null)
            {
                return string.Empty;
            }
            if (card.Definition.Exhaust)
            {
                tags.Add("消耗");
            }
            if (IsMarked(card, counter))
            {
                tags.Add("逆构");
            }
            if (card.Definition.Category == ActionCategory.Equipment)
            {
                tags.Add("武备");
            }
            else if (card.Definition.Category == ActionCategory.Status)
            {
                tags.Add("状态");
            }
            else if (card.Definition.Category == ActionCategory.Quest)
            {
                tags.Add("任务");
            }
            else if (card.Definition.Category == ActionCategory.Story)
            {
                tags.Add("剧情");
            }
            else if (card.Definition.Category == ActionCategory.Special)
            {
                tags.Add("特殊");
            }
            else if (card.Definition.Category == ActionCategory.Assist)
            {
                tags.Add("协助者");
            }
            if (card.Definition.Area != null)
            {
                tags.Add("范围");
            }
            if (HandSelectionSpec.Analyze(card.Definition) != null)
            {
                tags.Add("需选牌");
            }
            return string.Join(" · ", tags.ToArray());
        }

        /// <summary>
        /// Returns the battle definitions this card text names inside 「」, filtered to known
        /// runtime cards and ordered by first mention. Generated-card instructions are also
        /// included as a fallback for definitions that have no catalog metadata.
        /// </summary>
        public static IReadOnlyList<ActionDefinition> GetReferencedCards(ActionDefinition definition)
        {
            var referenced = new List<ActionDefinition>();
            if (definition == null)
            {
                return referenced;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            RuntimeActionInfo selfInfo;
            bool hasSelfInfo = TryGetRuntimeInfo(definition, out selfInfo);
            if (hasSelfInfo && !string.IsNullOrEmpty(selfInfo.Description))
            {
                string text = selfInfo.Description;
                int index = 0;
                while (index < text.Length)
                {
                    int open = text.IndexOf('「', index);
                    if (open < 0 || open + 1 >= text.Length)
                    {
                        break;
                    }
                    int close = text.IndexOf('」', open + 1);
                    if (close < 0)
                    {
                        break;
                    }
                    string name = text.Substring(open + 1, close - open - 1).Trim();
                    index = close + 1;
                    if (string.IsNullOrEmpty(name) || (hasSelfInfo && name == selfInfo.NameZh))
                    {
                        continue;
                    }

                    RuntimeActionInfo referencedInfo;
                    if (!TryGetCatalogInfoByName(name, out referencedInfo) ||
                        referencedInfo.Id == definition.Id)
                    {
                        continue;
                    }
                    ActionDefinition referencedDefinition;
                    if (ActionCatalog.TryGetDefinition(referencedInfo.Id, out referencedDefinition) &&
                        seen.Add(referencedDefinition.Id))
                    {
                        referenced.Add(referencedDefinition);
                    }
                }
            }

            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i].Kind != EffectKind.GenerateCards)
                {
                    continue;
                }
                GenerateCardsParameters generated = effects[i].Parameters as GenerateCardsParameters;
                if (generated == null || generated.GeneratedActionId == definition.Id)
                {
                    continue;
                }
                ActionDefinition generatedDefinition;
                if (ActionCatalog.TryGetDefinition(generated.GeneratedActionId, out generatedDefinition) &&
                    seen.Add(generatedDefinition.Id))
                {
                    referenced.Add(generatedDefinition);
                }
            }
            return referenced;
        }

        public static string ReferenceNames(IReadOnlyList<ActionDefinition> definitions)
        {
            if (definitions == null || definitions.Count == 0)
            {
                return string.Empty;
            }
            var names = new List<string>();
            for (int i = 0; i < definitions.Count; i++)
            {
                ActionDefinition definition = definitions[i];
                if (definition == null)
                {
                    continue;
                }
                names.Add(string.IsNullOrEmpty(definition.Name) ? definition.Id : definition.Name);
            }
            return string.Join("、", names.ToArray());
        }

        private static bool TryGetCatalogInfoByName(string name, out RuntimeActionInfo info)
        {
            if (_catalogByName == null)
            {
                _catalogByName = new Dictionary<string, RuntimeActionInfo>(StringComparer.Ordinal);
                IReadOnlyList<RuntimeActionInfo> all = ActionCatalog.All;
                for (int i = 0; i < all.Count; i++)
                {
                    RuntimeActionInfo candidate = all[i];
                    if (candidate == null || string.IsNullOrEmpty(candidate.NameZh))
                    {
                        continue;
                    }
                    string candidateName = candidate.NameZh.Trim();
                    if (!_catalogByName.ContainsKey(candidateName))
                    {
                        _catalogByName.Add(candidateName, candidate);
                    }
                }
            }
            return _catalogByName.TryGetValue(name, out info);
        }

        public static string EffectSummary(ActionDefinition definition)
        {
            if (definition == null)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            IReadOnlyList<EffectUse> effects = definition.Effects;
            for (int i = 0; i < effects.Count; i++)
            {
                EffectUse effect = effects[i];
                if (effect == null)
                {
                    continue;
                }
                if (effect.Kind == EffectKind.DamageSingle)
                {
                    DamageSingleParameters damage = (DamageSingleParameters)effect.Parameters;
                    parts.Add("伤害·" + DamageLabel(damage.Type));
                }
                else if (effect.Kind == EffectKind.DamageArea)
                {
                    DamageAreaParameters damage = (DamageAreaParameters)effect.Parameters;
                    parts.Add("范围伤害·" + DamageLabel(damage.Type));
                }
                else if (effect.Kind == EffectKind.MovePath)
                {
                    MovePathParameters move = (MovePathParameters)effect.Parameters;
                    parts.Add("移动≤" + move.MaxSteps);
                }
                else if (effect.Kind == EffectKind.MoveWithDamage)
                {
                    MoveWithDamageParameters move = (MoveWithDamageParameters)effect.Parameters;
                    parts.Add("移动≤" + move.MaxSteps + "并沿途造成" + DamageLabel(move.Type) + "伤害");
                }
                else if (effect.Kind == EffectKind.DrawCards)
                {
                    parts.Add("抽牌");
                }
                else if (effect.Kind == EffectKind.DrawToHandSize)
                {
                    DrawToHandSizeParameters draw = (DrawToHandSizeParameters)effect.Parameters;
                    parts.Add("补牌至" + draw.HandSize);
                }
                else if (effect.Kind == EffectKind.GainTimeRuler)
                {
                    parts.Add("时尺延长");
                }
                else if (effect.Kind == EffectKind.RefundTimeRuler)
                {
                    parts.Add("返还时尺");
                }
                else if (effect.Kind == EffectKind.AddCostModifier)
                {
                    parts.Add("费用修正");
                }
                else if (effect.Kind == EffectKind.SetInstanceCost)
                {
                    parts.Add("改写本牌费用");
                }
                else if (effect.Kind == EffectKind.BlockDraw)
                {
                    parts.Add("封锁抽牌");
                }
                else if (effect.Kind == EffectKind.DiscardAllHand)
                {
                    parts.Add("弃全部手牌");
                }
                else if (effect.Kind == EffectKind.ExhaustHandCardsByTag)
                {
                    ExhaustHandCardsByTagParameters exhaust = (ExhaustHandCardsByTagParameters)effect.Parameters;
                    parts.Add("消耗手牌中的「" + exhaust.CardTag + "」");
                }
                else if (effect.Kind == EffectKind.ExhaustSelectedHandCards)
                {
                    parts.Add("消耗选中的手牌");
                }
                else if (effect.Kind == EffectKind.Teleport)
                {
                    parts.Add("传送");
                }
                else if (effect.Kind == EffectKind.SummonUnit)
                {
                    SummonUnitParameters summon = (SummonUnitParameters)effect.Parameters;
                    parts.Add("召唤" + (string.IsNullOrEmpty(summon.Name) ? summon.Kind.ToString() : "「" + summon.Name + "」"));
                }
                else if (effect.Kind == EffectKind.ApplyStatus)
                {
                    ApplyStatusParameters status = (ApplyStatusParameters)effect.Parameters;
                    parts.Add("状态·" + StatusLabel(status.StatusId));
                }
                else if (effect.Kind == EffectKind.GenerateCards)
                {
                    GenerateCardsParameters generate = (GenerateCardsParameters)effect.Parameters;
                    ActionDefinition generatedDefinition;
                    string cardName = ActionCatalog.TryGetDefinition(
                        generate.GeneratedActionId,
                        out generatedDefinition) && !string.IsNullOrEmpty(generatedDefinition.Name)
                        ? generatedDefinition.Name
                        : generate.GeneratedActionId;
                    parts.Add("生成 " + generate.Count + " 张「" + cardName + "」");
                }
                else if (effect.Kind == EffectKind.SetDisposition)
                {
                    parts.Add("去向变更");
                }
                else if (effect.Kind == EffectKind.MarkCounter)
                {
                    parts.Add("逆构标记");
                }
                else if (effect.Kind == EffectKind.IncreaseCounterCapacity)
                {
                    CounterCapacityParameters capacity = (CounterCapacityParameters)effect.Parameters;
                    parts.Add("准备区容量+" + capacity.Amount);
                }
                else if (effect.Kind == EffectKind.Sequence)
                {
                    parts.Add("连续效果");
                }
                else if (effect.Kind == EffectKind.Conditional)
                {
                    ConditionalEffectParameters conditional = (ConditionalEffectParameters)effect.Parameters;
                    parts.Add("条件效果：" + conditional.Condition);
                }
                else if (effect.Kind == EffectKind.Repeat)
                {
                    RepeatEffectParameters repeat = (RepeatEffectParameters)effect.Parameters;
                    parts.Add("重复效果×" + repeat.Count);
                }
                else if (effect.Kind == EffectKind.Custom)
                {
                    parts.Add("特殊效果");
                }
                else
                {
                    parts.Add("效果");
                }
            }
            return parts.Count == 0 ? "无效果数据" : string.Join("；", parts.ToArray());
        }

        public static string DamageLabel(DamageType type)
        {
            return type == DamageType.Emp ? "EMP" : "普通";
        }

        public static string StatusLabel(string statusId)
        {
            switch (statusId)
            {
                case "dao_wen":
                    return "稻纹";
                case "taunt":
                    return "嘲讽";
                case "counter_mark":
                    return "逆构标记";
                default:
                    return string.IsNullOrEmpty(statusId) ? "状态" : statusId;
            }
        }

        public static string FullTooltip(BattleEngine engine, ActionInstance card, CounterModule counter)
        {
            if (card == null)
            {
                return string.Empty;
            }
            ActionDefinition definition = card.Definition;
            var builder = new StringBuilder();
            builder.AppendLine(CategoryLabel(definition.Category) + " · " + TargetModeLabel(definition));
            if (definition.CostKind == CardCostKind.X)
            {
                builder.AppendLine("费用：X（受费用修正影响；当前时尺 " + engine.TimeRuler.Current + "）");
            }
            else
            {
                int actual = DisplayCost(engine, card);
                builder.Append("费用：").Append(actual);
                if (actual != definition.BaseCost)
                {
                    builder.Append("（原费用 ").Append(definition.BaseCost).Append("）");
                }
                builder.AppendLine();
            }
            if (definition.PlayRestriction == PlayRestrictionKind.DrawPileEmpty)
            {
                builder.AppendLine("打出条件：抽牌堆为空");
            }
            builder.Append("效果：").Append(Description(definition)).AppendLine();
            if (definition.Area != null)
            {
                builder.Append("范围：")
                    .Append(string.IsNullOrEmpty(definition.Area.DisplayName) ? definition.Area.Id : definition.Area.DisplayName)
                    .AppendLine();
            }
            HandSelectionSpec selectionSpec = HandSelectionSpec.Analyze(definition);
            if (selectionSpec != null)
            {
                builder.Append("手牌选择：").Append(selectionSpec.Describe()).AppendLine();
            }
            string tags = TagLine(card, counter);
            if (!string.IsNullOrEmpty(tags))
            {
                builder.Append("标签：").Append(tags);
            }
            if (IsMarked(card, counter) &&
                ActionEffectQueries.HasEffect(definition, EffectKind.MovePath))
            {
                builder.AppendLine();
                builder.Append("准备说明：选定移动路径后进入准备区；逆构触发时沿该路径完成移动与结算。");
            }
            IReadOnlyList<ActionDefinition> references = GetReferencedCards(definition);
            if (references.Count > 0)
            {
                if (builder.Length > 0)
                {
                    builder.AppendLine();
                }
                builder.Append("引用：").Append(ReferenceNames(references));
            }
            return builder.ToString().TrimEnd();
        }
    }
}
