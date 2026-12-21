using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.EnemyDatabase
{
    /// <summary>Reference target for a foreign-key-like text field.</summary>
    public sealed class ForeignKeyReference
    {
        public ForeignKeyReference(string tableName, string valueColumn, string labelColumn)
        {
            TableName = tableName;
            ValueColumn = valueColumn;
            LabelColumn = labelColumn;
        }

        public string TableName { get; private set; }

        public string ValueColumn { get; private set; }

        public string LabelColumn { get; private set; }
    }

    /// <summary>
    /// Editor-side metadata: which fields are backed by lookup_values domains and which fields
    /// point at rows in another table. These mappings are presentation/editing aids only; the
    /// database column names and values remain unchanged.
    /// </summary>
    public static class SchemaFieldChoices
    {
        private static readonly Dictionary<string, string> LookupDomainsByField =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "source", "source" },
                { "review_status", "review_status" },
                { "tier", "tier" },
                { "ai_mode", "ai_mode" },
                { "targeting_rule", "targeting_rule" },
                { "condition", "ai_condition" },
                { "step_type", "step_type" },
                { "damage_type", "damage_type" },
                { "move_rule", "move_rule" },
                { "duration_kind", "duration_kind" },
                { "buff_type", "buff_type" },
                { "shape", "area_shape" },
                { "anchor", "region_anchor" },
                { "obstacle_filter", "obstacle_filter" },
            };

        /// <summary>Table-specific lookup mappings, used where field-name-only mapping would mislead.</summary>
        private static readonly Dictionary<string, string> LookupDomainsByTableField =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "open_items.target_type", "open_item_target_type" },
                { "open_items.priority", "open_item_priority" },
                { "open_items.status", "open_item_status" },
            };

        private static readonly Dictionary<string, ForeignKeyReference> ForeignKeys =
            new Dictionary<string, ForeignKeyReference>(StringComparer.OrdinalIgnoreCase)
            {
                { "enemy_ai_rules.enemy_id", new ForeignKeyReference("enemies", "enemy_id", "name") },
                { "enemy_ai_rules.intent_id", new ForeignKeyReference("enemy_intents", "intent_id", "name") },
                { "enemy_intent_steps.intent_id", new ForeignKeyReference("enemy_intents", "intent_id", "name") },
                { "enemy_intent_steps.area_template_id", new ForeignKeyReference("enemy_attack_templates", "template_id", "name") },
            };

        public static bool TryGetLookupDomain(string tableName, string fieldName, out string domain)
        {
            domain = null;
            if (string.IsNullOrEmpty(fieldName))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(tableName) &&
                LookupDomainsByTableField.TryGetValue(tableName + "." + fieldName, out domain))
            {
                return true;
            }
            return LookupDomainsByField.TryGetValue(fieldName, out domain);
        }

        public static bool TryGetForeignKey(string tableName, string fieldName, out ForeignKeyReference reference)
        {
            reference = null;
            if (string.IsNullOrEmpty(tableName) || string.IsNullOrEmpty(fieldName))
            {
                return false;
            }
            return ForeignKeys.TryGetValue(tableName + "." + fieldName, out reference);
        }
    }
}
