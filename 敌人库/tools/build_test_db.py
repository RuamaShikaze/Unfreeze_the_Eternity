#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
构建《Unfreeze the Eternity》敌人库测试库。

用法（在仓库根目录或用绝对路径均可）：
    python 敌人库/tools/build_test_db.py --force
    python 敌人库/tools/build_test_db.py --output 敌人库/test.db --force
    python 敌人库/tools/build_test_db.py --report .scratch/enemy_build_report.txt --force

说明：
  * 敌人内容原稿尚不存在；本脚本内的 5 个测试敌人、意图、攻击模板和数值均为
    本会话按主创 2026-12-18 答复起草的占位内容，全部标为 inferred/pending。
  * --force 会删除并重建目标库；若已在库中手工修改，请先备份，不要直接重跑。
  * 本脚本是“初始导入”的可复现来源；test.db 建好后可直接用 SQLite 工具修改。
"""

from __future__ import annotations

import argparse
import datetime
import json
import pathlib
import re
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DB_DIR = HERE.parent
SCHEMA_PATH = DB_DIR / "schema.sql"


def j(value):
    if value is None:
        return None
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"))


# ---------------------------------------------------------------------------
# 六边形几何辅助（与地图包一致的轴向坐标 q/r）
# ---------------------------------------------------------------------------

def hex_distance(q: int, r: int) -> int:
    return (abs(q) + abs(r) + abs(q + r)) // 2


def hex_disk(radius: int) -> list[tuple[int, int]]:
    coords = []
    for q in range(-radius, radius + 1):
        for r in range(-radius, radius + 1):
            if hex_distance(q, r) <= radius:
                coords.append((q, r))
    return sorted(coords)


# ---------------------------------------------------------------------------
# 枚举/字典
# ---------------------------------------------------------------------------

LOOKUPS = [
    # source
    ("source", "card_text", "卡面/原稿原文", "来自原始设计文本的字段。"),
    ("source", "rule", "规则/实现口径", "来自 AI交流区 最新规则或战斗包实现口径。"),
    ("source", "inferred", "推补", "本会话按理解补齐，需复核。"),
    ("source", "pending", "待补", "信息不足，暂用占位或留待确认。"),
    # review_status
    ("review_status", "complete", "完整", "字段齐全且已确认。"),
    ("review_status", "inferred", "含推补", "已填值但包含推补内容。"),
    ("review_status", "pending", "有待补", "存在未定字段或未实现行为。"),
    # tier
    ("tier", "normal", "普通", "普通战斗单位。"),
    ("tier", "elite", "精英", "更高生命/威胁的战斗单位。"),
    ("tier", "boss", "首领", "Boss 级单位。"),
    ("tier", "summon", "召唤物", "由其他单位或效果生成的单位。"),
    ("tier", "test", "测试", "仅用于测试。"),
    # ai_mode
    ("ai_mode", "weighted_random", "加权随机", "在符合条件且有冷却的规则中按 weight 加权随机选择。"),
    ("ai_mode", "priority", "优先级优先", "选择 priority 最大的可用规则（并列取 rule_id 最小）。"),
    ("ai_mode", "sequence", "固定序列", "按 priority 降序轮转可用规则。"),
    # targeting_rule
    ("targeting_rule", "nearest_hostile", "最近敌对单位", "选择最近的存活玩家阵营单位。"),
    ("targeting_rule", "taunt_first_then_nearest", "先嘲讽后最近", "优先在带嘲讽状态的玩家阵营单位中取最近，否则取最近。"),
    ("targeting_rule", "lowest_hp", "最低生命", "选择当前 HP 最低的玩家阵营单位。"),
    ("targeting_rule", "player_only", "仅主角", "只选择主角本体。"),
    # ai_condition
    ("ai_condition", "always", "始终", "不附加条件。"),
    ("ai_condition", "target_in_attack_region", "目标在攻击范围内", "本意图至少一个攻击步骤放在敌人当前格时，主要目标位于其有效区域。"),
    ("ai_condition", "target_outside_attack_region", "目标在攻击范围外", "本意图至少一个攻击步骤放在敌人当前格时，主要目标不在其有效区域。"),
    ("ai_condition", "self_shield_at_most", "自身护盾不高于", "当前护盾 <= condition_params_json.value。"),
    ("ai_condition", "self_shield_at_least", "自身护盾不低于", "当前护盾 >= condition_params_json.value。"),
    ("ai_condition", "target_has_status", "目标带有状态", "主要目标带有 condition_params_json.status_id 状态。"),
    ("ai_condition", "round_at_least", "轮次不低于", "当前轮次 >= condition_params_json.round。"),
    # step_type
    ("step_type", "move", "移动", "规划器决定目的格；引擎沿路径移动。"),
    ("step_type", "attack", "攻击", "使用攻击模板与伤害类型。"),
    ("step_type", "gain_shield", "获得护盾", "自身获得护盾；需要扩展意图步骤。"),
    ("step_type", "self_buff", "自身增益", "自身获得增益；需要扩展意图步骤。"),
    # damage_type
    ("damage_type", "normal", "普通", "对本体 ×1，对护盾 ×0.5。"),
    ("damage_type", "emp", "EMP", "对本体 ×0.5，对护盾 ×1。"),
    # move_rule
    ("move_rule", "approach_attack", "靠近至可攻击", "向主要目标靠近，直到本意图至少一个攻击步骤可覆盖目标；已覆盖则原地不动。"),
    ("move_rule", "approach", "靠近目标", "向主要目标靠近（不超过 move_budget）。"),
    ("move_rule", "kite", "保持距离", "目标过近时拉开距离；params_json.keep_distance 为期望距离。"),
    ("move_rule", "retreat", "远离目标", "远离主要目标（不超过 move_budget）。"),
    ("move_rule", "stay", "原地", "不移动。"),
    ("move_rule", "fixed_cell", "前往指定格", "前往 params_json.cell_id 指定的格子（测试/调试用）。"),
    # buff_type
    ("buff_type", "attack_damage_bonus", "攻击伤害加成", "提高攻击伤害；具体作用于每段/每次攻击待确认。"),
    ("buff_type", "speed_bonus", "速度加成", "提高速度；具体持续/叠加待确认。"),
    # duration_kind
    ("duration_kind", "instant", "即时", "立即生效，不持续。"),
    ("duration_kind", "turn", "本回合", "玩家回合作用域。"),
    ("duration_kind", "rounds", "持续回合", "按整轮计数，需填 duration_rounds。"),
    ("duration_kind", "battle", "本场战斗", "持续至战斗结束。"),
    ("duration_kind", "permanent", "永久", "持续至被显式移除。"),
    # area_shape
    ("area_shape", "disk", "圆盘", "以 (0,0) 为中心、半径内的六边形地格。"),
    ("area_shape", "ring", "环", "指定半径上的六边形地格。"),
    ("area_shape", "line", "线段", "直线上的地格。"),
    ("area_shape", "custom", "自定义", "cells_json 精确描述形状。"),
    # region_anchor
    ("region_anchor", "actor", "施动者", "以敌人当前所在格为锚点。"),
    ("region_anchor", "target", "目标", "以目标为锚点。"),
    ("region_anchor", "trigger", "触发者", "以触发者为锚点。"),
    ("region_anchor", "fixed", "固定位置", "固定地图位置。"),
    # obstacle_filter
    ("obstacle_filter", "none", "不遮挡", "不按地图遮挡过滤。"),
    ("obstacle_filter", "attack_range", "攻击范围遮挡", "读取 cell.blocks_attack_range。"),
    ("obstacle_filter", "line_of_sight", "视线遮挡", "读取 cell.blocks_line_of_sight。"),
    # movement_trait
    ("movement_trait", "ghost", "幽灵", "可穿过单位但不能停留，仍不能穿越障碍。"),
    # open_items
    ("open_item_target_type", "enemy", "敌人", "指向 enemies.enemy_id。"),
    ("open_item_target_type", "intent", "意图", "指向 enemy_intents.intent_id。"),
    ("open_item_target_type", "intent_step", "意图步骤", "指向 enemy_intent_steps.step_id。"),
    ("open_item_target_type", "ai_rule", "AI 规则", "指向 enemy_ai_rules.rule_id。"),
    ("open_item_target_type", "attack_template", "攻击模板", "指向 enemy_attack_templates.template_id。"),
    ("open_item_target_type", "global", "全局", "跨对象/全局事项。"),
    ("open_item_target_type", "engine_gap", "引擎缺口", "战斗包/地图包当前不支持。"),
    ("open_item_target_type", "mechanics", "机制说明", "指向 mechanics.mechanic_id。"),
    ("open_item_priority", "high", "高", "阻塞内容定稿或实现的关键项。"),
    ("open_item_priority", "medium", "中", "影响可用性，建议尽快确认。"),
    ("open_item_priority", "low", "低", "可后续处理。"),
    ("open_item_status", "open", "未解决", "待确认/待补。"),
    ("open_item_status", "resolved", "已解决", "已确认并修改完毕。"),
]


# ---------------------------------------------------------------------------
# 敌人攻击范围模板
# ---------------------------------------------------------------------------

def make_attack_template(template_id, name, radius, attack_range, value_fn, description):
    cells = []
    for q, r in hex_disk(radius):
        cells.append({"q": q, "r": r, "values": value_fn(q, r)})
    return {
        "template_id": template_id,
        "name": name,
        "shape": "disk",
        "radius": radius,
        "range": attack_range,
        "attack_center": j({"q": 0, "r": 0}),
        "cells_json": j(cells),
        "anchor": "target",
        "obstacle_filter": "attack_range",
        "content_version": 1,
        "description": description,
        "source": "inferred",
        "review_status": "inferred",
        "notes": "测试模板：射程、数值、形状与遮挡为推补，待主创/地图资产生成确认。",
    }


ATTACK_TEMPLATES = [
    make_attack_template(
        "enemy_attack_slash_r1", "裂时横斩（半径1）", 1, 1,
        lambda q, r: [5],
        "射程1（敌人到攻击中心），半径1圆盘共7格，每格1段5点普通伤害（伤害类型由意图步骤给出）。",
    ),
    make_attack_template(
        "enemy_attack_heavy_r1", "碎时重击（半径1）", 1, 1,
        lambda q, r: [9],
        "射程1，半径1圆盘共7格，每格1段9点普通伤害。",
    ),
    make_attack_template(
        "enemy_attack_bolt_r2", "朔时点射（半径2）", 2, 2,
        lambda q, r: [4],
        "射程2，半径2圆盘共19格，每格1段4点普通伤害。",
    ),
    make_attack_template(
        "enemy_attack_emp_r1", "钟鸣脉冲（半径1，EMP）", 1, 1,
        lambda q, r: [8],
        "射程1，半径1圆盘共7格，每格1段8点EMP伤害；EMP对无护盾本体按 ×0.5 结算。",
    ),
    make_attack_template(
        "enemy_attack_slam_r2", "棺骸震击（半径2，内高外低）", 2, 2,
        lambda q, r: [6] if hex_distance(q, r) <= 1 else [3],
        "射程2，半径2圆盘共19格；半径0–1的7格每格6点、半径2的12格每格3点普通伤害。",
    ),
    make_attack_template(
        "enemy_attack_barrage_r2", "岁潮连击（半径2，两段）", 2, 2,
        lambda q, r: [3, 3],
        "射程2，半径2圆盘共19格，每格2段3点普通伤害（按时序逐段结算，共6点）。",
    ),
    make_attack_template(
        "enemy_attack_exec_r1", "终末剪枝（半径1）", 1, 1,
        lambda q, r: [12],
        "射程1，半径1圆盘共7格，每格1段12点普通伤害（Boss 半血阶段意图）。",
    ),
]


# ---------------------------------------------------------------------------
# 意图与步骤
# ---------------------------------------------------------------------------

def step(seq, step_type, source="inferred", notes=None, **kwargs):
    data = {
        "seq": seq,
        "step_type": step_type,
        "area_template_id": None,
        "damage_type": None,
        "move_rule": None,
        "amount_formula": None,
        "duration_kind": None,
        "duration_rounds": None,
        "buff_type": None,
        "params_json": None,
        "source": source,
        "notes": notes,
    }
    data.update(kwargs)
    return data


INTENTS = [
    {
        "intent_id": "xun_wei_slash",
        "name": "裂时横斩",
        "icon": "slash",
        "description": "以攻击中心为中心、半径1范围造成5点普通伤害；AI 负责接近与选择攻击中心。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_slash_r1", damage_type="normal"),
        ],
    },
    {
        "intent_id": "xun_wei_guard",
        "name": "收刃架势",
        "icon": "guard",
        "description": "自身获得5点护盾（由意图赋予，非初始护盾）。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "护盾持续/刷新规则待确认。",
        "notes": None,
        "steps": [
            step(1, "gain_shield", amount_formula="5", duration_kind="battle",
                 params_json=j({"stack_mode": "add"}),
                 notes="由 enemyai 的 EnemyAiGainShieldStep 执行；战斗包核心无原生护盾步骤。"),
        ],
    },
    {
        "intent_id": "nu_shou_shot",
        "name": "朔时点射",
        "icon": "bolt",
        "description": "以攻击中心为中心、半径2范围造成4点普通伤害；AI 负责接近与选择攻击中心。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_bolt_r2", damage_type="normal"),
        ],
    },
    {
        "intent_id": "nu_shou_guard",
        "name": "据弩掩护",
        "icon": "guard",
        "description": "自身获得3点护盾。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "护盾持续/刷新规则待确认。",
        "notes": None,
        "steps": [
            step(1, "gain_shield", amount_formula="3", duration_kind="battle",
                 params_json=j({"stack_mode": "add"}),
                 notes="由 enemyai 的 EnemyAiGainShieldStep 执行；战斗包核心无原生护盾步骤。"),
        ],
    },
    {
        "intent_id": "si_ji_pulse",
        "name": "钟鸣脉冲",
        "icon": "pulse",
        "description": "以攻击中心为中心、半径1范围造成8点EMP伤害。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "EMP 对无护盾玩家偏弱，待确认。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_emp_r1", damage_type="emp"),
        ],
    },
    {
        "intent_id": "si_ji_requiem",
        "name": "哀钟长鸣",
        "icon": "requiem",
        "description": "目标已在半径2范围内时，造成内圈6点、外圈3点的范围普通伤害。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试意图；半血阶段解锁。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_slam_r2", damage_type="normal"),
        ],
    },
    {
        "intent_id": "si_ji_bell",
        "name": "沉钟护体",
        "icon": "bell",
        "description": "自身获得10点护盾。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "护盾持续/刷新规则待确认。",
        "notes": None,
        "steps": [
            step(1, "gain_shield", amount_formula="10", duration_kind="battle",
                 params_json=j({"stack_mode": "add"}),
                 notes="由 enemyai 的 EnemyAiGainShieldStep 执行；战斗包核心无原生护盾步骤。"),
        ],
    },
    {
        "intent_id": "jian_gong_crush",
        "name": "碎时重击",
        "icon": "crush",
        "description": "以攻击中心为中心、半径1范围造成9点普通伤害。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_heavy_r1", damage_type="normal"),
        ],
    },
    {
        "intent_id": "jian_gong_rage",
        "name": "催时号令",
        "icon": "rage",
        "description": "自身获得本场战斗攻击伤害+2（由 enemyai 的 EnemyAiSelfBuffStep 执行）。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "自身增益的作用粒度与持续待主创确认。",
        "notes": "半血以下限一次使用；由 enemyai 执行攻击每段 +2。",
        "steps": [
            step(1, "self_buff", source="inferred",
                 buff_type="attack_damage_bonus", amount_formula="2",
                 duration_kind="battle",
                 params_json=j({"applies_to": "attack_damage", "stack_mode": "add"}),
                 notes="由 enemyai 的 EnemyAiSelfBuffStep 执行；增益作用粒度/持续待确认。"),
        ],
    },
    {
        "intent_id": "shou_wang_slam",
        "name": "棺骸震击",
        "icon": "slam",
        "description": "以攻击中心为中心、半径2范围造成内圈6点、外圈3点普通伤害。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试 Boss 意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_slam_r2", damage_type="normal"),
        ],
    },
    {
        "intent_id": "shou_wang_barrage",
        "name": "岁潮连击",
        "icon": "barrage",
        "description": "目标已在半径2范围内时，每格造成2段3点普通伤害（共6点）。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试 Boss 意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_barrage_r2", damage_type="normal"),
        ],
    },
    {
        "intent_id": "shou_wang_guard",
        "name": "枯时护壳",
        "icon": "shell",
        "description": "自身获得15点护盾。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "护盾持续/刷新规则待确认。",
        "notes": None,
        "steps": [
            step(1, "gain_shield", amount_formula="15", duration_kind="battle",
                 params_json=j({"stack_mode": "add"}),
                 notes="由 enemyai 的 EnemyAiGainShieldStep 执行；战斗包核心无原生护盾步骤。"),
        ],
    },
    {
        "intent_id": "shou_wang_execution",
        "name": "终末剪枝",
        "icon": "execution",
        "description": "半血阶段使用：以攻击中心为中心、半径1范围造成12点普通伤害。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试 Boss 意图。",
        "notes": None,
        "steps": [
            step(1, "attack", area_template_id="enemy_attack_exec_r1", damage_type="normal"),
        ],
    },
]


# ---------------------------------------------------------------------------
# 敌人本体
# ---------------------------------------------------------------------------

# enemy_id：4位数字，前2位表示阶段（01=第一阶段），后2位表示编号（当前 0101–0105）。
ENEMIES = [
    {
        "enemy_id": "0101",
        "name": "蚀时巡卫",
        "tier": "normal",
        "max_hp": 28,
        "speed": 6,
        "aggro_distance": 4,
        "move_budget": 3,
        "movement_traits": "",
        "ai_mode": "weighted_random",
        "ai_avoid_immediate_repeat": 1,
        "targeting_rule": "taunt_first_then_nearest",
        "description": "近战基础敌人：靠近目标使攻击中心或范围覆盖，以半径1范围造成5点普通伤害；护盾被打破后会尝试收刃获得护盾。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试敌人：名称、定位与数值均为本会话起草。",
        "notes": "主攻击 5 点普通；护盾意图 5 点。",
    },
    {
        "enemy_id": "0102",
        "name": "截岁弩手",
        "tier": "normal",
        "max_hp": 22,
        "speed": 5,
        "aggro_distance": 5,
        "move_budget": 2,
        "movement_traits": "",
        "ai_mode": "weighted_random",
        "ai_avoid_immediate_repeat": 1,
        "targeting_rule": "taunt_first_then_nearest",
        "description": "远程基础敌人：以射程2、半径2的射击范围覆盖目标；无护盾时偶尔据弩自保。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试敌人：名称、定位与数值均为本会话起草。",
        "notes": "主攻击 4 点普通，半径2；护盾意图 3 点。",
    },
    {
        "enemy_id": "0103",
        "name": "虚时司祭",
        "tier": "elite",
        "max_hp": 58,
        "speed": 4,
        "aggro_distance": 5,
        "move_budget": 2,
        "movement_traits": "",
        "ai_mode": "weighted_random",
        "ai_avoid_immediate_repeat": 1,
        "targeting_rule": "taunt_first_then_nearest",
        "description": "精英施压者：以 EMP 脉冲与范围钟击进攻，残血后解锁哀钟长鸣；护盾被击破后会重新护体。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试敌人：名称、定位与数值均为本会话起草。",
        "notes": "EMP 8 点（对无护盾本体约 4 点）；半血阶段解锁半径2范围钟击；护盾意图 10 点。",
    },
    {
        "enemy_id": "0104",
        "name": "崇时监工",
        "tier": "elite",
        "max_hp": 72,
        "speed": 3,
        "aggro_distance": 4,
        "move_budget": 2,
        "movement_traits": "",
        "ai_mode": "weighted_random",
        "ai_avoid_immediate_repeat": 1,
        "targeting_rule": "taunt_first_then_nearest",
        "description": "精英重装：近身重击；生命降至60%以下时一次催时号令强化后续攻击（自身增益由 enemyai 执行，作用粒度待确认）。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试敌人：自身增益的语义/作用粒度待确认。",
        "notes": "重击 9 点普通；半血前（HP<=60%）限一次攻击伤害+2。",
    },
    {
        "enemy_id": "0105",
        "name": "空棺守望者",
        "tier": "boss",
        "max_hp": 150,
        "speed": 3,
        "aggro_distance": 6,
        "move_budget": 2,
        "movement_traits": "",
        "ai_mode": "weighted_random",
        "ai_avoid_immediate_repeat": 0,
        "targeting_rule": "nearest_hostile",
        "description": "首领：范围震击与多段连击；半血后解锁终末剪枝，护盾被击破后会补盾。",
        "source": "inferred",
        "review_status": "inferred",
        "review_note": "测试 Boss：名称、定位与数值均为本会话起草。",
        "notes": "震击内圈6/外圈3；连击每格2段3；半血后重击12；护盾意图15。",
    },
]


# ---------------------------------------------------------------------------
# AI 选择规则
# ---------------------------------------------------------------------------

def ai_rule(enemy_id, intent_id, priority, weight, condition="always",
            condition_params=None, min_hp_pct=None, max_hp_pct=None,
            cooldown_rounds=0, max_uses_per_battle=None, enabled=1,
            source="inferred", notes=None):
    return {
        "enemy_id": enemy_id,
        "intent_id": intent_id,
        "priority": priority,
        "weight": weight,
        "condition": condition,
        "condition_params_json": j(condition_params) if condition_params is not None else None,
        "min_hp_pct": min_hp_pct,
        "max_hp_pct": max_hp_pct,
        "cooldown_rounds": cooldown_rounds,
        "max_uses_per_battle": max_uses_per_battle,
        "enabled": enabled,
        "source": source,
        "notes": notes,
    }


AI_RULES = [
    # 蚀时巡卫
    ai_rule("0101", "xun_wei_slash", priority=10, weight=3),
    ai_rule("0101", "xun_wei_guard", priority=5, weight=1,
            condition="self_shield_at_most", condition_params={"value": 0},
            cooldown_rounds=2,
            notes="无护盾时才会考虑补盾。"),
    # 截岁弩手
    ai_rule("0102", "nu_shou_shot", priority=10, weight=3),
    ai_rule("0102", "nu_shou_guard", priority=5, weight=1,
            condition="self_shield_at_most", condition_params={"value": 0},
            cooldown_rounds=3,
            notes="无护盾时才会考虑补盾。"),
    # 虚时司祭
    ai_rule("0103", "si_ji_pulse", priority=10, weight=3),
    ai_rule("0103", "si_ji_requiem", priority=9, weight=2,
            condition="target_in_attack_region",
            max_hp_pct=50, cooldown_rounds=1,
            notes="半血阶段；目标需已在半径2攻击范围内。"),
    ai_rule("0103", "si_ji_bell", priority=5, weight=1,
            condition="self_shield_at_most", condition_params={"value": 0},
            cooldown_rounds=2),
    # 崇时监工
    ai_rule("0104", "jian_gong_crush", priority=10, weight=3),
    ai_rule("0104", "jian_gong_rage", priority=5, weight=1,
            max_hp_pct=60, max_uses_per_battle=1,
            notes="HP<=60% 时限一次；增益由 enemyai 的 EnemyAiSelfBuffStep 执行，作用粒度待确认。"),
    # 空棺守望者
    ai_rule("0105", "shou_wang_slam", priority=10, weight=2),
    ai_rule("0105", "shou_wang_barrage", priority=9, weight=2,
            condition="target_in_attack_region", cooldown_rounds=2,
            notes="目标需已在半径2攻击范围内。"),
    ai_rule("0105", "shou_wang_guard", priority=5, weight=1,
            condition="self_shield_at_most", condition_params={"value": 0},
            cooldown_rounds=2),
    ai_rule("0105", "shou_wang_execution", priority=9, weight=3,
            max_hp_pct=50, cooldown_rounds=1,
            notes="半血阶段解锁。"),
]


# ---------------------------------------------------------------------------
# 规则说明 / 待补事项
# ---------------------------------------------------------------------------

MECHANICS = [
    {
        "mechanic_id": "enemy_speed_order",
        "name": "敌方行动顺序",
        "summary": "敌方阶段按速度从高到低执行锁定意图；同速按单位 ID 升序。",
        "details": "speed 是敌人本体字段；每个存活敌人每回合只锁定一个 EnemyIntent，并按步骤声明顺序完整执行。同速按单位 ID 升序是当前战斗包实现默认，仍待主创确认。",
        "source": "rule",
        "notes": "战斗会话_规则口径确认 v0.1 §2.1；主控_决策记录 二。",
    },
    {
        "mechanic_id": "intent_lock_timing",
        "name": "意图锁定时机",
        "summary": "玩家回合开始、抽5张后，规划器为每个存活敌人锁定意图；敌方阶段按顺序执行。",
        "details": "锁定后引擎不会因玩家之后的移动或站位变化重新规划；玩家通过移动躲避已锁定的区域。锁定时机当前是战斗包实现默认，仍待确认。",
        "source": "rule",
        "notes": "战斗会话_规则口径确认 v0.1 第3节第1项。",
    },
    {
        "mechanic_id": "intent_steps_native",
        "name": "意图步骤的引擎支持",
        "summary": "战斗包核心原生支持移动/攻击；enemyai 包补充中心攻击、护盾、自身增益步骤。移动由 AI 规划器生成，不写在意图数据中。",
        "details": "EnemyIntent 由名称与有序 IEnemyIntentStep 列表组成。EnemyMoveStep(destinationCellId) 用于移动；enemyai 的 EnemyAiAttackStep 在指定攻击中心与朝向下放置区域（并公开 Region/CenterCellId/DamageType/RotationSteps 供 UI 预览）；EnemyAiGainShieldStep / EnemyAiSelfBuffStep 执行自身效果。当前数据中的意图步骤只有 attack、gain_shield、self_buff，不含 move。",
        "source": "inferred",
        "notes": "战斗包 EnemyIntent.cs / EnemyPhaseExecutor.cs；enemyai 包 Runtime/Planning、Runtime/Steps。",
    },
    {
        "mechanic_id": "enemy_attack_region",
        "name": "敌方攻击区域",
        "summary": "攻击模板有射程（range）、攻击中心（attack_center）与逐格数值；AI 在射程内枚举中心格并把模板旋转 6 朝向，放置于所选中心。",
        "details": "射程=敌人到攻击中心的六边形距离上限；攻击中心=模板内指定的中心格（通常(0,0)），运行时先把模板归一化为以该格为(0,0)。AI 枚举 6 个朝向与射程内中心格，任一放置覆盖主要目标即“攻击范围覆盖”；攻击中心格=目标格即“攻击中心覆盖”。中心选择沿用玩家行动中心规则（可战斗、同平面、距离≤射程、攻击视线遮挡）；区域放置沿用模板 obstacle_filter，以所选中心为过滤起点。逐格数值按顺序逐段结算，数值向下取整、非正数不结算；同一步骤所有数值共用一个 damage_type。",
        "source": "rule",
        "notes": "主创 2026-12-18 确认射程/攻击中心/6朝向语义与“攻击区域遮挡以攻击中心为起点”；中心选择的攻击视线遮挡仍沿用行动规则（推补）。",
    },
    {
        "mechanic_id": "enemy_shield_policy",
        "name": "敌人护盾来源与刷新",
        "summary": "敌人本体不含初始护盾；若无特殊增益，护盾每回合刷新到意图累计赋予的护盾值（主创 2026-12-18 追加确认）。",
        "details": "运行时以 shield=0 初始化敌人；enemyai 的 EnemyAiGainShieldStep 把获得的护盾同时累加到 Shield 与 ShieldRefreshValue。规划器在首次调用时注册 TurnStarted/Battle 触发器：每个玩家回合开始，把所有已识别敌人的 Shield 设为 ShieldRefreshValue（未获得过则为 0）。特殊增益修改/取消刷新的规则尚未建模。",
        "source": "rule",
        "notes": "主创答复：本体无初始护盾、护盾仅由意图赋予；追加：若无特殊增益，护盾每回合刷新。",
    },
    {
        "mechanic_id": "enemy_movement_policy",
        "name": "敌人移动与移动力",
        "summary": "敌人移动由 enemyai 规划器按仇恨距离、攻击覆盖与 move_budget 生成；引擎只执行移动步骤。",
        "details": "enemyai 用 ReachabilityQuery/PathfindingQuery 寻最短可达路径并遵守 move_budget（按路径费用，主创确认）；BattleTraversalRules 会合并敌人自身的移动词条（幽灵等）。战斗包引擎的 EnemyMoveStep 只接收目的格，且不强制 move_budget；生成带词条的敌人由 enemyai 的 EnemyAiSpawner 使用 AddUnit 注入。",
        "source": "rule",
        "notes": "战斗包 v0.1.0 代码 + enemyai 包实现。",
    },
    {
        "mechanic_id": "enemy_ai_positioning",
        "name": "敌人站位与移动决策",
        "summary": "玩家在仇恨距离外完全待机；进入后先选意图，再按“攻击范围覆盖/攻击中心覆盖”决定移动与攻击。",
        "details": "1) 仇恨：按敌人到主角的六边形距离≤aggro_distance 判定；范围外不规划任何意图（包括自身增益/护盾），完全待机。2) 目标：进入仇恨后按 targeting_rule 选主要目标；覆盖/中心判定与移动都针对主要目标。3) 仅自身意图（无 attack 步骤）：不移动，原地执行。4) 攻击意图（所有 attack 步骤均须有覆盖放置）、当前位置存在覆盖目标的放置：若所有攻击步骤的中心也能覆盖目标→原地攻击（中心=目标）；否则求“中心可覆盖目标”的最短可达格，若所需移动预算小于 move_budget→移动到该格再攻击（中心=目标）；否则原地攻击（选择受击伤害最大的覆盖放置）。5) 攻击意图、当前位置不存在覆盖：若存在使中心覆盖目标的可达格且所需预算小于 move_budget→移动后执行攻击（中心=目标）；若所需预算恰等于 move_budget→只移动不攻击；否则只移动，在可达格中取距目标最近者，靠近并在没有更优位置时原地待机。6) 攻击落点：中心可覆盖目标时优先中心=目标；否则优先目标所在格伤害总和最大的放置，并列取中心离目标更近者，再按朝向/中心格稳定排序。",
        "source": "inferred",
        "notes": "主创 2026-12-18 描述 + 本会话落地约定（剩余预算则移动后攻击、射程/中心/朝向、受击伤害最大）。",
    },
    {
        "mechanic_id": "ai_selection",
        "name": "AI 选择算法",
        "summary": "数据驱动意图池：条件 + 权重/优先级 + 冷却 + HP 阶段 + 每场次数上限。",
        "details": "锁定意图时从 enabled=1 的规则中评估：自身 HP 百分比在 [min_hp_pct, max_hp_pct] 内（闭区间）、冷却满足、未超过 max_uses_per_battle、condition 成立。通过者为候选；若启用 ai_avoid_immediate_repeat，则在还有其他候选时排除与上一意图相同的候选。weighted_random 按 weight 加权随机；priority 取 priority 最大（并列取 rule_id 最小）；sequence 按 priority 降序轮转。若无候选，则先忽略避免重复再选；仍无则锁定空意图（不行动）。冷却 N 轮：本轮使用后，接下来 N 个整轮不可再次选择。condition 在规划时按当前棋盘与主要目标评估；target_in_attack_region/outside 使用该意图攻击步骤的覆盖判定。",
        "source": "inferred",
        "notes": "已在 enemyai 包的规划器实现；选择细节为本库约定，待主创确认。",
    },
    {
        "mechanic_id": "targeting_policy",
        "name": "主要目标选择",
        "summary": "targeting_rule 决定主要目标（影响移动与条件判定）；攻击区域本身仍命中范围内所有敌对单位。",
        "details": "nearest_hostile：最近的存活玩家阵营单位；taunt_first_then_nearest：若存在带嘲讽状态的玩家阵营单位，先在其中取最近，否则取最近；lowest_hp：当前 HP 最低；player_only：只选主角。嘲讽范围写在卡牌里（卡牌库 status_definitions.taunt.rules_json.radius_hex，当前先按 1 的推补值）；enemyai 新增可选 IEnemyTauntRangeProvider，宿主注入后按“敌人到嘲讽单位距离≤半径”过滤，未注入时退化为任意 taunt 单位都优先。",
        "source": "inferred",
        "notes": "嘲讽半径以卡牌为准（主创确认）；aggro 距离按主角判定（主创确认）；卡牌→enemyai 的半径注入尚未接线。",
    },
    {
        "mechanic_id": "engine_mapping",
        "name": "敌人库到战斗包的映射",
        "summary": "本体→AddUnit/AddEnemy；意图→EnemyIntent；攻击→EnemyAiAttackStep（指定中心与朝向）；护盾/增益→EnemyAiGainShieldStep / EnemyAiSelfBuffStep；移动由规划器生成 EnemyMoveStep。",
        "details": "enemyai 包新增 Unfreeze.Eternity.EnemyAI 运行时程序集：EnemyAiPlanner 实现 IEnemyIntentPlanner，EnemyAiSpawner 用 AddUnit 生成敌人（shield=0）并调用 BindEnemy 建立 unitId→enemy_id 映射；未绑定时按唯一 name 回退。规则冷却、使用次数、上一意图、攻击增益与护盾刷新值保存在规划器的引擎级运行时状态中；规划器首次调用时注册回合开始护盾刷新触发器。BattleUnit 仍没有原生定义 ID；数据从 test.db 通过生成脚本生成 C# 测试内容，运行时 SQLite 读取尚未实现。",
        "source": "rule",
        "notes": "enemyai 包（新）+ 战斗包 v0.1.0 代码；详细待办见 open_items。",
    },
]


OPEN_ITEMS = [
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "enemies.max_hp / attack template values",
        "issue": "主角 HP 与每回合预期承伤未定义；测试敌人的 HP、攻击数值、仇恨距离与射程均为占位。",
        "current_value": "普通 22–28 HP、aggro 4–5；精英 58–72 HP、aggro 4–5；Boss 150 HP、aggro 6；射程 1–2；单段 3–12（含多段）。",
        "how_to_fill": "确认主角 HP、单回合承伤上限与各档敌人基准后，修改 enemies.max_hp / aggro_distance、各 enemy_attack_templates.range 与 cells_json 的 values；重跑 validate_test_db.py，并重新生成 enemyai 内容。",
        "priority": "high",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "gain_shield.duration_kind / params_json",
        "issue": "护盾刷新方式已由主创确认：若无特殊增益，每回合刷新；刷新基准为意图累计赋予的护盾值（敌人本体仍无初始护盾）。",
        "current_value": "EnemyAiGainShieldStep 把获得的护盾累加到 Shield 与 ShieldRefreshValue；enemyai 在每个玩家回合开始（TurnStarted）把存活敌人的 Shield 刷回 ShieldRefreshValue；未获得过则 0。特殊增益例外尚未建模。",
        "how_to_fill": "已按确认实现；若后续定义“特殊增益”修改刷新，再扩展 EnemyBuffType/刷新规则。",
        "priority": "high",
        "status": "resolved",
    },
    {
        "target_type": "intent",
        "target_id": "jian_gong_rage",
        "field_name": "self_buff",
        "issue": "自身增益的具体增益类型、数值、叠加、持续与作用粒度需确认；当前已按“每段敌方攻击伤害加成”实现占位。",
        "current_value": "attack_damage_bonus +2，duration_kind=battle，max_uses_per_battle=1；enemyai 的 EnemyAiSelfBuffStep 将其累加为攻击每段 +2。",
        "how_to_fill": "确认增益作用粒度（每段/每次攻击）、叠加与持续；修改意图步骤与 enemyai 的 EnemyAiSelfBuffStep / EnemyAiAttackStep；若不需要该行为，可删除本意图与对应 AI 规则。",
        "priority": "high",
    },
    {
        "target_type": "engine_gap",
        "target_id": None,
        "field_name": "BattleUnit definition id / planner state",
        "issue": "BattleUnit 没有敌人定义 ID，规划器无法仅从引擎单位知道读取哪条敌人数据，也无法恢复冷却/次数。",
        "current_value": "enemyai 包通过 BindEnemy / EnemyAiSpawner 维护 unitId→enemy_id 映射，并在规划器内按引擎保存规则冷却、次数、上一意图与增益；未绑定时按唯一 name 回退。",
        "how_to_fill": "已由 enemyai 解决；若希望战斗核心原生支持，可给 BattleUnit 增加定义 ID/元数据，并在持久化/回放中保存。",
        "priority": "high",
        "status": "resolved",
    },
    {
        "target_type": "engine_gap",
        "target_id": None,
        "field_name": "non-damage intent steps",
        "issue": "战斗包 v0.1.0 没有 gain_shield / self_buff 的 IEnemyIntentStep 实现。",
        "current_value": "enemyai 包已提供 EnemyAiAttackStep、EnemyAiGainShieldStep、EnemyAiSelfBuffStep 自定义步骤。",
        "how_to_fill": "已由 enemyai 解决；若需护盾持续时间或更复杂增益，再扩展步骤/引擎。",
        "priority": "high",
        "status": "resolved",
    },
    {
        "target_type": "engine_gap",
        "target_id": None,
        "field_name": "enemy movement traits / move budget",
        "issue": "EnemyMoveStep 与 ExecuteEnemyMove 不传移动词条、不检查 move_budget；AddEnemy 不接收 traits。",
        "current_value": "enemyai 规划器用 ReachabilityQuery 遵守 move_budget；EnemyAiSpawner 用 AddUnit 注入 MovementTraits；BattleTraversalRules 会合并单位自身词条。",
        "how_to_fill": "已由 enemyai 解决；若要求引擎自身强制 move_budget，再在战斗核心增加移动力上限。",
        "priority": "medium",
        "status": "resolved",
    },
    {
        "target_type": "engine_gap",
        "target_id": None,
        "field_name": "attack anchor / direction",
        "issue": "EnemyAttackStep 只能以敌人当前格为锚点；RegionDefinition 不支持旋转/按目标瞄准，无法表达定向远程攻击。",
        "current_value": "enemyai 的 EnemyAiAttackStep 可指定攻击中心与 6 朝向；攻击模板新增 range 与 attack_center。",
        "how_to_fill": "已由 enemyai 解决；示例模板仍为对称 disk，若需锥形/线形等定向范围，改模板 cells_json 并验证生成内容。",
        "priority": "medium",
        "status": "resolved",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "targeting_rule / taunt",
        "issue": "嘲讽范围写在卡牌里（卡牌库 status_definitions.taunt.rules_json.radius_hex 与布置诱饵参数）；该半径接入 enemyai 的运行时链路尚未完成。",
        "current_value": "enemyai 实现 nearest_hostile / taunt_first_then_nearest / lowest_hp / player_only；新增可选 IEnemyTauntRangeProvider，宿主可注入卡牌半径；未注入时退化为任意 taunt 状态单位都优先。",
        "how_to_fill": "由卡牌/宿主实现 IEnemyTauntRangeProvider（从卡牌状态数据读取 radius_hex），并调用 new EnemyAiPlanner(catalog, provider)；敌人库不新增嘲讽半径字段。",
        "priority": "medium",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "ai selection details",
        "issue": "权重随机/冷却/阶段/回退/序列等选择细节需确认；已按 mechanics.ai_selection 实现。",
        "current_value": "enemyai 的 EnemyAiPlanner 已实现加权随机（引擎 IRandomSource）、priority、sequence、冷却、HP 阶段、每场次数、避免连续重复与回退。",
        "how_to_fill": "主创确认后调整实现与 mechanics；修改时重新生成测试内容并跑 EnemyAi.Tests。",
        "priority": "medium",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "sample enemy roster",
        "issue": "测试敌人名称、定位、数量、数值均为本会话起草，不是正式敌人设计。",
        "current_value": "5 个测试敌人：2 普通、2 精英、1 Boss；enemy_id 为 0101–0105。",
        "how_to_fill": "确认或替换 enemies/enemy_intents/enemy_ai_rules；enemy_id 按“前2位阶段+后2位编号”的4位数字继续扩充。",
        "priority": "medium",
    },
    {
        "target_type": "attack_template",
        "target_id": "enemy_attack_emp_r1",
        "field_name": "damage_type / values",
        "issue": "EMP 对无护盾玩家结算 ×0.5；当前玩家首期无护盾，EMP 攻击偏弱，是否需要 EMP 敌人待确认。",
        "current_value": "8 点 EMP（对无护盾本体约 4 点）。",
        "how_to_fill": "如不需要 EMP，改为 normal 或删除相关意图；如保留，确认玩家护盾上线时间与 EMP 敌人定位。",
        "priority": "medium",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "initial shield on spawn",
        "issue": "敌人本体不含初始护盾，但战斗包 AddEnemy 需要 shield 参数。",
        "current_value": "enemyai 的 EnemyAiSpawner 使用 AddUnit 生成敌人并固定传 shield=0。",
        "how_to_fill": "已由 enemyai 解决；无需数据修改。",
        "priority": "low",
        "status": "resolved",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "range/center line-of-sight & obstacle origin",
        "issue": "攻击区域遮挡起点已确认=攻击中心；敌人到攻击中心的“攻击视线遮挡”是否同样要求尚未单独确认（当前按玩家行动中心规则实现）。",
        "current_value": "区域按模板 obstacle_filter、以攻击中心为过滤起点（主创确认）；中心仍需可战斗、同平面、距离≤range，并额外检查敌人→中心的攻击视线遮挡（沿用行动规则，推补）。",
        "how_to_fill": "主创确认中心是否也要攻击视线遮挡；若不需要，移除 EnemyAiAttackPlacement.IsCenterSelectable 中的 HasLineOfAttack 检查。",
        "priority": "medium",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "move_budget: path cost vs step count",
        "issue": "move_budget 计算口径已由主创确认：按路径费用。",
        "current_value": "enemyai 使用 ReachabilityQuery 的路径费用作为 move_budget 预算。",
        "how_to_fill": "已确认，无需修改。",
        "priority": "low",
        "status": "resolved",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "multi-attack-step intents & move steps",
        "issue": "多攻击步骤语义已确认：每个攻击步骤都必须可覆盖；旧 move 步骤/move_rule 字段是否彻底废弃未确认。",
        "current_value": "enemyai 对多攻击步骤要求全部步骤可覆盖/可中心覆盖；当前数据无 move 步骤，移动由规划器生成，schema 保留旧字段。",
        "how_to_fill": "多攻击步骤已确认；若确认废弃旧 move 步骤/字段，可移除 schema 的 move 类型与 move_rule 及对应 lookup。",
        "priority": "low",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "DB -> enemyai content pipeline",
        "issue": "运行时尚未直接读取 test.db；目前通过生成脚本把 test.db 转为 C# 静态测试内容。",
        "current_value": "敌人库/tools/generate_enemy_ai_content.py 生成 EnemyAiTestContent.g.cs。",
        "how_to_fill": "若需运行时 SQLite 加载，需为 Unity 运行时引入 SQLite 封装与原生库，或改为导出 JSON 并在运行时加载。",
        "priority": "low",
    },
    {
        "target_type": "global",
        "target_id": None,
        "field_name": "shield refresh special buffs",
        "issue": "主创确认“若无特殊增益，护盾每回合刷新”；特殊增益修改或取消护盾刷新的具体规则与实现尚未定义。",
        "current_value": "enemyai 当前只有 attack_damage_bonus / speed_bonus 两种 buff；护盾默认每玩家回合刷新到意图累计的 ShieldRefreshValue。",
        "how_to_fill": "定义特殊增益（例如不刷新、额外护盾、刷新上限）的数据字段与 buff_type，并扩展 EnemyAiRuntime/步骤实现。",
        "priority": "low",
    },
]


# ---------------------------------------------------------------------------
# 校验
# ---------------------------------------------------------------------------

def validate_data():
    lookup_domains = {}
    for domain, code, _label, _desc in LOOKUPS:
        lookup_domains.setdefault(domain, set()).add(code)

    def require(domain, code, label):
        assert code in lookup_domains.get(domain, set()), (
            f"{label}: lookup 缺少 {domain}.{code}"
        )

    template_ids = {t["template_id"] for t in ATTACK_TEMPLATES}
    assert len(template_ids) == len(ATTACK_TEMPLATES)
    for t in ATTACK_TEMPLATES:
        require("area_shape", t["shape"], f"template {t['template_id']}")
        require("region_anchor", t["anchor"], f"template {t['template_id']}")
        require("obstacle_filter", t["obstacle_filter"], f"template {t['template_id']}")
        require("source", t["source"], f"template {t['template_id']}")
        require("review_status", t["review_status"], f"template {t['template_id']}")
        assert isinstance(t["range"], int) and t["range"] >= 0, (t["template_id"], "range")
        center = json.loads(t["attack_center"])
        assert isinstance(center, dict) and set(center.keys()) == {"q", "r"}, (
            t["template_id"], "attack_center 字段")
        assert isinstance(center["q"], int) and isinstance(center["r"], int), (
            t["template_id"], "attack_center 类型")
        cells = json.loads(t["cells_json"])
        assert isinstance(cells, list) and cells, t
        seen = set()
        for cell in cells:
            assert set(cell.keys()) == {"q", "r", "values"}, (t["template_id"], cell)
            assert isinstance(cell["q"], int) and isinstance(cell["r"], int)
            key = (cell["q"], cell["r"])
            assert key not in seen, (t["template_id"], "重复格", key)
            seen.add(key)
            assert cell["q"] == 0 and cell["r"] == 0 or hex_distance(cell["q"], cell["r"]) <= t["radius"]
            assert isinstance(cell["values"], list) and cell["values"], (t["template_id"], key)
            for v in cell["values"]:
                assert isinstance(v, (int, float)) and v > 0, (t["template_id"], key, v)
        assert (center["q"], center["r"]) in seen, (
            t["template_id"], "attack_center 不在 cells_json 中", center)
        # 验证 disk 半径与格数一致（用于本批模板）
        assert len(cells) == len(hex_disk(t["radius"])), (
            t["template_id"], len(cells), len(hex_disk(t["radius"]))
        )

    enemy_ids = {e["enemy_id"] for e in ENEMIES}
    assert len(enemy_ids) == len(ENEMIES)
    assert len({e["name"] for e in ENEMIES}) == len(ENEMIES)
    for e in ENEMIES:
        assert re.fullmatch(r"\d{4}", e["enemy_id"]), (
            e["enemy_id"], "enemy_id 必须是4位数字（前2位阶段+后2位编号，如 0101）")
        require("tier", e["tier"], f"enemy {e['enemy_id']}")
        require("ai_mode", e["ai_mode"], f"enemy {e['enemy_id']}")
        require("targeting_rule", e["targeting_rule"], f"enemy {e['enemy_id']}")
        require("source", e["source"], f"enemy {e['enemy_id']}")
        require("review_status", e["review_status"], f"enemy {e['enemy_id']}")
        assert isinstance(e["aggro_distance"], int) and e["aggro_distance"] >= 0, (
            e["enemy_id"], "aggro_distance")
        traits = [x.strip() for x in e["movement_traits"].split(",") if x.strip()]
        for trait in traits:
            require("movement_trait", trait, f"enemy {e['enemy_id']}")

    intent_ids = {i["intent_id"] for i in INTENTS}
    assert len(intent_ids) == len(INTENTS)
    for i in INTENTS:
        require("source", i["source"], f"intent {i['intent_id']}")
        require("review_status", i["review_status"], f"intent {i['intent_id']}")
        seqs = [s["seq"] for s in i["steps"]]
        assert seqs == list(range(1, len(seqs) + 1)), (i["intent_id"], seqs)
        assert len(seqs) >= 1, i["intent_id"]
        for s in i["steps"]:
            require("step_type", s["step_type"], f"step {i['intent_id']}#{s['seq']}")
            require("source", s["source"], f"step {i['intent_id']}#{s['seq']}")
            if s["step_type"] == "attack":
                assert s["area_template_id"] in template_ids, (i["intent_id"], s)
                require("damage_type", s["damage_type"], f"step {i['intent_id']}#{s['seq']}")
            elif s["step_type"] == "move":
                require("move_rule", s["move_rule"], f"step {i['intent_id']}#{s['seq']}")
            else:
                assert s["duration_kind"] is not None
                require("duration_kind", s["duration_kind"], f"step {i['intent_id']}#{s['seq']}")
                if s["step_type"] == "self_buff":
                    require("buff_type", s["buff_type"], f"step {i['intent_id']}#{s['seq']}")
            if s["params_json"] is not None:
                assert isinstance(json.loads(s["params_json"]), dict)

    assert len(AI_RULES) > 0
    for r in AI_RULES:
        assert r["enemy_id"] in enemy_ids, r
        assert r["intent_id"] in intent_ids, r
        require("ai_condition", r["condition"], f"rule {r['enemy_id']}/{r['intent_id']}")
        require("source", r["source"], f"rule {r['enemy_id']}/{r['intent_id']}")
        if r["condition_params_json"] is not None:
            assert isinstance(json.loads(r["condition_params_json"]), dict)
        if r["min_hp_pct"] is not None and r["max_hp_pct"] is not None:
            assert r["min_hp_pct"] <= r["max_hp_pct"]

    for e in ENEMIES:
        rules = [r for r in AI_RULES if r["enemy_id"] == e["enemy_id"] and r["enabled"] == 1]
        assert rules, f"敌人 {e['enemy_id']} 没有启用的 AI 规则"
        attack_intents = {
            i["intent_id"] for i in INTENTS
            if any(s["step_type"] == "attack" for s in i["steps"])
        }
        assert any(r["intent_id"] in attack_intents for r in rules), (
            f"敌人 {e['enemy_id']} 没有任何可攻击的意图"
        )

    for m in MECHANICS:
        require("source", m["source"], f"mechanic {m['mechanic_id']}")
    for o in OPEN_ITEMS:
        require("open_item_target_type", o["target_type"], f"open_item {o['issue']}")
        require("open_item_priority", o["priority"], f"open_item {o['issue']}")
        require("open_item_status", o.get("status", "open"), f"open_item {o['issue']}")

    print(f"OK: enemies={len(ENEMIES)}, intents={len(INTENTS)}, "
          f"steps={sum(len(i['steps']) for i in INTENTS)}, "
          f"ai_rules={len(AI_RULES)}, attack_templates={len(ATTACK_TEMPLATES)}, "
          f"mechanics={len(MECHANICS)}, open_items={len(OPEN_ITEMS)}")


# ---------------------------------------------------------------------------
# 建库
# ---------------------------------------------------------------------------

def fmt_and_insert(conn, table, columns, rows):
    placeholders = ",".join("?" for _ in columns)
    sql = f"INSERT INTO {table} ({','.join(columns)}) VALUES ({placeholders})"
    conn.executemany(sql, rows)


def build(output: pathlib.Path, force: bool):
    if output.exists():
        if not force:
            raise SystemExit(f"目标已存在：{output}\n若确认要重建（会丢失手工修改），加 --force。")
        output.unlink()

    validate_data()

    conn = sqlite3.connect(str(output))
    conn.execute("PRAGMA foreign_keys = ON;")
    conn.executescript(SCHEMA_PATH.read_text(encoding="utf-8"))

    fmt_and_insert(
        conn, "lookup_values", ["domain", "code", "label_zh", "description"], LOOKUPS
    )

    fmt_and_insert(
        conn, "enemy_attack_templates",
        ["template_id", "name", "shape", "radius", "range", "attack_center",
         "cells_json", "anchor",
         "obstacle_filter", "content_version", "description", "source",
         "review_status", "notes"],
        [(t["template_id"], t["name"], t["shape"], t["radius"], t["range"],
          t["attack_center"], t["cells_json"],
          t["anchor"], t["obstacle_filter"], t["content_version"], t["description"],
          t["source"], t["review_status"], t["notes"]) for t in ATTACK_TEMPLATES],
    )

    fmt_and_insert(
        conn, "enemies",
        ["enemy_id", "name", "tier", "max_hp", "speed", "aggro_distance", "move_budget",
         "movement_traits", "ai_mode", "ai_avoid_immediate_repeat", "targeting_rule",
         "description", "source", "review_status", "review_note", "notes"],
        [(e["enemy_id"], e["name"], e["tier"], e["max_hp"], e["speed"],
          e["aggro_distance"], e["move_budget"], e["movement_traits"], e["ai_mode"],
          e["ai_avoid_immediate_repeat"], e["targeting_rule"], e["description"],
          e["source"], e["review_status"], e["review_note"], e["notes"])
         for e in ENEMIES],
    )

    fmt_and_insert(
        conn, "enemy_intents",
        ["intent_id", "name", "icon", "description", "source", "review_status",
         "review_note", "notes"],
        [(i["intent_id"], i["name"], i["icon"], i["description"], i["source"],
          i["review_status"], i["review_note"], i["notes"]) for i in INTENTS],
    )

    step_rows = []
    for i in INTENTS:
        for s in i["steps"]:
            step_rows.append((
                i["intent_id"], s["seq"], s["step_type"], s["area_template_id"],
                s["damage_type"], s["move_rule"], s["amount_formula"],
                s["duration_kind"], s["duration_rounds"], s["buff_type"],
                s["params_json"], s["source"], s["notes"],
            ))
    fmt_and_insert(
        conn, "enemy_intent_steps",
        ["intent_id", "seq", "step_type", "area_template_id", "damage_type",
         "move_rule", "amount_formula", "duration_kind", "duration_rounds",
         "buff_type", "params_json", "source", "notes"],
        step_rows,
    )

    fmt_and_insert(
        conn, "enemy_ai_rules",
        ["enemy_id", "intent_id", "priority", "weight", "condition",
         "condition_params_json", "min_hp_pct", "max_hp_pct", "cooldown_rounds",
         "max_uses_per_battle", "enabled", "source", "notes"],
        [(r["enemy_id"], r["intent_id"], r["priority"], r["weight"], r["condition"],
          r["condition_params_json"], r["min_hp_pct"], r["max_hp_pct"],
          r["cooldown_rounds"], r["max_uses_per_battle"], r["enabled"],
          r["source"], r["notes"]) for r in AI_RULES],
    )

    fmt_and_insert(
        conn, "mechanics",
        ["mechanic_id", "name", "summary", "details", "source", "notes"],
        [(m["mechanic_id"], m["name"], m["summary"], m["details"], m["source"],
          m["notes"]) for m in MECHANICS],
    )

    fmt_and_insert(
        conn, "open_items",
        ["target_type", "target_id", "field_name", "issue", "current_value",
         "how_to_fill", "priority", "status"],
        [(o["target_type"], o["target_id"], o["field_name"], o["issue"],
          o["current_value"], o["how_to_fill"], o["priority"],
          o.get("status", "open")) for o in OPEN_ITEMS],
    )

    now = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    fmt_and_insert(
        conn, "schema_meta", ["key", "value"],
        [
            ("schema_version", "0.2"),
            ("built_at", now),
            ("source_rule_doc",
             "AI交流区/主控_决策记录.md; AI交流区/00_项目基本设定总览_v0.2.md; "
             "AI交流区/战斗会话_规则口径确认_v0.1_20261218.md; "
             "AI交流区/地图会话_区域系统交付_v0.3_20261218.md"),
            ("source_engine",
             "Packages/com.unfreeze.eternity.battle/Runtime/Core/"
             "BattleUnit.cs, EnemyIntent.cs, BattleEngine.cs, EnemyPhaseExecutor.cs; "
             "Packages/com.unfreeze.eternity.map/Runtime/Core/Regions/*"),
            ("source_priority", "主创最新答复 > 主控_决策记录 > 总览 v0.2 > 专项口径 > 旧稿"),
            ("creator_decisions",
             "独立 SQLite 敌人库；由本会话起草测试敌人；表范围=意图/AI规则/攻击模板；"
             "AI=数据驱动意图池+条件/权重/冷却/阶段；数值=建议占位基线；"
             "敌人本体无初始护盾，护盾仅由意图赋予；首期行为=移动/攻击/自身增益/护盾刷新"),
            ("creator_decisions_extension_20261218",
             "追加确认：新增仇恨距离（按主角六边形距离判定，范围外完全待机）；"
             "攻击模板增加射程与攻击中心；AI 枚举射程内中心格并旋转 6 朝向；"
             "攻击范围覆盖且有余量时移动使攻击中心覆盖目标后执行攻击；"
             "攻击落点优先玩家受击伤害最大；执行端实现中心攻击、护盾、自身增益。"),
            ("creator_decisions_extension2_20261218",
             "追加确认：若无特殊增益，护盾每回合刷新；攻击区域遮挡以攻击中心为起点；"
             "move_budget 按路径费用；多攻击步骤意图要求每个攻击步骤都可覆盖；"
             "嘲讽范围写在卡牌里（不写入敌人库）。"),
            ("enemy_id_rule",
             "enemy_id 为4位数字：前2位表示阶段（01=第一阶段），后2位表示编号（从01开始）；"
             "当前测试敌人为 0101–0105。"),
            ("data_status", "测试数据全部为起草/推补，待主创确认；见 open_items。"),
        ],
    )

    conn.commit()

    integrity = conn.execute("PRAGMA integrity_check").fetchall()
    assert integrity == [("ok",)], integrity
    fk = conn.execute("PRAGMA foreign_key_check").fetchall()
    assert not fk, f"外键错误: {fk}"

    tables = ["enemies", "enemy_intents", "enemy_intent_steps", "enemy_ai_rules",
              "enemy_attack_templates", "mechanics", "open_items", "lookup_values"]
    counts = {t: conn.execute(f"SELECT COUNT(*) FROM {t}").fetchone()[0] for t in tables}
    tier_counts = dict(conn.execute(
        "SELECT tier, COUNT(*) FROM enemies GROUP BY tier").fetchall())
    status_counts = dict(conn.execute(
        "SELECT review_status, COUNT(*) FROM enemies GROUP BY review_status").fetchall())

    report_lines = [
        "Unfreeze the Eternity — 敌人库 test.db 构建报告",
        f"构建时间: {now}",
        f"目标: {output}",
        "",
        "== 行数统计 ==",
    ]
    for k, v in counts.items():
        report_lines.append(f"  {k}: {v}")
    report_lines += ["", "== enemies.tier =="]
    for k in ("normal", "elite", "boss", "summon", "test"):
        report_lines.append(f"  {k}: {tier_counts.get(k, 0)}")
    report_lines += ["", "== enemies.review_status =="]
    for k in ("complete", "inferred", "pending"):
        report_lines.append(f"  {k}: {status_counts.get(k, 0)}")
    report_lines += [
        "",
        "== integrity_check ==", "  ok",
        "== foreign_key_check ==", "  ok",
    ]
    report_text = "\n".join(report_lines) + "\n"

    conn.close()
    return report_text


def main():
    parser = argparse.ArgumentParser(description="构建 Unfreeze the Eternity 敌人测试库（SQLite）")
    parser.add_argument("--output", default=str(DB_DIR / "test.db"), help="输出数据库路径")
    parser.add_argument("--force", action="store_true", help="覆盖已存在的目标库")
    parser.add_argument("--report", default=None, help="把构建报告写入该 UTF-8 文本文件")
    args = parser.parse_args()

    output = pathlib.Path(args.output)
    if not output.is_absolute():
        output = (pathlib.Path.cwd() / output).resolve()
    report = build(output, args.force)
    if args.report:
        report_path = pathlib.Path(args.report)
        if not report_path.is_absolute():
            report_path = (pathlib.Path.cwd() / report_path).resolve()
        report_path.parent.mkdir(parents=True, exist_ok=True)
        report_path.write_text(report, encoding="utf-8")
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(report)


if __name__ == "__main__":
    main()
