using System;
using System.Collections.Generic;

namespace Unfreeze.Eternity.CardDatabase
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
                { "category", "action_category" },
                { "target_mode", "target_mode" },
                { "cost_kind", "cost_kind" },
                { "rarity", "rarity" },
                { "source", "source" },
                { "review_status", "review_status" },
                { "library_scope", "library_scope" },
                { "category_source", "source" },
                { "target_mode_source", "source" },
                { "range_source", "source" },
                { "area_source", "source" },
                { "play_restriction_source", "source" },
                { "timing", "timing" },
                { "trigger_event", "trigger_event" },
                { "effect_type", "effect_type" },
                { "target", "effect_target" },
                { "damage_type", "damage_type" },
                { "duration_kind", "duration_kind" },
                { "area_center", "area_center" },
                { "kind", "status_kind" },
                { "keyword_type", "keyword_type" },
                { "shape", "area_shape" },
                { "obstacle_filter", "obstacle_filter" },
                { "priority", "open_item_priority" },
                { "status", "open_item_status" },
                { "target_type", "open_item_target_type" },
            };

        private static readonly Dictionary<string, ForeignKeyReference> ForeignKeys =
            new Dictionary<string, ForeignKeyReference>(StringComparer.OrdinalIgnoreCase)
            {
                { "actions.area_template_id", new ForeignKeyReference("area_templates", "template_id", "name") },
                { "action_effects.action_id", new ForeignKeyReference("actions", "action_id", "name_zh") },
                { "action_effects.generated_action_id", new ForeignKeyReference("actions", "action_id", "name_zh") },
                { "action_effects.status_id", new ForeignKeyReference("status_definitions", "status_id", "name") },
                { "action_keywords.action_id", new ForeignKeyReference("actions", "action_id", "name_zh") },
                { "action_keywords.keyword_id", new ForeignKeyReference("keywords", "keyword_id", "name_zh") },
                { "action_variants.base_action_id", new ForeignKeyReference("actions", "action_id", "name_zh") },
                { "action_variants.area_template_id", new ForeignKeyReference("area_templates", "template_id", "name") },
                { "status_definitions.source_action_id", new ForeignKeyReference("actions", "action_id", "name_zh") },
            };

        public static bool TryGetLookupDomain(string fieldName, out string domain)
        {
            if (string.IsNullOrEmpty(fieldName))
            {
                domain = null;
                return false;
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
