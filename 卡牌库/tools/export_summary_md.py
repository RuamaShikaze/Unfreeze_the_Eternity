#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从 test.db 生成《卡牌导入总结.md》。

用法：
    python 卡牌库/tools/export_summary_md.py
    python 卡牌库/tools/export_summary_md.py --db 卡牌库/test.db --output 卡牌库/卡牌导入总结.md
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
DEFAULT_OUT = DB_DIR / "卡牌导入总结.md"

LABELS = {
    "attack": "攻击",
    "insight": "灵光",
    "equipment": "武备",
    "status": "状态",
    "quest": "任务",
    "story": "剧情",
    "special": "特殊",
    "assist": "协助者",
    "self": "自身",
    "single_enemy": "单体敌方",
    "cell": "指定格",
    "normal": "普通",
    "emp": "EMP",
    "complete": "完整",
    "inferred": "含推补",
    "pending": "有待补",
    "resolve": "结算时",
    "trigger": "触发",
    "on_kill": "目标死亡时",
    "on_no_kill": "目标未死亡时",
    "instant": "即时",
    "turn": "本回合",
    "rounds": "持续回合",
    "battle": "本场战斗",
    "permanent": "永久",
}

SOURCE_MARK = {
    "card_text": "",
    "rule": "〔规则〕",
    "inferred": "〔推补〕",
    "pending": "〔待补〕",
}

TRIGGER_LABEL = {
    "turn_start": "回合开始",
    "card_played": "打出一张牌",
    "card_targeted": "选择目标时",
    "card_resolved": "卡牌结算后",
    "unit_died": "单位死亡",
    "round_end": "整轮结束",
    "enemy_attack_trigger": "敌方攻击段触发",
}


def md(value):
    if value is None:
        return ""
    text = str(value)
    return text.replace("|", "\\|").replace("\r\n", "<br>").replace("\n", "<br>")


def load_params(raw):
    if not raw:
        return {}
    try:
        return json.loads(raw)
    except Exception:
        return {}


def fmt_effect(r, action_names=None):
    et = r["effect_type"]
    params = load_params(r["params_json"])
    timing = r["timing"]
    trigger = r["trigger_event"]
    if timing == "trigger":
        prefix = f"[触发:{TRIGGER_LABEL.get(trigger, trigger)}] "
    elif timing == "on_kill":
        prefix = "[目标死亡] "
    elif timing == "on_no_kill":
        prefix = "[目标未死亡] "
    else:
        prefix = ""

    if et == "damage_single":
        amount = r["amount_formula"] or ""
        dmg = LABELS.get(r["damage_type"], r["damage_type"] or "")
        text = f"单体伤害 {amount}{dmg}"
        if params.get("repeat"):
            text += f" ×{params.get('repeat_count_formula')}（每段独立）"
    elif et == "damage_area":
        amount = r["amount_formula"] or ""
        dmg = LABELS.get(r["damage_type"], r["damage_type"] or "")
        text = f"范围伤害 {amount}{dmg}"
    elif et == "move":
        text = f"移动≤{params.get('max_steps')}格"
    elif et == "move_with_damage":
        text = f"移动≤{params.get('max_steps')}格，每经过格对{params.get('target_team')}造成{r['amount_formula']}{LABELS.get(r['damage_type'], r['damage_type'] or '')}伤害"
    elif et == "teleport":
        formula = params.get("range_formula", "?")
        text = f"闪现至目标格（范围公式={formula}，忽略路径阻挡）"
    elif et == "draw_cards":
        text = f"抽{('x' if r['amount_formula'] == 'x' else r['amount_formula'])}张牌"
    elif et == "draw_to_hand_size":
        text = f"将手牌补至{r['amount_formula']}张"
    elif et == "discard_all_hand":
        text = "丢弃全部手牌（数量计为x）"
    elif et == "exhaust_hand_cards_by_tag":
        card_tag = params.get("card_tag")
        if action_names and card_tag in action_names:
            card_tag = action_names[card_tag]
        text = f"消耗手牌中所有标签「{card_tag}」的牌（数量计为x）"
    elif et == "exhaust_selected_hand_cards":
        text = f"消耗选定的手牌（数量x，至少{params.get('min')}张）"
    elif et == "generate_cards":
        text = f"生成「{r['generated_action_name_zh'] or r['generated_action_id']}」×{r['amount_formula']} 到手牌"
    elif et == "modify_cost":
        kind = params.get("modifier_kind")
        value = params.get("value")
        if kind == "set_to_zero":
            text = "本回合手牌固有时置零"
        elif kind == "percent":
            text = f"本回合手牌固有时 {value:+d}%"
        else:
            text = f"费用修正 {kind} {value}"
        if params.get("affects_x"):
            text += "（含X费）"
    elif et == "block_draw":
        text = "本回合无法再抽牌"
    elif et == "gain_time_ruler":
        text = f"时尺 +{r['amount_formula']}"
    elif et == "refund_time_ruler":
        text = f"返还时尺 +{r['amount_formula']}"
    elif et == "apply_status":
        text = f"施加「{r['status_name'] or r['status_id']}」（{r['duration_rounds']}回合）"
    elif et == "apply_counter_mark":
        text = "将选定的一张手牌逆构化"
    elif et == "increase_counter_capacity":
        text = f"准备区容量 +{r['amount_formula']}（本场战斗）"
    elif et == "set_disposition":
        text = f"去向：{params.get('disposition')}"
    elif et == "set_instance_cost":
        text = f"此牌固有时置 {r['amount_formula']}"
    elif et == "summon_unit":
        text = (
            f"召唤{params.get('unit_kind')}（HP={params.get('hp')}，护盾={params.get('shield')}，"
            f"速度={params.get('speed')}，嘲讽半径={params.get('taunt_radius')}，持续{r['duration_rounds']}回合）"
        )
    else:
        text = f"{et} {r['amount_formula'] or ''}".strip()

    if r["condition"]:
        text += f"（条件：{r['condition']}）"
    mark = SOURCE_MARK.get(r["source"], "")
    return prefix + text + mark


def main():
    parser = argparse.ArgumentParser(description="从 test.db 生成卡牌导入总结")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--output", default=str(DEFAULT_OUT))
    args = parser.parse_args()

    db_path = pathlib.Path(args.db)
    out_path = pathlib.Path(args.output)
    conn = sqlite3.connect(str(db_path))
    conn.row_factory = sqlite3.Row

    actions = conn.execute("SELECT * FROM v_actions_overview ORDER BY source_line").fetchall()
    effects = conn.execute("SELECT * FROM v_action_effects ORDER BY action_name_zh, seq").fetchall()
    effects_by_action = {}
    for e in effects:
        effects_by_action.setdefault(e["action_id"], []).append(e)

    keyword_rows = conn.execute("SELECT * FROM v_action_keywords").fetchall()
    keywords_by_action = {}
    for k in keyword_rows:
        keywords_by_action.setdefault(k["action_id"], []).append(k["keyword_name_zh"])
    names_by_id = {a["action_id"]: a["name_zh"] for a in actions}

    lines = []
    lines.append("# 《卡牌与效果》导入总结（test库 v0.2）")
    lines.append("")
    lines.append(f"生成时间：{datetime.datetime.now().strftime('%Y-%m-%d %H:%M:%S')}  ")
    lines.append("数据来源：`卡牌与效果.txt`；规则口径采用 AI交流区 2026-12-18 最新版"
                 "（[主控_决策记录.md](../AI交流区/主控_决策记录.md)、"
                 "[00_项目基本设定总览_v0.2.md](../AI交流区/00_项目基本设定总览_v0.2.md)、"
                 "[战斗会话_规则口径确认_v0.1](../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)）；"
                 "字段基准：[ActionDefinition.cs](../Unfreeze%20the%20Eternity/Packages/com.unfreeze.eternity.battle/Runtime/Core/ActionDefinition.cs)。  ")
    lines.append("数据库：`卡牌库/test.db`　结构：`卡牌库/schema.sql`　字段与修改指南：`卡牌库/README.md`")
    lines.append("")
    lines.append("> 标记说明：〔规则〕=来自AI交流区规则/实现口径；〔推补〕=本会话按理解补齐；〔待补〕=尚未确定，见 open_items。")
    lines.append("> 2026-12-21 晚更新：主创已确认 01008 诱饵半径 2、01010 按 DB 的移动→伤害→移动与 DB 射程、01013 结算后返还/目标绑定/重复施加只累加持续时间、01019 射程=烧掉手牌数 X、01025 角色中心且抽牌堆为空时才能打出。本文件中的〔推补〕/待补状态是导入时记录，最新以卡牌库 README 和 AI交流区交接为准。")
    lines.append("> 2026-12-22 更新：行动类型枚举扩展为 `attack/insight/equipment/status/quest/story/special/assist`；后五类当前仅分类标签，机制待定。")
    lines.append("")
    lines.append("## 1. 导入结果速览")
    lines.append("")
    action_count = len(actions)
    effect_count = len(effects)
    status_counts = {r["review_status"]: r["n"] for r in conn.execute(
        "SELECT review_status, COUNT(*) AS n FROM actions GROUP BY review_status")}
    category_counts = {r["category"]: r["n"] for r in conn.execute(
        "SELECT category, COUNT(*) AS n FROM actions GROUP BY category")}
    rarity_counts = {r["rarity"]: r["n"] for r in conn.execute(
        "SELECT rarity, COUNT(*) AS n FROM actions GROUP BY rarity")}
    open_count = conn.execute("SELECT COUNT(*) FROM open_items WHERE status='open'").fetchone()[0]
    lines.append(f"- 已导入行动 **{action_count}** 张、有序效果 **{effect_count}** 条、逆构变体 1 条、状态 3 条、关键词 13 条、全局常量 5 条、机制说明 7 条。")
    lines.append(f"- 校核状态：完整 **{status_counts.get('complete', 0)}**、含推补 **{status_counts.get('inferred', 0)}**、有待补 **{status_counts.get('pending', 0)}**。")
    category_order = (
        ("attack", "攻击"),
        ("insight", "灵光"),
        ("equipment", "武备"),
        ("status", "状态"),
        ("quest", "任务"),
        ("story", "剧情"),
        ("special", "特殊"),
        ("assist", "协助者"),
    )
    lines.append(
        "- 分类：" + "、".join(
            f"{label} {category_counts.get(code, 0)}" for code, label in category_order
        ) + "。"
    )
    lines.append("- 稀有度：" + " / ".join(
        f"{k} {rarity_counts.get(k, 0)}" for k in ("common", "uncommon", "rare", "epic", "legendary")))
    high_priority_count = conn.execute(
        "SELECT COUNT(*) FROM open_items WHERE status='open' AND priority='high'"
    ).fetchone()[0]
    lines.append(f"- 待补/需确认事项：open_items 共 {open_count} 条（高优先级 {high_priority_count} 条）。")
    lines.append("")
    lines.append("已按最新口径处理的原卡表冲突：")
    lines.append("")
    lines.append("- 初始准备区容量为 **1**（原稿『初始两次准备上限』作废），三日月 → **准备区容量+1**。")
    lines.append("- 见切补上 **「消耗」**；见切使一张手牌获得逆构标记。")
    lines.append("- X 费受费用修正影响；费用修正在最终取整；数值全程浮点，中间量不取整。")
    lines.append("- 时尺不设硬上限；武备在战斗结束后回到构筑/牌组。")
    lines.append("- 行动范围默认遮挡：攻击/伤害、灵光、移动类 = AttackRange；传送、增益类 = None（新建模板默认，不追溯已有模板）。")
    lines.append("- 行动 ID 改为 5 位数字：前 2 位为角色/牌库号（当前全部按 01），后 3 位为牌序号；为保留前导 0 存为文本。新增 name_zh / name_en / rarity。")
    lines.append("")
    lines.append("## 2. 每张行动应拥有的字段")
    lines.append("")
    lines.append("### 2.1 引擎必需的 ActionDefinition 字段")
    lines.append("")
    lines.append("| 字段（本库列名） | 说明 |")
    lines.append("|---|---|")
    fields = [
        ("action_id", "5 位数字文本 ID：前 2 位角色/牌库号 + 后 3 位牌序号（ActionDefinition.Id）"),
        ("name_zh", "中文名（ActionDefinition.Name）"),
        ("category", "攻击/灵光/武备/状态/任务/剧情/特殊/协助者（ActionDefinition.Category；后五类当前仅分类标签，机制待定）"),
        ("cost_kind", "fixed 固定 / x（ActionDefinition.CostKind）"),
        ("base_cost", "固定费用；X 费为 NULL（ActionDefinition.BaseCost）"),
        ("target_mode", "self 自身 / single_enemy 单体敌方 / cell 指定格（ActionDefinition.TargetMode）"),
        ("range / range_formula", "射程（六边形距离整数）；公式射程用 range_formula，如散千乌的 x"),
        ("area_template_id / area_center", "范围模板引用；范围中心取目标格/施动者/触发者等"),
        ("exhaust", "是否带「消耗」；结算后是否进消耗堆（ActionDefinition.Exhaust）"),
        ("movement_traits", "移动词条，如 ghost 幽灵（ActionDefinition.MovementTraits）"),
        ("effects（action_effects 表）", "按 seq 有序的效果列表（ActionDefinition.Effects）"),
    ]
    for k, v in fields:
        lines.append(f"| `{k}` | {v} |")
    lines.append("")
    lines.append("### 2.2 内容/构筑管理扩展字段")
    lines.append("")
    lines.append("| 字段 | 用途 |")
    lines.append("|---|---|")
    ext = [
        ("name_en", "英文名（本库扩展；暂译，需校对）"),
        ("rarity", "稀有度（本库扩展；档位 common/uncommon/rare/epic/legendary，见 lookup_values）"),
        ("description / source_text / source_line", "规范化描述、卡面原文、原文行号（可追溯）"),
        ("play_restriction", "打出限制，如 draw_pile_empty（虚无刀界）"),
        ("area_source / target_mode_source / range_source / category_source", "各字段来源：card_text / rule / inferred / pending"),
        ("review_status / review_note / notes", "校核状态、自动推补摘要、人工假设说明"),
        ("library_scope / owner_hero", "主角专属/共享库归属；当前暂按 01 号角色专属库，见 open_items"),
        ("keywords（keywords + action_keywords）", "流派/机制标签（居合、架势、触发、变量X 等）"),
        ("status_definitions", "状态定义：稻纹、嘲讽、逆构标记"),
        ("action_variants", "逆构等派生变体（如裁风·逆构）"),
        ("battle_constants / mechanics", "全局常量与规则口径（时尺、初始容量、X费、取整、遮挡等）"),
        ("open_items", "待补/待确认清单，附补齐方法"),
    ]
    for k, v in ext:
        lines.append(f"| `{k}` | {v} |")
    lines.append("")
    lines.append("### 2.3 效果字段（action_effects）")
    lines.append("")
    lines.append("`seq`（顺序）、`timing`（resolve/trigger/on_kill/on_no_kill）、`trigger_event`、`effect_type`、`target`、`damage_type`、`amount_formula`、`duration_kind`、`duration_rounds`、`status_id`、`generated_action_id`、`condition`、`params_json`、`source`、`notes`。")
    lines.append("")
    lines.append("## 3. 全卡摘要")
    lines.append("")
    lines.append("| 行 | action_id | 中文名 | 英文名 | 稀有度 | 分类 | 费用 | 目标模式 | 射程 | 范围模板 | 消耗 | 关键词 | 效果链（按 seq） | 校核 |")
    lines.append("|---:|---|---|---|---|---|---|---|---:|---|---|---|---|")
    for a in actions:
        effs = "；".join(f"{e['seq']}.{fmt_effect(e, names_by_id)}" for e in effects_by_action.get(a["action_id"], []))
        kws = "、".join(keywords_by_action.get(a["action_id"], []))
        rng = a["range"] if a["range"] is not None else ""
        if a["range_formula"]:
            rng = f"{rng or ''}公式:{a['range_formula']}"
        area = ""
        if a["area_template_id"]:
            area = f"{a['area_template_id']}（半径{a['area_radius']}）"
        lines.append(
            "| " + " | ".join([
                str(a["source_line"]), f"`{a['action_id']}`", md(a["name_zh"]), md(a["name_en"]),
                md(a["rarity_zh"] or a["rarity"]),
                LABELS.get(a["category"], a["category"]), md(a["cost_display"]),
                LABELS.get(a["target_mode"], a["target_mode"]), md(rng), md(area),
                "是" if a["exhaust"] else "否", md(kws), md(effs),
                LABELS.get(a["review_status"], a["review_status"]),
            ]) + " |"
        )
    lines.append("")
    lines.append("## 4. 需要复核的行动")
    lines.append("")
    for status, title in (("pending", "4.1 待补（存在未定字段）"), ("inferred", "4.2 含推补（已填值，建议复核）")):
        lines.append(f"### {title}")
        lines.append("")
        rows = [a for a in actions if a["review_status"] == status]
        if not rows:
            lines.append("（无）")
        for a in rows:
            notes = a["notes"] or a["review_note"] or ""
            lines.append(f"- **{a['name_zh']}**（`{a['action_id']}` / {a['name_en']}）：{md(notes)}")
        lines.append("")
    lines.append("## 5. 已导入的全局与派生内容")
    lines.append("")
    lines.append("### 5.1 全局常量")
    lines.append("")
    lines.append("| constant_id | 名称 | 值 | 单位 | 来源 | 说明 |")
    lines.append("|---|---|---|---|---|---|")
    for r in conn.execute("SELECT * FROM battle_constants ORDER BY rowid"):
        lines.append(f"| `{r['constant_id']}` | {md(r['name'])} | {md(r['value'])} | {md(r['unit'])} | {r['source']} | {md(r['notes'])} |")
    lines.append("")
    lines.append("### 5.2 规则机制")
    lines.append("")
    lines.append("| mechanic_id | 名称 | 摘要 |")
    lines.append("|---|---|---|")
    for r in conn.execute("SELECT * FROM mechanics ORDER BY rowid"):
        lines.append(f"| `{r['mechanic_id']}` | {md(r['name'])} | {md(r['summary'])} |")
    lines.append("")
    lines.append("### 5.3 状态")
    lines.append("")
    lines.append("| status_id | 名称 | 类型 | 默认持续 | 说明 |")
    lines.append("|---|---|---|---:|---|")
    for r in conn.execute("SELECT * FROM status_definitions ORDER BY rowid"):
        lines.append(f"| `{r['status_id']}` | {md(r['name'])} | {r['kind']} | {r['default_duration_rounds'] if r['default_duration_rounds'] is not None else '—'} | {md(r['description'])} |")
    lines.append("")
    lines.append("### 5.4 派生变体（逆构示例）")
    lines.append("")
    lines.append("| variant_id | 名称 | 基础行动 | 费用 | 范围中心 | 效果 |")
    lines.append("|---|---|---|---|---|---|")
    for r in conn.execute("SELECT * FROM action_variants ORDER BY rowid"):
        lines.append(f"| `{r['variant_id']}` | {md(r['name'])} | `{r['base_action_id']}` | {r['cost_kind']} | {md(r['area_center'])} | {md(r['effect_summary'])} |")
    lines.append("")
    lines.append("## 6. 不能直接补齐的事项与补齐方法（open_items）")
    lines.append("")
    lines.append("| # | 优先级 | 对象 | 字段 | 问题 | 当前值 | 怎么补 |")
    lines.append("|---:|---|---|---|---|---|---|")
    for r in conn.execute("SELECT * FROM open_items WHERE status='open' ORDER BY "
                          "CASE priority WHEN 'high' THEN 1 WHEN 'medium' THEN 2 ELSE 3 END, item_id"):
        target = r["target_id"] or "全局"
        lines.append(
            "| " + " | ".join([
                str(r["item_id"]), r["priority"], md(target), md(r["field_name"]),
                md(r["issue"]), md(r["current_value"]), md(r["how_to_fill"]),
            ]) + " |"
        )
    lines.append("")
    lines.append("> 修改数据库的步骤、常用 SQL、与战斗包对接时的实现缺口，见 `卡牌库/README.md`。")
    lines.append("")

    text = "\n".join(lines)
    out_path.write_text(text, encoding="utf-8")
    conn.close()
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(f"wrote {out_path} ({len(text)} chars)")


if __name__ == "__main__":
    main()
