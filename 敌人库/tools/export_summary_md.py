#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 敌人库/test.db 生成 Markdown 总结（敌人库总结.md）。

用法：
    python 敌人库/tools/export_summary_md.py
    python 敌人库/tools/export_summary_md.py --db 敌人库/test.db --output 敌人库/敌人库总结.md
"""

from __future__ import annotations

import argparse
import datetime
import json
import pathlib
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DB_DIR = HERE.parent
DEFAULT_DB = DB_DIR / "test.db"
DEFAULT_OUTPUT = DB_DIR / "敌人库总结.md"


def cell(value):
    if value is None:
        return ""
    return str(value).replace("|", "\\|").replace("\n", "<br>")


def table(headers, rows):
    lines = ["| " + " | ".join(headers) + " |",
             "|" + "|".join("---" for _ in headers) + "|"]
    for row in rows:
        lines.append("| " + " | ".join(cell(v) for v in row) + " |")
    return "\n".join(lines)


def values_summary(cells_json):
    cells = json.loads(cells_json)
    groups: dict[tuple, int] = {}
    for c in cells:
        values = tuple(c.get("values", []))
        groups[values] = groups.get(values, 0) + 1
    parts = []
    for values, count in sorted(groups.items(), key=lambda kv: (-kv[1], kv[0])):
        value_text = "+".join(str(v) for v in values)
        parts.append(f"{count}格×[{value_text}]")
    return "；".join(parts)


def main():
    parser = argparse.ArgumentParser(description="从敌人库生成 Markdown 总结")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--output", default=str(DEFAULT_OUTPUT))
    args = parser.parse_args()

    conn = sqlite3.connect(args.db)
    conn.row_factory = sqlite3.Row
    lookup = {(r["domain"], r["code"]): r["label_zh"]
              for r in conn.execute("SELECT domain, code, label_zh FROM lookup_values")}

    def label(domain, code):
        return lookup.get((domain, code), code or "")

    counts = {}
    for table_name in ("enemies", "enemy_intents", "enemy_intent_steps",
                       "enemy_ai_rules", "enemy_attack_templates",
                       "mechanics", "open_items", "lookup_values"):
        counts[table_name] = conn.execute(
            f"SELECT COUNT(*) FROM {table_name}").fetchone()[0]
    tier_counts = dict(conn.execute(
        "SELECT tier, COUNT(*) FROM enemies GROUP BY tier").fetchall())
    review_counts = dict(conn.execute(
        "SELECT review_status, COUNT(*) FROM enemies GROUP BY review_status").fetchall())
    open_by_priority = dict(conn.execute(
        "SELECT priority, COUNT(*) FROM open_items WHERE status='open' GROUP BY priority"
    ).fetchall())
    open_count = conn.execute(
        "SELECT COUNT(*) FROM open_items WHERE status='open'").fetchone()[0]
    resolved_count = counts["open_items"] - open_count

    now = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    lines = []
    lines.append("# 《Unfreeze the Eternity》敌人库总结（test 库 v0.4）")
    lines.append("")
    lines.append(f"生成时间：{now}  ")
    lines.append("数据来源：本会话按主创 2026-12-18 答复起草的 5 个测试敌人（无敌人原稿），"
                 "规则口径采用 AI交流区最新版（[主控_决策记录.md](../AI交流区/主控_决策记录.md)、"
                 "[00_项目基本设定总览_v0.2.md](../AI交流区/00_项目基本设定总览_v0.2.md)、"
                 "[战斗会话_规则口径确认_v0.1](../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)、"
                 "[地图会话_区域系统交付_v0.3](../AI交流区/地图会话_区域系统交付_v0.3_20261218.md)）。  ")
    lines.append("敌人 AI 实现：`Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/`"
                 "（纯 C#，`IEnemyIntentPlanner` 实现 + 自定义意图步骤 + 离线测试）。  ")
    lines.append("2026-12-18 最新确认：若无特殊增益，护盾每回合刷新；攻击区域遮挡以攻击中心为起点；"
                 "move_budget 按路径费用；多攻击步骤要求每个攻击步骤都可覆盖；嘲讽范围写在卡牌里。  ")
    lines.append("2026-12-22 ID 规则：`enemy_id` 为4位数字，前2位阶段、后2位编号；当前 0101–0105；"
                 "意图/模板内部 ID 未改。  ")
    lines.append("数据库：`敌人库/test.db`　结构：`敌人库/schema.sql`　字段与修改指南：`敌人库/README.md`")
    lines.append("")
    lines.append("> 标记说明：〔规则〕=来自 AI交流区规则/实现口径；〔推补〕=本会话按理解补齐；"
                 "〔待补〕=尚未确定，见 open_items。")
    lines.append("")
    lines.append("## 1. 导入结果速览")
    lines.append("")
    lines.append(f"- 敌人 **{counts['enemies']}** 个、意图 **{counts['enemy_intents']}** 个、"
                 f"意图步骤 **{counts['enemy_intent_steps']}** 条、AI 规则 **{counts['enemy_ai_rules']}** 条、"
                 f"攻击模板 **{counts['enemy_attack_templates']}** 个、机制说明 **{counts['mechanics']}** 条、"
                 f"待办事项 **{counts['open_items']}** 条。")
    lines.append(f"- 敌人分档：普通 {tier_counts.get('normal', 0)}、精英 {tier_counts.get('elite', 0)}、"
                 f"Boss {tier_counts.get('boss', 0)}、召唤 {tier_counts.get('summon', 0)}、"
                 f"测试 {tier_counts.get('test', 0)}。")
    lines.append(f"- 校核状态：完整 {review_counts.get('complete', 0)}、"
                 f"含推补 {review_counts.get('inferred', 0)}、有待补 {review_counts.get('pending', 0)}。")
    lines.append(f"- 待办优先级：高 {open_by_priority.get('high', 0)}、"
                 f"中 {open_by_priority.get('medium', 0)}、低 {open_by_priority.get('low', 0)}。")
    lines.append(f"- 待办状态：未解决 {open_count} 条、已解决 {resolved_count} 条。")
    lines.append("")
    lines.append("主创本轮确认的边界：")
    lines.append("")
    lines.append("- 独立 SQLite 库（`敌人库/test.db`），不改动 `卡牌库/test.db`。")
    lines.append("- 敌人条目由本会话起草测试敌人，数值采用建议占位基线。")
    lines.append("- 表范围：敌人本体、意图/攻击模式、AI 选择规则、敌人攻击范围模板；"
                 "不含遭遇/编队/出生点、掉落/奖励/图鉴元数据。")
    lines.append("- AI 实现采用数据驱动意图池 + 条件/权重/冷却/阶段；"
                 "仇恨距离按主角判定、范围外完全待机；攻击模板含射程/攻击中心，"
                 "AI 枚举射程内中心格并旋转 6 朝向；能剩下 move_budget 时移动后执行攻击。")
    lines.append("- **敌人本体不含初始护盾**；护盾仅由意图步骤赋予/刷新；主创追加确认“若无特殊增益，护盾每回合刷新”。")
    lines.append("- 首期行为：移动、攻击、自身增益/护盾刷新；不含施加减益/状态、召唤。")
    lines.append("- 2026-12-22：5 个测试敌人的 `enemy_id` 改为 `0101`–`0105`（前2位阶段、后2位编号）。")
    lines.append("")
    lines.append("## 2. 每个敌人应拥有的字段")
    lines.append("")
    lines.append("### 2.1 敌人本体（`enemies`）")
    lines.append("")
    lines.append(table(
        ["字段", "类型", "说明"],
        [
            ["`enemy_id`", "TEXT PK", "4位数字 ID（TEXT 保留前导0；前2位阶段+后2位编号；当前 0101–0105）。"],
            ["`name`", "TEXT UNIQUE", "中文名；运行时写入 `BattleUnit.Name`。"],
            ["`tier`", "TEXT", "`normal` 普通 / `elite` 精英 / `boss` 首领 / `summon` 召唤物 / `test` 测试。"],
            ["`max_hp`", "INTEGER", "最大生命；对应 `BattleUnit.MaxHp`，必须 > 0。"],
            ["`speed`", "INTEGER", "速度；对应 `BattleUnit.Speed`，敌方阶段速度降序，同速按单位 ID 升序（当前实现默认）。"],
            ["`aggro_distance`", "INTEGER", "仇恨距离（按与主角的六边形距离）；范围外完全待机（主创确认）。"],
            ["`move_budget`", "INTEGER", "每回合规划器可用的移动步数；0 表示原地。引擎不强制，仅作 AI 约束。"],
            ["`movement_traits`", "TEXT", "逗号分隔移动词条，当前可用 `ghost`（幽灵）；对应 `MovementTraits`。"],
            ["`ai_mode`", "TEXT", "`weighted_random` 加权随机 / `priority` 优先级优先 / `sequence` 固定序列。"],
            ["`ai_avoid_immediate_repeat`", "INTEGER 0/1", "有其他可用候选时，避免连续使用与上一回合相同的意图。"],
            ["`targeting_rule`", "TEXT", "主要目标规则：`nearest_hostile` / `taunt_first_then_nearest` / `lowest_hp` / `player_only`。"],
            ["`description`", "TEXT", "设计定位/行为摘要（非图鉴文本）。"],
            ["`source` / `review_status` / `review_note` / `notes`", "TEXT", "来源、校核状态、推补摘要、备注。"],
            ["（无初始护盾列）", "—", "按主创确认：护盾只在意图步骤中赋予/刷新；运行时以 shield=0 初始化，"
                                  "默认每玩家回合刷新到意图累计的护盾值（特殊增益例外未建模）。"],
        ],
    ))
    lines.append("")
    lines.append("### 2.2 AI 选择规则（`enemy_ai_rules`）")
    lines.append("")
    lines.append(table(
        ["字段", "类型", "说明"],
        [
            ["`rule_id`", "INTEGER PK", "规则序号。"],
            ["`enemy_id`", "TEXT FK", "所属敌人。"],
            ["`intent_id`", "TEXT FK", "候选意图。"],
            ["`priority`", "INTEGER", "优先级；`priority` 模式取最大，`sequence` 模式按降序轮转。"],
            ["`weight`", "REAL", "`weighted_random` 模式的权重，必须 > 0。"],
            ["`condition`", "TEXT", "条件代码（见 lookup_values 的 `ai_condition`）。"],
            ["`condition_params_json`", "TEXT JSON NULL", "条件参数，如 `{\"value\":0}`、`{\"status_id\":\"taunt\"}`、`{\"round\":2}`。"],
            ["`min_hp_pct` / `max_hp_pct`", "REAL NULL", "自身 HP 百分比区间（闭区间），用于阶段阈值；应满足 min≤max。"],
            ["`cooldown_rounds`", "INTEGER", "使用后接下来 N 个整轮不可再次选择；0=无冷却。"],
            ["`max_uses_per_battle`", "INTEGER NULL", "每场战斗最多使用次数；NULL=不限。"],
            ["`enabled`", "INTEGER 0/1", "是否启用。"],
            ["`source` / `notes`", "TEXT", "来源与备注。"],
        ],
    ))
    lines.append("")
    lines.append("### 2.3 意图与步骤（`enemy_intents` / `enemy_intent_steps`）")
    lines.append("")
    lines.append("意图字段：`intent_id`（PK）、`name`（显示名）、`icon`（头顶小图标键，可空）、"
                 "`description`、`source`、`review_status`、`review_note`、`notes`。")
    lines.append("")
    lines.append("步骤字段及按类型必填：")
    lines.append("")
    lines.append(table(
        ["字段", "说明"],
        [
            ["`step_id` / `intent_id` / `seq`", "步骤主键、所属意图、顺序（从 1 连续）。"],
            ["`step_type`", "`attack` 攻击 / `gain_shield` 获得护盾 / `self_buff` 自身增益。"
                          "`move` 类型保留但当前数据不使用，移动由 AI 规划器生成。"],
            ["`area_template_id`（attack 必填）", "攻击范围模板引用。"],
            ["`damage_type`（attack 必填）", "`normal` 普通 / `emp` EMP；一个攻击步骤内所有格值共用。"],
            ["`move_rule`（旧 move 字段）", "`approach_attack` / `approach` / `kite` / `retreat` / `stay` / `fixed_cell`；"
                                           "当前测试数据不含 move 步骤，保留作扩展。"],
            ["`amount_formula`（gain_shield/self_buff 必填）", "护盾量/增益量公式文本，如 `5`、`2`。"],
            ["`duration_kind` / `duration_rounds`", "持续作用域；`rounds` 必须给 `duration_rounds`。"],
            ["`buff_type`（self_buff 必填）", "`attack_damage_bonus` / `speed_bonus`。"],
            ["`params_json`", "扩展参数：如 `stack_mode`、`applies_to`；旧 move 的 `keep_distance`/`cell_id` 仍保留。"],
            ["`source` / `notes`", "来源与备注。"],
        ],
    ))
    lines.append("")
    lines.append("### 2.4 敌人攻击范围模板（`enemy_attack_templates`）")
    lines.append("")
    lines.append(table(
        ["字段", "说明"],
        [
            ["`template_id` / `name`", "稳定 ID（对应地图 RegionDefinition.Id）与显示名。"],
            ["`shape` / `radius`", "`disk` / `ring` / `line` / `custom`；非 custom 必须有 radius。"],
            ["`range`", "射程：敌人到攻击中心的最大六边形距离（主创确认新增）。"],
            ["`attack_center`", "攻击中心：模板内的中心格，通常为 `{\"q\":0,\"r\":0}`；运行时归一化并作为旋转基准（主创确认新增）。"],
            ["`cells_json`", "区域相对坐标数组：`[{\"q\":0,\"r\":0,\"values\":[5]}, ...]`；values 为有序数值列表。"],
            ["`anchor`", "`actor` / `target` / `trigger` / `fixed`；新数据设为 `target`（区域放置于所选攻击中心）。"],
            ["`obstacle_filter`", "`none` / `attack_range` / `line_of_sight`；示例使用 `attack_range`。"],
            ["`content_version`", "模板内容版本，≥1。"],
            ["`description` / `source` / `review_status` / `notes`", "形状/数值说明与来源校核。"],
        ],
    ))
    lines.append("")
    lines.append("### 2.5 AI 选择与站位规则摘要")
    lines.append("")
    lines.append("**意图选择**：对每个存活敌人按 `enemy_ai_rules` 评估 `enabled=1`、"
                 "自身 HP% 在 `[min_hp_pct, max_hp_pct]` 闭区间内、冷却满足、"
                 "未超 `max_uses_per_battle`、`condition` 成立；若启用 `ai_avoid_immediate_repeat`，"
                 "在其他候选存在时排除与上一意图相同的候选。`weighted_random` 按 `weight` 加权随机；"
                 "`priority` 取 `priority` 最大（并列取 `rule_id` 最小）；`sequence` 按 `priority` 降序轮转。"
                 "无候选时先忽略避免重复再选；仍无则锁定空意图。")
    lines.append("")
    lines.append("**站位/攻击**（主创 2026-12-18 追加确认）：玩家在 `aggro_distance`（按主角距离）外完全待机。"
                 "进入仇恨后按 `targeting_rule` 选主要目标；仅自身意图原地执行。攻击意图按"
                 "“射程内中心格 × 6 朝向”判断覆盖：")
    lines.append("- 当前位置已有覆盖且攻击中心也能覆盖目标 → 原地攻击（中心=目标）。")
    lines.append("- 当前位置已有覆盖但中心不能覆盖 → 若移动到“中心可覆盖”的格子所需预算"
                 "**小于** `move_budget`，则移动＋攻击（中心=目标）；否则原地攻击，"
                 "并在覆盖玩家的落点中选目标受击伤害最大者。")
    lines.append("- 当前位置没有覆盖 → 若存在“中心可覆盖”的可达格且所需预算小于 `move_budget`，"
                 "则移动后执行攻击；预算刚好耗尽时只移动；否则只移动并在 `move_budget` 内尽量接近目标。")
    lines.append("- 攻击中心=目标格即“攻击中心覆盖”；“攻击范围覆盖”指任一合法放置使目标处于有效区域。"
                 "攻击落点并列时取中心离目标更近者，再按朝向/中心格稳定排序。")
    lines.append("")
    lines.append("**护盾刷新**：enemyai 的 `EnemyAiGainShieldStep` 把获得的护盾累计到 "
                 "`ShieldRefreshValue`，并在每个玩家回合开始（TurnStarted）把存活敌人的 `Shield` "
                 "刷回该值；未获得过则为 0。特殊增益对刷新的修改尚未建模。")
    lines.append("")
    lines.append("**嘲讽范围**：由卡牌定义（`status_definitions.taunt.rules_json.radius_hex`，"
                 "当前卡牌库暂按 1 推补）；enemyai 提供可选 `IEnemyTauntRangeProvider`，"
                 "未注入时退化为任意带 `taunt` 状态单位都优先。")
    lines.append("")
    lines.append("完整定义见 `mechanics.enemy_ai_positioning`、README 与 enemyai 包 README。")
    lines.append("")

    lines.append("## 3. 敌人总览")
    lines.append("")
    overview = conn.execute(
        "SELECT enemy_id, name, tier, tier_zh, max_hp, speed, aggro_distance, move_budget, "
        "movement_traits, ai_mode, ai_mode_zh, ai_avoid_immediate_repeat, "
        "targeting_rule, targeting_rule_zh, "
        "enabled_rule_count, intent_count, review_status "
        "FROM v_enemies_overview ORDER BY "
        "CASE tier WHEN 'boss' THEN 1 WHEN 'elite' THEN 2 WHEN 'normal' THEN 3 ELSE 4 END, "
        "max_hp"
    ).fetchall()
    lines.append(table(
        ["enemy_id", "名称", "分档", "HP", "速度", "仇恨", "移动力", "移动词条", "AI 模式",
         "避免重复", "目标规则", "启用规则", "意图数", "校核"],
        [[r["enemy_id"], r["name"], r["tier_zh"], r["max_hp"], r["speed"],
          r["aggro_distance"], r["move_budget"], r["movement_traits"], r["ai_mode_zh"],
          r["ai_avoid_immediate_repeat"], r["targeting_rule_zh"],
          r["enabled_rule_count"], r["intent_count"], r["review_status"]]
         for r in overview],
    ))
    lines.append("")

    lines.append("## 4. 逐敌人摘要与 AI 规则")
    lines.append("")
    enemies = conn.execute("SELECT * FROM enemies ORDER BY enemy_id").fetchall()
    for e in enemies:
        lines.append(f"### {e['name']}（`{e['enemy_id']}`）")
        lines.append("")
        lines.append("- 分档：" + label("tier", e["tier"]) +
                     f"；HP {e['max_hp']}；速度 {e['speed']}；仇恨距离 {e['aggro_distance']}；"
                     f"移动力 {e['move_budget']}；"
                     f"移动词条：{e['movement_traits'] or '无'}")
        lines.append("- AI：" + label("ai_mode", e["ai_mode"]) +
                     f"；避免连续重复：{e['ai_avoid_immediate_repeat']}；"
                     f"目标规则：{label('targeting_rule', e['targeting_rule'])}")
        lines.append("- 描述：" + e["description"])
        rules = conn.execute(
            "SELECT * FROM enemy_ai_rules WHERE enemy_id=? ORDER BY priority DESC, rule_id",
            (e["enemy_id"],)).fetchall()
        rule_rows = []
        for r in rules:
            intent = conn.execute(
                "SELECT name FROM enemy_intents WHERE intent_id=?",
                (r["intent_id"],)).fetchone()
            condition = label("ai_condition", r["condition"])
            if r["condition_params_json"]:
                condition += " " + r["condition_params_json"]
            hp_range = ""
            if r["min_hp_pct"] is not None or r["max_hp_pct"] is not None:
                hp_range = f"{r['min_hp_pct'] if r['min_hp_pct'] is not None else 0}–" \
                           f"{r['max_hp_pct'] if r['max_hp_pct'] is not None else 100}%"
            rule_rows.append([
                r["rule_id"], intent["name"] if intent else r["intent_id"],
                r["priority"], r["weight"], condition, hp_range or "—",
                r["cooldown_rounds"], r["max_uses_per_battle"] or "—",
                "是" if r["enabled"] else "否", r["notes"] or "",
            ])
        lines.append("")
        lines.append(table(
            ["规则", "意图", "优先级", "权重", "条件", "HP 阶段", "冷却(轮)", "限次", "启用", "备注"],
            rule_rows,
        ))
        lines.append("")
        for r in rules:
            intent = conn.execute(
                "SELECT * FROM enemy_intents WHERE intent_id=?",
                (r["intent_id"],)).fetchone()
            if not intent:
                continue
            lines.append(f"- **{intent['name']}**（`{intent['intent_id']}`）：{intent['description']}")
            steps = conn.execute(
                "SELECT * FROM enemy_intent_steps WHERE intent_id=? ORDER BY seq",
                (intent["intent_id"],)).fetchall()
            for s in steps:
                if s["step_type"] == "attack":
                    detail = (f"攻击 `{s['area_template_id']}`（{label('damage_type', s['damage_type'])}）")
                elif s["step_type"] == "move":
                    detail = (f"移动 `{s['move_rule']}`"
                              + (f" {s['params_json']}" if s["params_json"] else ""))
                elif s["step_type"] == "gain_shield":
                    detail = (f"获得护盾 {s['amount_formula']}（{label('duration_kind', s['duration_kind'])}）"
                              + (f" {s['params_json']}" if s["params_json"] else ""))
                elif s["step_type"] == "self_buff":
                    detail = (f"自身增益 {s['buff_type']} +{s['amount_formula']}"
                              f"（{label('duration_kind', s['duration_kind'])}）"
                              + (f" {s['params_json']}" if s["params_json"] else ""))
                else:
                    detail = s["step_type"]
                lines.append(f"    {s['seq']}. {detail}")
        lines.append("")

    lines.append("## 5. 攻击范围模板")
    lines.append("")
    templates = conn.execute(
        "SELECT * FROM enemy_attack_templates ORDER BY template_id").fetchall()
    lines.append(table(
        ["template_id", "名称", "形状/半径", "射程", "攻击中心", "格数", "逐格数值",
         "锚点", "遮挡", "描述", "校核"],
        [[t["template_id"], t["name"], f"{t['shape']} r{t['radius']}", t["range"],
          t["attack_center"], len(json.loads(t["cells_json"])), values_summary(t["cells_json"]),
          label("region_anchor", t["anchor"]),
          label("obstacle_filter", t["obstacle_filter"]),
          t["description"], t["review_status"]]
         for t in templates],
    ))
    lines.append("")
    lines.append("> 每个数值由攻击步骤的 `damage_type` 决定伤害类型；同一攻击步骤内所有格值共用该类型。"
                 "`cells_json` 的 values 组合可表示多段伤害。")
    lines.append("")

    lines.append("## 6. 规则说明（mechanics）")
    lines.append("")
    mechanics = conn.execute("SELECT * FROM mechanics ORDER BY mechanic_id").fetchall()
    lines.append(table(
        ["mechanic_id", "名称", "摘要", "来源", "备注"],
        [[m["mechanic_id"], m["name"], m["summary"], m["source"], m["notes"] or ""]
         for m in mechanics],
    ))
    lines.append("")

    lines.append("## 7. 待补/待确认事项（open_items）")
    lines.append("")
    open_items = conn.execute(
        "SELECT * FROM open_items WHERE status='open' ORDER BY "
        "CASE priority WHEN 'high' THEN 1 WHEN 'medium' THEN 2 ELSE 3 END, item_id"
    ).fetchall()
    lines.append(table(
        ["#", "优先级", "对象", "字段", "问题", "当前值", "补齐方法"],
        [[o["item_id"], o["priority"], f"{o['target_type']}:{o['target_id'] or ''}".rstrip(":"),
          o["field_name"] or "", o["issue"], o["current_value"] or "", o["how_to_fill"]]
         for o in open_items],
    ))
    lines.append("")

    lines.append("## 8. 与战斗包的对接结论")
    lines.append("")
    lines.append("- 本体：`BattleUnit` 已有 Name/Team/Kind/MaxHp/Hp/Shield/Speed/CellId/MovementTraits；"
                 "`enemyai` 的 `EnemyAiSpawner` 用 `AddUnit` 生成敌人（shield=0）并绑定 enemy_id。")
    lines.append("- 意图：`EnemyIntent(name, steps)`，每个存活敌人每回合锁定一个；"
                 "移动步骤用 `EnemyMoveStep(destinationCellId)`；攻击使用 enemyai 的"
                 "`EnemyAiAttackStep`（指定攻击中心与朝向）；护盾/增益使用"
                 "`EnemyAiGainShieldStep` / `EnemyAiSelfBuffStep`。")
    lines.append("- 规划：`EnemyAiPlanner` 实现 `IEnemyIntentPlanner`，包含仇恨判定、"
                 "目标选择、规则池选择、站位/攻击中心计算与运行时状态；"
                 "测试工程 `Tools/EnemyAi.Tests` 通过 18 项离线测试。")
    lines.append("- 护盾：规划器首次调用时注册 `TurnStarted` 触发器，每个玩家回合开始把存活敌人的 "
                 "`Shield` 刷回 `ShieldRefreshValue`；`EnemyAiGainShieldStep` 同时更新当前护盾与该刷新值。")
    lines.append("- 嘲讽：`EnemyAiPlanner` 接受可选 `IEnemyTauntRangeProvider`；卡牌/宿主注入后按"
                 "“敌人到嘲讽单位距离≤卡牌半径”过滤，未注入时退化为任意 taunt 单位优先。")
    lines.append("- 预览：`EnemyAiAttackStep` 为 public，公开 `Region`、`CenterCellId`、`DamageType`、"
                 "`RotationSteps`，可供 UI 绘制锁定后的红格。")
    lines.append("- 内容：`敌人库/tools/generate_enemy_ai_content.py` 从 test.db 生成"
                 "`EnemyAiTestContent.g.cs`；运行时 SQLite 直接读取尚未实现。")
    lines.append("- 攻击模板：仍对应 `RegionDefinition`；`敌人库/tools/export_region_json.py` "
                 "可导出可导入区域编辑器的 JSON（攻击中心/射程由 enemyai 读取数据库字段，不写入该 JSON）。")
    lines.append("- 仍未确认/未实现：自身增益粒度/持续、护盾特殊增益对刷新规则的修改、"
                 "攻击中心是否要求敌人→中心的攻击视线遮挡、卡牌嘲讽半径到 enemyai 的注入接线、"
                 "旧 move 字段废弃、EMP 定位、正式敌人名单/数值。详见 open_items 与 README。")
    lines.append("")

    lines.append("## 9. 来源与文件")
    lines.append("")
    lines.append("- [主控_决策记录.md](../AI交流区/主控_决策记录.md)")
    lines.append("- [项目基本设定总览 v0.2](../AI交流区/00_项目基本设定总览_v0.2.md)")
    lines.append("- [战斗会话_规则口径确认 v0.1](../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)")
    lines.append("- [战斗会话_核心实现交付 v0.1](../AI交流区/战斗会话_核心实现交付_v0.1_20261218.md)")
    lines.append("- [地图会话_区域系统交付 v0.3](../AI交流区/地图会话_区域系统交付_v0.3_20261218.md)")
    lines.append("- [敌人会话_字段总结与test库交付 v0.3](../AI交流区/敌人会话_字段总结与test库交付_v0.3_20261218.md)")
    lines.append("- [敌人会话_字段总结与test库交付 v0.4](../AI交流区/敌人会话_字段总结与test库交付_v0.4_20261222.md)")
    lines.append("- [敌人会话_敌人ID规则调整 v0.1](../AI交流区/敌人会话_敌人ID规则调整_v0.1_20261222.md)")
    lines.append("- [敌人会话_Unity数据库编辑器插件 v0.1](../AI交流区/敌人会话_Unity数据库编辑器插件_v0.1_20261222.md)")
    lines.append("- [战斗包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/README.md>)")
    lines.append("- [敌人 AI 包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/README.md>)")
    lines.append("- [敌人 DB 编辑器包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemydb/README.md>)")
    lines.append("- [敌人库字段与修改指南](README.md)")
    lines.append("- [表结构](schema.sql)")
    lines.append("")

    output = pathlib.Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text("\n".join(lines), encoding="utf-8")
    conn.close()
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(f"已生成：{output}")


if __name__ == "__main__":
    main()
