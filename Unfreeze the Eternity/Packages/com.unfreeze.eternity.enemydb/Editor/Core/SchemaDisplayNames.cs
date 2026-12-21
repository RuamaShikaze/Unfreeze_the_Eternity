using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.EnemyDatabase
{
    /// <summary>
    /// Chinese display labels for the enemy database's columns. These labels are presentation-only:
    /// queries, inserts and updates always use the original column names.
    /// </summary>
    public static class SchemaDisplayNames
    {
        private static readonly Dictionary<string, string> FieldNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // enemies
                { "enemy_id", "敌人 ID" },
                { "name", "名称" },
                { "tier", "分档" },
                { "max_hp", "最大生命" },
                { "speed", "速度" },
                { "aggro_distance", "仇恨距离" },
                { "move_budget", "移动预算" },
                { "movement_traits", "移动词条" },
                { "ai_mode", "AI 模式" },
                { "ai_avoid_immediate_repeat", "避免连续重复" },
                { "targeting_rule", "目标规则" },
                { "description", "描述" },
                { "source", "来源" },
                { "review_status", "校核状态" },
                { "review_note", "校核备注" },
                { "notes", "备注" },

                // enemy_ai_rules
                { "rule_id", "规则 ID" },
                { "intent_id", "意图 ID" },
                { "priority", "优先级" },
                { "weight", "权重" },
                { "condition", "条件" },
                { "condition_params_json", "条件参数 JSON" },
                { "min_hp_pct", "生命下限 %" },
                { "max_hp_pct", "生命上限 %" },
                { "cooldown_rounds", "冷却轮数" },
                { "max_uses_per_battle", "每场最多次数" },
                { "enabled", "启用" },

                // enemy_attack_templates
                { "template_id", "模板 ID" },
                { "shape", "形状" },
                { "radius", "半径" },
                { "range", "射程" },
                { "attack_center", "攻击中心 JSON" },
                { "cells_json", "逐格数据 JSON" },
                { "anchor", "锚点" },
                { "obstacle_filter", "遮挡过滤" },
                { "content_version", "内容版本" },

                // enemy_intent_steps
                { "step_id", "步骤 ID" },
                { "seq", "顺序" },
                { "step_type", "步骤类型" },
                { "area_template_id", "攻击模板 ID" },
                { "damage_type", "伤害类型" },
                { "move_rule", "旧移动规则" },
                { "amount_formula", "数值公式" },
                { "duration_kind", "持续类型" },
                { "duration_rounds", "持续回合" },
                { "buff_type", "增益类型" },
                { "params_json", "扩展参数 JSON" },

                // enemy_intents
                { "icon", "图标键" },

                // lookup_values / schema_meta / mechanics / open_items
                { "domain", "枚举域" },
                { "code", "枚举代码" },
                { "label_zh", "中文标签" },
                { "mechanic_id", "机制 ID" },
                { "summary", "摘要" },
                { "details", "详情" },
                { "item_id", "待办 ID" },
                { "target_type", "目标类型" },
                { "target_id", "目标 ID" },
                { "field_name", "字段名" },
                { "issue", "问题" },
                { "current_value", "当前值" },
                { "how_to_fill", "补齐方法" },
                { "status", "状态" },
                { "key", "键" },
                { "value", "值" },

                // views
                { "tier_zh", "分档（中文）" },
                { "ai_mode_zh", "AI 模式（中文）" },
                { "targeting_rule_zh", "目标规则（中文）" },
                { "enabled_rule_count", "启用规则数" },
                { "intent_count", "意图数" },
                { "enemy_name", "敌人名" },
                { "intent_name", "意图名" },
                { "condition_zh", "条件（中文）" },
                { "step_count", "步骤数" },
                { "attack_step_count", "攻击步骤数" },
                { "step_type_zh", "步骤类型（中文）" },
                { "step_summary", "步骤摘要" },
                { "attack_template_name", "攻击模板名" },
                { "shape_zh", "形状（中文）" },
                { "cell_count", "格数" },
                { "anchor_zh", "锚点（中文）" },
                { "obstacle_filter_zh", "遮挡过滤（中文）" },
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
