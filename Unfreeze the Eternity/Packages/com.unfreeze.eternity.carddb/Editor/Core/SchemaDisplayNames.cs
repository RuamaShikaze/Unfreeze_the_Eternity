using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.CardDatabase
{
    /// <summary>
    /// Chinese display labels for the card database's columns. These labels are presentation-only:
    /// queries, inserts and updates always use the original column names.
    /// </summary>
    public static class SchemaDisplayNames
    {
        private static readonly Dictionary<string, string> FieldNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "effect_id", "效果 ID" },
                { "action_id", "行动 ID" },
                { "seq", "顺序" },
                { "timing", "结算时机" },
                { "trigger_event", "触发事件" },
                { "effect_type", "效果类型" },
                { "target", "目标" },
                { "damage_type", "伤害类型" },
                { "amount_formula", "数值公式" },
                { "duration_kind", "持续类型" },
                { "duration_rounds", "持续回合" },
                { "status_id", "状态 ID" },
                { "generated_action_id", "生成行动 ID" },
                { "condition", "条件" },
                { "params_json", "扩展参数 JSON" },
                { "source", "来源" },
                { "notes", "备注" },
                { "keyword_id", "关键词 ID" },
                { "variant_id", "变体 ID" },
                { "base_action_id", "基础行动 ID" },
                { "name", "名称" },
                { "suffix_tag", "后缀标签" },
                { "cost_kind", "费用类型" },
                { "base_cost", "基础费用" },
                { "target_mode", "目标模式" },
                { "range_formula", "公式射程" },
                { "area_template_id", "范围模板 ID" },
                { "area_center", "范围中心" },
                { "effect_summary", "效果摘要" },
                { "source_text", "原文" },
                { "source_line", "原文行号" },
                { "name_zh", "中文名" },
                { "name_en", "英文名" },
                { "rarity", "稀有度代码" },
                { "category", "分类" },
                { "category_source", "分类来源" },
                { "target_mode_source", "目标模式来源" },
                { "range", "射程" },
                { "range_source", "射程来源" },
                { "area_source", "范围来源" },
                { "exhaust", "消耗" },
                { "movement_traits", "移动词条" },
                { "play_restriction", "打出限制" },
                { "play_restriction_source", "打出限制来源" },
                { "description", "描述" },
                { "review_status", "校核状态" },
                { "review_note", "校核备注" },
                { "library_scope", "牌库归属" },
                { "owner_hero", "所属主角" },
                { "template_id", "模板 ID" },
                { "shape", "形状" },
                { "radius", "半径" },
                { "obstacle_filter", "遮挡过滤" },
                { "constant_id", "常量 ID" },
                { "value", "值" },
                { "unit", "单位" },
                { "keyword_type", "关键词类型" },
                { "domain", "枚举域" },
                { "code", "枚举代码" },
                { "label_zh", "中文标签" },
                { "mechanic_id", "机制 ID" },
                { "summary", "摘要" },
                { "details", "详情" },
                { "item_id", "待补事项 ID" },
                { "target_type", "目标类型" },
                { "target_id", "目标 ID" },
                { "field_name", "字段名" },
                { "issue", "问题" },
                { "current_value", "当前值" },
                { "how_to_fill", "补齐方法" },
                { "priority", "优先级" },
                { "status", "状态" },
                { "key", "键" },
                { "kind", "类别" },
                { "default_duration_rounds", "默认持续回合" },
                { "stackable", "可叠加" },
                { "rules_json", "规则 JSON" },
                { "source_action_id", "来源行动 ID" },
                { "action_name_zh", "行动中文名" },
                { "action_name_en", "行动英文名" },
                { "status_name", "状态名" },
                { "generated_action_name_zh", "生成行动中文名" },
                { "generated_action_name_en", "生成行动英文名" },
                { "keyword_name_zh", "关键词中文名" },
                { "rarity_zh", "稀有度中文" },
                { "category_zh", "分类中文" },
                { "cost_display", "费用显示" },
                { "target_mode_zh", "目标模式中文" },
                { "area_template_name", "范围模板名" },
                { "area_radius", "范围半径" },
            };

        /// <summary>
        /// Returns "中文名（原始字段名）" for known columns, or the raw name for unknown columns.
        /// </summary>
        public static string FieldLabel(string fieldName)
        {
            if (string.IsNullOrEmpty(fieldName))
            {
                return string.Empty;
            }

            string chineseName;
            if (!FieldNames.TryGetValue(fieldName, out chineseName))
            {
                return fieldName;
            }
            return chineseName + "（" + fieldName + "）";
        }

        /// <summary>Chinese-only label, used by tests/diagnostics; returns null for unknown fields.</summary>
        public static string FieldNameZh(string fieldName)
        {
            if (string.IsNullOrEmpty(fieldName))
            {
                return null;
            }

            string chineseName;
            return FieldNames.TryGetValue(fieldName, out chineseName) ? chineseName : null;
        }
    }
}
