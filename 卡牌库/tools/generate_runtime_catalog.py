#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 卡牌库/test.db 生成 com.unfreeze.eternity.cards 包的运行时元数据。

用法：
    python 卡牌库/tools/generate_runtime_catalog.py
    python 卡牌库/tools/generate_runtime_catalog.py --check

说明：
  * 输出文件：Unfreeze the Eternity/Packages/com.unfreeze.eternity.cards/
    Runtime/Content/GeneratedCardMetadata.g.cs，不要手工修改。
  * 本脚本生成展示/目录元数据（全部行动）以及 action_effects 的调度声明
    （timing/trigger_event/condition/duration/repeat）。战斗用 ActionDefinition 的
    29 个效果参数组合（以及当前 3 个范围模板几何）仍在 ActionCatalog.cs 中手写。
  * 数据库新增行动或修改名称/费用/稀有度/描述/关键词，或修改 action_effects 的
    timing/trigger_event/condition/duration/repeat 后重新运行即可；若添加了新的
    枚举取值、移动词条、触发事件或条件类型，请同步更新本脚本的映射。
"""

from __future__ import annotations

import argparse
import json
import pathlib
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DB_DIR = HERE.parent
WORKSPACE = DB_DIR.parent
DEFAULT_DB = DB_DIR / "test.db"
DEFAULT_OUTPUT = (
    WORKSPACE
    / "Unfreeze the Eternity"
    / "Packages"
    / "com.unfreeze.eternity.cards"
    / "Runtime"
    / "Content"
    / "GeneratedCardMetadata.g.cs"
)

CATEGORY = {
    "attack": "ActionCategory.Attack",
    "insight": "ActionCategory.Insight",
    "equipment": "ActionCategory.Equipment",
    "status": "ActionCategory.Status",
    "quest": "ActionCategory.Quest",
    "story": "ActionCategory.Story",
    "special": "ActionCategory.Special",
    "assist": "ActionCategory.Assist",
}

COST_KIND = {
    "fixed": "CardCostKind.Fixed",
    "x": "CardCostKind.X",
}

TARGET_MODE = {
    "self": "TargetMode.Self",
    "single_enemy": "TargetMode.SingleEnemy",
    "cell": "TargetMode.Cell",
}

MOVEMENT_TRAIT = {
    "": "MovementTraits.None",
    "ghost": "MovementTraits.Ghost",
}


def cs(value):
    if value is None:
        return "null"
    text = str(value)
    text = text.replace("\\", "\\\\").replace('"', '\\"')
    text = text.replace("\r", "\\r").replace("\n", "\\n").replace("\t", "\\t")
    return '"' + text + '"'


def cs_bool(value):
    return "true" if bool(value) else "false"


def movement_traits(value):
    text = (value or "").strip().lower()
    if text in MOVEMENT_TRAIT:
        return MOVEMENT_TRAIT[text]
    parts = [part.strip() for part in text.split(",") if part.strip()]
    if not parts:
        return MOVEMENT_TRAIT[""]
    resolved = []
    for part in parts:
        if part not in MOVEMENT_TRAIT or part == "":
            raise SystemExit(f"未知的 movement_traits 取值: {part!r}")
        resolved.append(MOVEMENT_TRAIT[part])
    return " | ".join(resolved)


def build_csharp(db_path: pathlib.Path):
    conn = sqlite3.connect(str(db_path))
    conn.row_factory = sqlite3.Row

    schema = conn.execute(
        "SELECT value FROM schema_meta WHERE key = 'schema_version'"
    ).fetchone()
    if schema is None:
        raise SystemExit("test.db 缺少 schema_meta.schema_version")
    schema_version = str(schema[0])

    actions = conn.execute(
        """
        SELECT action_id, name_zh, name_en, rarity, rarity_zh, category,
               cost_kind, base_cost, cost_display, target_mode, range,
               range_formula, area_template_id, exhaust, movement_traits,
               play_restriction, description, library_scope, owner_hero
        FROM v_actions_overview
        ORDER BY action_id
        """
    ).fetchall()
    if not actions:
        raise SystemExit("test.db 中没有 actions 数据")

    keywords = {}
    for row in conn.execute(
        """
        SELECT action_id, keyword_name_zh
        FROM v_action_keywords
        ORDER BY action_id, keyword_id
        """
    ):
        keywords.setdefault(row["action_id"], []).append(row["keyword_name_zh"])

    effect_schedules = []
    for row in conn.execute(
        """
        SELECT action_id, seq, effect_type, timing, trigger_event, condition,
               duration_kind, duration_rounds, params_json
        FROM action_effects
        ORDER BY action_id, seq
        """
    ):
        params = {}
        if row["params_json"]:
            try:
                params = json.loads(row["params_json"])
            except json.JSONDecodeError as error:
                raise SystemExit(
                    f"{row['action_id']}#{row['seq']}: params_json 无法解析: {error}"
                )
            if not isinstance(params, dict):
                raise SystemExit(
                    f"{row['action_id']}#{row['seq']}: params_json 必须是对象"
                )
        effect_schedules.append(
            {
                "action_id": row["action_id"],
                "seq": int(row["seq"]),
                "effect_type": row["effect_type"],
                "timing": row["timing"],
                "trigger_event": row["trigger_event"],
                "condition": row["condition"],
                "duration_kind": row["duration_kind"],
                "duration_rounds": row["duration_rounds"],
                "repeat": bool(params.get("repeat", False)),
                "repeat_count_formula": params.get("repeat_count_formula"),
                "each_repeat_is_segment": bool(
                    params.get("each_repeat_is_segment", False)
                ),
            }
        )

    seen_ids = set()
    for row in actions:
        action_id = row["action_id"]
        if action_id in seen_ids:
            raise SystemExit(f"重复的 action_id: {action_id}")
        seen_ids.add(action_id)
        if row["category"] not in CATEGORY:
            raise SystemExit(f"{action_id}: 未知 category={row['category']!r}")
        if row["cost_kind"] not in COST_KIND:
            raise SystemExit(f"{action_id}: 未知 cost_kind={row['cost_kind']!r}")
        if row["target_mode"] not in TARGET_MODE:
            raise SystemExit(f"{action_id}: 未知 target_mode={row['target_mode']!r}")
        if row["name_zh"] is None or row["name_en"] is None:
            raise SystemExit(f"{action_id}: 缺少中英文名")
        if row["rarity"] is None or row["rarity_zh"] is None:
            raise SystemExit(f"{action_id}: 缺少稀有度")

    conn.close()

    lines = []
    lines.append("// <auto-generated>")
    lines.append("// 由 卡牌库/tools/generate_runtime_catalog.py 从 卡牌库/test.db 生成。")
    lines.append("// 请勿手工编辑；修改数据库后重新运行生成脚本。")
    lines.append("// </auto-generated>")
    lines.append("using Unfreeze.Eternity.Battle;")
    lines.append("")
    lines.append("namespace Unfreeze.Eternity.Cards")
    lines.append("{")
    lines.append("    internal static class GeneratedCardMetadata")
    lines.append("    {")
    lines.append(f"        public const string SchemaVersion = {cs(schema_version)};")
    lines.append("")
    lines.append("        public static readonly RuntimeActionInfo[] Actions =")
    lines.append("        {")

    for row in actions:
        action_id = row["action_id"]
        base_cost = 0
        if row["base_cost"] is not None:
            base_cost = int(row["base_cost"])
        range_value = "null" if row["range"] is None else str(int(row["range"]))
        keyword_values = keywords.get(action_id, [])

        lines.append("            new RuntimeActionInfo")
        lines.append("            {")
        lines.append(f"                Id = {cs(action_id)},")
        lines.append(f"                NameZh = {cs(row['name_zh'])},")
        lines.append(f"                NameEn = {cs(row['name_en'])},")
        lines.append(f"                Rarity = {cs(row['rarity'])},")
        lines.append(f"                RarityZh = {cs(row['rarity_zh'])},")
        lines.append(f"                Category = {CATEGORY[row['category']]},")
        lines.append(f"                CostKind = {COST_KIND[row['cost_kind']]},")
        lines.append(f"                BaseCost = {base_cost},")
        lines.append(f"                CostDisplay = {cs(row['cost_display'])},")
        lines.append(f"                TargetMode = {TARGET_MODE[row['target_mode']]},")
        lines.append(f"                Range = {range_value},")
        lines.append(f"                RangeFormula = {cs(row['range_formula'])},")
        lines.append(f"                AreaTemplateId = {cs(row['area_template_id'])},")
        lines.append(f"                Exhaust = {cs_bool(row['exhaust'])},")
        lines.append(
            f"                MovementTraits = {movement_traits(row['movement_traits'])},",
        )
        lines.append(f"                Description = {cs(row['description'])},")
        lines.append(f"                PlayRestriction = {cs(row['play_restriction'])},")
        if keyword_values:
            lines.append("                Keywords = new string[]")
            lines.append("                {")
            for keyword in keyword_values:
                lines.append(f"                    {cs(keyword)},")
            lines.append("                },")
        else:
            lines.append("                Keywords = new string[] { },")
        lines.append(f"                LibraryScope = {cs(row['library_scope'])},")
        lines.append(f"                OwnerHero = {cs(row['owner_hero'])},")
        lines.append("            },")
        lines.append("")

    lines.append("        };")
    lines.append("")
    lines.append("        public static readonly RuntimeActionEffectSchedule[] EffectSchedules =")
    lines.append("        {")

    for schedule in effect_schedules:
        duration_rounds = schedule["duration_rounds"]
        duration_rounds_text = "null" if duration_rounds is None else str(int(duration_rounds))
        lines.append("            new RuntimeActionEffectSchedule")
        lines.append("            {")
        lines.append(f"                ActionId = {cs(schedule['action_id'])},")
        lines.append(f"                Sequence = {schedule['seq']},")
        lines.append(f"                EffectType = {cs(schedule['effect_type'])},")
        lines.append(f"                Timing = {cs(schedule['timing'])},")
        lines.append(f"                TriggerEvent = {cs(schedule['trigger_event'])},")
        lines.append(f"                Condition = {cs(schedule['condition'])},")
        lines.append(f"                DurationKind = {cs(schedule['duration_kind'])},")
        lines.append(f"                DurationRounds = {duration_rounds_text},")
        lines.append(f"                Repeat = {cs_bool(schedule['repeat'])},")
        lines.append(
            f"                RepeatCountFormula = {cs(schedule['repeat_count_formula'])},",
        )
        lines.append(
            f"                EachRepeatIsSegment = {cs_bool(schedule['each_repeat_is_segment'])},",
        )
        lines.append("            },")
        lines.append("")

    lines.append("        };")
    lines.append("    }")
    lines.append("}")
    lines.append("")
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description="从卡牌库 test.db 生成运行时行动目录元数据")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--output", default=str(DEFAULT_OUTPUT))
    parser.add_argument("--check", action="store_true", help="只检查生成文件是否最新")
    args = parser.parse_args()

    text = build_csharp(pathlib.Path(args.db))
    output = pathlib.Path(args.output)
    if args.check:
        if not output.exists():
            print(f"缺少生成文件：{output}")
            raise SystemExit(1)
        current = output.read_text(encoding="utf-8")
        if current != text:
            print(f"生成文件已过期：{output}")
            raise SystemExit(1)
        print(f"生成文件为最新：{output}")
        return

    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(text, encoding="utf-8")
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(f"已生成：{output}")


if __name__ == "__main__":
    main()
