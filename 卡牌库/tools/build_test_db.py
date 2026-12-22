#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
从《卡牌与效果.txt》与当前规则口径构建 卡牌库/test.db。

2026-12-21 注意：当前权威源是 卡牌库/test.db 本身；本脚本内嵌的源数据已落后于
当前库，尚未回写。不要在同步源数据前对当前 test.db 使用 --force，否则会覆盖
插件中已经做过的牌效/数值修改。

用法（在仓库根目录或用绝对路径均可）：
    python 卡牌库/tools/build_test_db.py --force
    python 卡牌库/tools/build_test_db.py --output 卡牌库/test.db --force
    python 卡牌库/tools/build_test_db.py --report .scratch/build_report.txt --force

注意：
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
WORKSPACE = DB_DIR.parent
SOURCE_PATH = WORKSPACE / "卡牌与效果.txt"
SCHEMA_PATH = DB_DIR / "schema.sql"


def j(value):
    if value is None:
        return None
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"))


# ---------------------------------------------------------------------------
# 源文件与校验
# ---------------------------------------------------------------------------

SOURCE_LINES = SOURCE_PATH.read_text(encoding="utf-8").splitlines()
assert len(SOURCE_LINES) >= 36, "卡牌与效果.txt 行数异常"
assert SOURCE_LINES[0].strip() == "初始时尺为50点", "卡牌与效果.txt 第1行不是初始时尺"


def source_text(line_no: int) -> str:
    return SOURCE_LINES[line_no - 1].strip()


SOURCE_CARD_RE = re.compile(
    r"^(?:「(?P<name1>[^」]+)」|(?P<name2>[^\s]+))\s+(?P<cost>\d+|x)\s+(?P<rest>.+)$"
)


# ---------------------------------------------------------------------------
# 数据辅助
# ---------------------------------------------------------------------------

def eff(seq, effect_type, source="card_text", params=None, **kwargs):
    data = {
        "seq": seq,
        "timing": "resolve",
        "trigger_event": None,
        "effect_type": effect_type,
        "target": None,
        "damage_type": None,
        "amount_formula": None,
        "duration_kind": "instant",
        "duration_rounds": None,
        "status_id": None,
        "generated_action_id": None,
        "condition": None,
        "params_json": j(params),
        "source": source,
        "notes": None,
    }
    data.update(kwargs)
    return data


# Card IDs: 5 digits = 2-digit character/library code + 3-digit card number.
# All cards currently present are the 01 character's library. English names and rarities
# below are first-pass fills for review.
ACTION_EN_NAMES = {
    "01001": "Strike",
    "01002": "Void Strike",
    "01003": "Slash Gale",
    "01004": "EMP Grenade",
    "01005": "Mikiri",
    "01006": "Kamaitachi",
    "01007": "Wind Step",
    "01008": "Place Decoy",
    "01009": "Evade",
    "01010": "Kesagiri",
    "01011": "Plasma Rush",
    "01012": "Sianweistan",
    "01013": "Inamon",
    "01014": "Nakato Stance",
    "01015": "Iai",
    "01016": "Kaishaku",
    "01017": "Tactical Rebuild",
    "01018": "Flash Stance",
    "01019": "Senchigarasu",
    "01020": "Backstep Stance",
    "01021": "Sasameyuki",
    "01022": "Sange",
    "01023": "Ryuten",
    "01024": "Blade Gale",
    "01025": "Kyomu Tokai",
    "01026": "Ukifune Stance",
    "01027": "Kijin",
    "01028": "Kanpaku",
    "01029": "Mikazuki",
}

ACTION_RARITIES = {
    "01001": "common",
    "01002": "common",
    "01003": "rare",
    "01004": "uncommon",
    "01005": "common",
    "01006": "uncommon",
    "01007": "uncommon",
    "01008": "uncommon",
    "01009": "common",
    "01010": "uncommon",
    "01011": "rare",
    "01012": "epic",
    "01013": "uncommon",
    "01014": "uncommon",
    "01015": "common",
    "01016": "uncommon",
    "01017": "common",
    "01018": "rare",
    "01019": "rare",
    "01020": "uncommon",
    "01021": "rare",
    "01022": "rare",
    "01023": "common",
    "01024": "rare",
    "01025": "rare",
    "01026": "uncommon",
    "01027": "uncommon",
    "01028": "uncommon",
    "01029": "rare",
}


def action(action_id, name, line_no, category, cost_kind, base_cost, target_mode, range_,
           description, **kwargs):
    data = {
        "action_id": action_id,
        "name_zh": name,
        "name_en": ACTION_EN_NAMES[action_id],
        "rarity": ACTION_RARITIES[action_id],
        "source_line": line_no,
        "category": category,
        "category_source": "rule",
        "cost_kind": cost_kind,
        "base_cost": base_cost,
        "target_mode": target_mode,
        "target_mode_source": "rule",
        "range": range_,
        "range_formula": None,
        "range_source": "inferred" if range_ is None or range_ > 0 else "rule",
        "area_template_id": None,
        "area_center": None,
        "area_source": "rule",
        "exhaust": 0,
        "movement_traits": "",
        "play_restriction": None,
        "play_restriction_source": None,
        "description": description,
        "source_text": source_text(line_no),
        "review_status": None,
        "review_note": None,
        "library_scope": "exclusive",
        "owner_hero": "01",
        "notes": None,
        "effects": [],
        "_pending": False,
    }
    data.update(kwargs)
    return data


# ---------------------------------------------------------------------------
# 范围模板 / 关键词 / 状态 / 常量 / 机制
# ---------------------------------------------------------------------------

AREA_TEMPLATES = [
    {
        "template_id": "disk_r1_attack",
        "name": "半径1六边形范围（攻击遮挡）",
        "shape": "disk",
        "radius": 1,
        "obstacle_filter": "attack_range",
        "description": "以锚点为中心、半径1的正六边形范围（含中心共7格）；按攻击视线遮挡过滤，遮挡起点默认玩家所在格。",
        "source": "inferred",
        "notes": "卡面未给范围半径，统一暂按半径1推补；可按行动替换模板。作为新建攻击/伤害范围模板的默认遮挡为AttackRange；该默认不追溯覆盖已有模板中已显式设置的过滤值。",
    },
]

KEYWORDS = [
    ("exhaust", "消耗", "keyword", "带「消耗」的行动结算后进入消耗堆，本场战斗内不再参与；战斗结束后回到牌组。", "rule"),
    ("x_cost", "X费", "keyword", "费用为X的行动；X按费用修正后的数值参与效果，通常实际支付剩余全部时尺。", "rule"),
    ("counter", "逆构", "archetype", "逆构化/弹反流派：进入准备区，由敌方攻击段触发；准备区按容量+队列管理。", "rule"),
    ("jianqie", "见切", "token", "见切类行动/派生牌：将一张手牌逆构化；见切本身带消耗。", "rule"),
    ("iai", "居合", "archetype", "居合体系：生成/消耗居合牌的相关行动；居合为0费消耗单体伤害牌。", "rule"),
    ("stance", "架势", "archetype", "名称带「架势」的居合体系行动；部分为持续本场战斗的武备。", "inferred"),
    ("taunt", "嘲讽", "keyword", "使一定范围内的敌人以自身为目标的控制效果。", "inferred"),
    ("trigger", "触发效果", "effect", "在特定事件（回合开始/打出牌/选择目标等）触发，而非只在此牌结算时发生。", "rule"),
    ("conditional", "条件", "effect", "带有额外打出条件或分支条件。", "rule"),
    ("variable_x", "变量X/计数", "effect", "效果数量或范围由变量x（如消耗的牌数）决定。", "rule"),
    ("played_count", "已出牌计数", "effect", "效果数量取决于本回合已打出的牌数（不含自身）。", "rule"),
    ("generated", "派生牌", "token", "通常由其他行动生成的牌（是否可独立取得待确认）。", "inferred"),
    ("ghost", "幽灵", "movement", "移动词条：可穿过单位但不能停留，仍不能穿越障碍。当前卡表未有行动使用。", "rule"),
]

ACTION_KEYWORDS = {
    "01003": ["x_cost"],
    "01004": ["exhaust"],
    "01005": ["exhaust", "counter", "jianqie", "generated"],
    "01008": ["taunt"],
    "01013": ["trigger"],
    "01014": ["iai", "stance"],
    "01015": ["exhaust", "iai", "generated"],
    "01016": ["conditional"],
    "01018": ["iai", "stance", "trigger"],
    "01019": ["variable_x"],
    "01020": ["iai", "stance"],
    "01021": ["iai", "variable_x"],
    "01022": ["iai", "variable_x"],
    "01024": ["trigger"],
    "01025": ["conditional"],
    "01026": ["iai", "stance", "variable_x"],
    "01027": ["played_count"],
    "01028": ["jianqie"],
    "01029": ["counter"],
}

STATUSES = [
    {
        "status_id": "dao_wen",
        "name": "稻纹",
        "kind": "mark",
        "default_duration_rounds": 2,
        "stackable": 0,
        "description": "敌方单位携带「稻纹」；以带有「稻纹」的单位为目标的手牌返还2点时尺。",
        "rules_json": j({
            "trigger_event": "card_targeted",
            "condition": "target_has_status:dao_wen",
            "refund_time_ruler": 2,
            "refund_to": "actor",
            "stack_mode": "replace",
            "duration_rounds": 2,
        }),
        "source_action_id": "01013",
        "source": "card_text",
        "notes": "触发时点/是否每次选目标都返还/重复施加是刷新还是叠加未明确，见 open_items。",
    },
    {
        "status_id": "taunt",
        "name": "嘲讽",
        "kind": "control",
        "default_duration_rounds": None,
        "stackable": 0,
        "description": "一定范围内的敌方单位将嘲讽单位视为攻击目标（由「布置诱饵」生成的诱饵具有此状态）。",
        "rules_json": j({
            "force_enemy_target": True,
            "radius_hex": 1,
            "center": "status_holder",
        }),
        "source_action_id": "01008",
        "source": "inferred",
        "notes": "嘲讽半径与具体选敌规则未明确，暂按半径1推补。",
    },
    {
        "status_id": "counter_mark",
        "name": "逆构标记",
        "kind": "marker",
        "default_duration_rounds": None,
        "stackable": 0,
        "description": "牌实例获得逆构标记后只能支付固有时进入准备区；在敌方攻击段触发时结算并去掉标记进弃牌堆。",
        "rules_json": j({
            "prepared_zone": True,
            "trigger": "enemy_attack_segment",
            "x_lock": "on_prepare",
            "remove_on_trigger": True,
            "initial_capacity": 1,
            "clear_on_round_end": True,
            "reapply_after_clear": "default_yes_pending",
        }),
        "source_action_id": "01005",
        "source": "rule",
        "notes": "准备区容量初值1，三日月等使其+1；旧「初始两次准备上限」作废。",
    },
]

BATTLE_CONSTANTS = [
    ("initial_time_ruler", "初始/每回合时尺基础值", "50", "点", "card_text",
     "《卡牌与效果.txt》第1行；每回合开始重置为50；最新口径不设硬上限。"),
    ("time_ruler_cap", "时尺硬上限", "none", "点", "rule",
     "主创最新确认不设硬上限；战斗包v0.1.0仍以999占位，待同步。"),
    ("hand_limit", "手牌上限", "10", "张", "rule", "手牌达到上限时停止抽牌。"),
    ("draw_per_turn", "每回合开始抽牌数", "5", "张", "rule", "回合开始顺序：重置时尺→回合开始效果→抽5。"),
    ("initial_counter_prep_capacity", "逆构准备区初始容量", "1", "张", "rule",
     "准备区按容量+队列管理；《卡牌与效果.txt》的「初始两次准备上限」与旧「每回合可准备1次」均已作废。"),
]

MECHANICS = [
    {
        "mechanic_id": "counter_derivation",
        "name": "逆构化（后缀[逆构]）",
        "summary": "手牌可被逆构化；支付固有时后不立即结算，进入准备区；敌方攻击段触发结算。",
        "details": (
            "见切可将一张手牌逆构化。逆构牌只能以支付固有时进入准备区的方式打出，不立即造成效果；"
            "X费牌在进入准备区时锁定X。准备区按容量+队列管理，初始容量1；新牌入队，超过容量移除队首（去标记进弃牌堆）；"
            "未触发牌在整轮结束（敌方阶段之后）清除。每张准备牌拦截敌方攻击的一段，按队列依次触发结算；"
            "触发结算后去掉标记并进弃牌堆。见切本身带消耗；一张牌不能重复逆构化；"
            "标记清除后可再次改造（默认，待确认）。"
        ),
        "source": "rule",
        "notes": "旧口径「初始拥有两次准备上限」「每回合可准备1次」均已作废。",
    },
    {
        "mechanic_id": "x_cost",
        "name": "X费行动",
        "summary": "X为费用修正前的变量，效果使用该X值；实际支付额按修正后费用计算，通常扣空剩余时尺。",
        "details": (
            "主创最新确认：X费行动受费用修正影响；X是修正前的变量，效果使用该X值。"
            "X费行动通常实际支付当前剩余全部时尺（扣空）：时尺50、镰鼬-20% → 实付50、效果X=62.5；"
            "费用置零 → 实付0、效果X=0。结算后的加费/费用变化不追溯本次X。"
            "x/4等除法在最终落地时向下取整，中间量不提前取整。"
            "战斗包v0.1.0仍按旧口径（X不受修正）实现，尚未同步。"
        ),
        "source": "rule",
        "notes": "更多示例见 主控_决策记录.md 与 00_项目基本设定总览_v0.2.md。",
    },
    {
        "mechanic_id": "numeric_rounding",
        "name": "数值取整总则",
        "summary": "除卡面/效果另有说明外，所有数值全程浮点计算，只在最终落地时向下取整；中间量不提前取整。",
        "details": (
            "主创最新确认：所有数值计算全程使用浮点，只在最终落地时向下取整；"
            "X、各类系数、护盾溢出等中间量不提前取整；不同独立结算项（如各个伤害段）分别取整，不先合并。"
            "例：裁风X=62.5 → x/4=15.625 → 最终伤害15。"
        ),
        "source": "rule",
        "notes": "旧口径「中间取整」已作废。",
    },
    {
        "mechanic_id": "cost_modifier",
        "name": "费用修正与取整",
        "summary": "各项费用修正全部计算完成后向下取整，下限0；同类修正可叠加。",
        "details": (
            "主创最新确认：费用修正全部计算完成后向下取整，下限0；百分比合计、固定值、置零等修正统一参与计算；"
            "X费参与修正。旧默认「先取整再加固定值」「X费不受费用修正影响」不再适用。"
            "战斗包v0.1.0代码待同步。"
        ),
        "source": "rule",
        "notes": "同类修正可叠加；是否合理由牌组设计处理。",
    },
    {
        "mechanic_id": "disposition",
        "name": "行动结算后的去向",
        "summary": "默认进弃牌堆；[消耗]进消耗堆；武备附着；逆构化牌进准备区，触发后进弃牌堆。",
        "details": (
            "一般行动结算后进入弃牌堆。带「消耗」的行动进入消耗堆，本场战斗内不再参与，战斗结束后回到牌组。"
            "武备打出后附着在角色身上，不进入弃牌堆或消耗堆，战斗结束后解除附着回到构筑/牌组。"
            "逆构化行动支付固有时后进入准备区，触发结算后去掉标记并进入弃牌堆。"
        ),
        "source": "rule",
        "notes": "牌叫「行动」；武备也是行动。",
    },
    {
        "mechanic_id": "status_duration",
        "name": "持续回合与状态递减",
        "summary": "持续N回合的状态按整轮计数，打出当轮算第1轮，整轮结束时递减。",
        "details": (
            "当前战斗内核口径：持续N回合的状态在完整一轮结束时递减，打出当回合算第1回合；"
            "递减到0即移除。递减时点当前默认在整轮结束（敌方阶段之后），待确认。"
            "「本回合」作用域的费用修正、抽牌封锁、触发在玩家回合结束时清除；「本场战斗」作用域保留到战斗结束。"
        ),
        "source": "rule",
        "notes": "卡面「本回合」≠「整轮」。",
    },
    {
        "mechanic_id": "area_obstacle_default",
        "name": "行动范围默认遮挡",
        "summary": "攻击/伤害、灵光、移动类范围默认 AttackRange；传送、增益类默认 None；模板可逐项覆盖。",
        "details": (
            "主创2026-12-18确认：选定中心后生成范围形状时，按遮挡过滤剔除地格；"
            "攻击/伤害、灵光、移动类范围默认 AttackRange，传送、增益类范围默认 None；可选过滤为 None/AttackRange/LineOfSight；"
            "模板可逐项覆盖。遮挡起点默认玩家所在格，也可独立指定。"
            "该默认是新建模板的默认取值，不追溯覆盖已有模板中已显式设置的过滤值；未列出的用途（zone/generic/enemy_attack等）不由这组默认自动覆盖。"
            "该默认依赖模板的用途分类（不能仅由地图 RegionKind 推断），创建模板时需标明。"
            "该默认与目标选择的射程/视线判定是两回事。"
        ),
        "source": "rule",
        "notes": "本库范围模板 disk_r1_attack 按 AttackRange。",
    },
]

# ---------------------------------------------------------------------------
# 29 张行动
# ---------------------------------------------------------------------------

ACTIONS = []


def add(a):
    ACTIONS.append(a)
    return a


# 2 打击
a = add(action(
    "01001", "打击", 2, "attack", "fixed", 15, "single_enemy", 3,
    "对单体造成 6 点 EMP 伤害。",
    target_mode_source="card_text",
    notes="射程按远程基础行动暂补 3；分类按规则推为攻击。",
))
a["effects"].append(eff(1, "damage_single", target="single_enemy", damage_type="emp", amount_formula="6"))

# 3 绝空
a = add(action(
    "01002", "绝空", 3, "attack", "fixed", 15, "single_enemy", 3,
    "对单体造成 6 点普通伤害。",
    target_mode_source="card_text",
    notes="射程按远程基础行动暂补 3；分类按规则推为攻击。",
))
a["effects"].append(eff(1, "damage_single", target="single_enemy", damage_type="normal", amount_formula="6"))

# 4 裁风
a = add(action(
    "01003", "裁风", 4, "attack", "x", None, "cell", 3,
    "X 费：对范围造成 x/4 点普通伤害（x 为费用修正后的 X，最终向下取整）。",
    target_mode_source="inferred",
    area_template_id="disk_r1_attack", area_center="target_cell", area_source="inferred",
    notes="X 为费用修正后的值；范围半径与射程为推补。",
))
a["effects"].append(eff(
    1, "damage_area", target="area_enemies", damage_type="normal", amount_formula="x/4",
    params={"x_source": "cost_x", "x_semantics": "modified_x", "area_center": "target_cell"},
))

# 5 EMP手雷
a = add(action(
    "01004", "EMP手雷", 5, "attack", "fixed", 20, "cell", 3,
    "［消耗］对范围造成 4 点 EMP 伤害。",
    target_mode_source="inferred", exhaust=1,
    area_template_id="disk_r1_attack", area_center="target_cell", area_source="inferred",
    notes="射程与范围半径为推补；[消耗] 取自卡面。",
))
a["effects"].append(eff(
    1, "damage_area", target="area_enemies", damage_type="emp", amount_formula="4",
    params={"area_center": "target_cell"},
))

# 6 见切
a = add(action(
    "01005", "见切", 6, "insight", "fixed", 0, "self", 0,
    "将一张手牌「逆构」化（该牌实例获得逆构标记）。见切本身带「消耗」。",
    target_mode_source="inferred", exhaust=1,
    notes=(
        "卡面未标[消耗]，已按AI交流区2026-12-18最新口径补为消耗；"
        "目标不能是自身或已带逆构标记的牌；标记清除后能否再次改造默认可以、待确认。"
        "引擎目标模式记为 self（三种模式之一），实际通过 ActionPlayRequest.SelectedCardIds 选择手牌。"
    ),
))
a["effects"].append(eff(
    1, "apply_counter_mark", target="selected_hand_card",
    params={
        "choose_count": 1,
        "from_zone": "hand",
        "exclude_self": True,
        "must_not_have_tag": "counter_mark",
        "mark_status_id": "counter_mark",
    },
))

# 7 镰鼬
a = add(action(
    "01006", "镰鼬", 7, "insight", "fixed", 15, "self", 0,
    "本回合所有手牌的固有时减少 20%（X 费也受费用修正影响）。",
    notes="引擎 v0.1.0 当前未同步『X费受费用修正』口径；本库按主创最新确认记录。",
))
a["effects"].append(eff(
    1, "modify_cost", target="all_hand_cards", duration_kind="turn",
    params={"modifier_kind": "percent", "value": -20, "scope": "all_hand_cards", "affects_x": True},
))

# 8 踏风
a = add(action(
    "01007", "踏风", 8, "insight", "fixed", 10, "self", 0,
    "抽 2 张牌，时尺延长 20。",
    notes="英文名与稀有度为推补；其余字段无推补。",
))
a["effects"].append(eff(1, "draw_cards", target="self", amount_formula="2"))
a["effects"].append(eff(2, "gain_time_ruler", target="self", amount_formula="20"))

# 9 布置诱饵
a = add(action(
    "01008", "布置诱饵", 9, "insight", "fixed", 25, "cell", 2,
    "在指定位置布置一个持续两回合、具有嘲讽的诱饵单位（范围暂按 1 格推补）。",
    target_mode_source="card_text", _pending=True,
    notes="诱饵单位 HP/护盾/速度/嘲讽半径未给定，当前参数为推补；请按 open_items 修订。",
))
a["effects"].append(eff(
    1, "summon_unit", target="target_cell", duration_kind="rounds", duration_rounds=2,
    source="inferred",
    params={
        "unit_kind": "decoy",
        "team": "player",
        "hp": 1,
        "shield": 0,
        "speed": 0,
        "taunt": True,
        "taunt_radius": 1,
        "count": 1,
    },
    notes="duration_rounds=2、taunt=true 来自卡面；单位属性为推补。",
))

# 10 回避
a = add(action(
    "01009", "回避", 10, "insight", "fixed", 15, "self", 0,
    "沿给定路径行走至多 3 格。",
    notes="英文名与稀有度为推补；其余字段无推补。",
))
a["effects"].append(eff(1, "move", target="self", params={"max_steps": 3}))

# 11 袈裟斩
a = add(action(
    "01010", "袈裟斩", 11, "attack", "fixed", 20, "single_enemy", 2,
    "行走 1 格 → 对单体造成 5 点普通伤害 → 再行走 1 格。",
    target_mode_source="card_text",
    notes="射程暂补 2（覆盖先行走 1 格后的近战攻击距离）；当前战斗内核在结算前校验射程，实际时点需与战斗会话确认。",
))
a["effects"].append(eff(1, "move", target="self", params={"max_steps": 1}))
a["effects"].append(eff(2, "damage_single", target="single_enemy", damage_type="normal", amount_formula="5"))
a["effects"].append(eff(3, "move", target="self", params={"max_steps": 1}))

# 12 电浆奔袭
a = add(action(
    "01011", "电浆奔袭", 12, "attack", "fixed", 30, "self", 0,
    "行走至多 3 格；经过的每一格对敌方单位造成 4 点 EMP 伤害。",
    notes="逐格伤害效果当前内核无现成 IEffectInstruction；敌方目标阵营为推补（按通常攻击敌方）。",
))
a["effects"].append(eff(
    1, "move_with_damage", target="units_in_path_cells", damage_type="emp",
    amount_formula="4", source="inferred",
    params={"max_steps": 3, "target_team": "enemy", "per_cell": True},
    notes="需要自定义效果指令：移动并逐格结算伤害。",
))

# 13 斯安韦斯坦
a = add(action(
    "01012", "斯安韦斯坦", 13, "insight", "fixed", 50, "self", 0,
    "将所有手牌的固有时在本回合内置零；本回合无法再抽牌（X 费受置零影响）。",
    notes="X 费受置零影响按最新口径记录；战斗包 v0.1.0 待同步。",
))
a["effects"].append(eff(
    1, "modify_cost", target="all_hand_cards", duration_kind="turn",
    params={"modifier_kind": "set_to_zero", "value": 0, "scope": "all_hand_cards", "affects_x": True},
))
a["effects"].append(eff(2, "block_draw", target="self", duration_kind="turn"))

# 14 稻纹
a = add(action(
    "01013", "稻纹", 14, "insight", "fixed", 25, "single_enemy", 3,
    "指定敌方目标获得「稻纹」，持续两回合；以带「稻纹」的单位为目标的手牌返还 2 点时尺。",
    target_mode_source="card_text",
    notes="返还触发时点/叠加规则未明确，详见 open_items；状态持续 2 回合计。",
))
a["effects"].append(eff(
    1, "apply_status", target="single_enemy", status_id="dao_wen",
    duration_kind="rounds", duration_rounds=2,
    params={"applies_to": "enemy", "stack_mode": "replace"},
))
a["effects"].append(eff(
    2, "refund_time_ruler", target="actor", amount_formula="2",
    timing="trigger", trigger_event="card_targeted",
    condition="target_has_status:dao_wen",
    duration_kind="rounds", duration_rounds=2, source="inferred",
    params={"refund_to": "actor", "per_targeted_card": True},
    notes="与稻纹状态同寿；触发时点/是否每次目标都返还待确认。",
))

# 15 纳刀架势
a = add(action(
    "01014", "纳刀架势", 15, "insight", "fixed", 20, "self", 0,
    "在手牌中获得 3 张「居合」。",
    notes="生成牌进入手牌；手牌已满时按规则默认进入弃牌堆。",
))
a["effects"].append(eff(
    1, "generate_cards", target="self", generated_action_id="01015", amount_formula="3",
    params={"destination": "hand"},
))

# 16 居合
a = add(action(
    "01015", "居合", 16, "attack", "fixed", 0, "single_enemy", 1,
    "［消耗］对单体造成 4 点普通伤害。由多张牌生成的派生牌。",
    target_mode_source="card_text", exhaust=1,
    notes="由纳刀/飞闪/撤步/浮舟等牌生成的派生牌；是否可从牌库取得未定。",
))
a["effects"].append(eff(1, "damage_single", target="single_enemy", damage_type="normal", amount_formula="4"))

# 17 介错
a = add(action(
    "01016", "介错", 17, "attack", "fixed", 20, "single_enemy", 1,
    "对单体造成 8 点普通伤害；若本次攻击杀死目标，此牌回到抽牌堆顶且固有时置 0；否则进入弃牌堆且固有时置 20。",
    target_mode_source="card_text",
    notes="条件分支与牌实例固有时改写当前内核无内置指令；『本次攻击致死』判定需特殊实现。",
))
a["effects"].append(eff(1, "damage_single", target="single_enemy", damage_type="normal", amount_formula="8"))
a["effects"].append(eff(
    2, "set_disposition", target="card_self", timing="on_kill",
    condition="target_died_from_this_attack",
    params={"disposition": "return_to_draw_pile_top"},
))
a["effects"].append(eff(
    3, "set_instance_cost", target="card_self", amount_formula="0", timing="on_kill",
    condition="target_died_from_this_attack", duration_kind="battle",
    params={"scope": "this_instance", "persist": "battle"},
))
a["effects"].append(eff(
    4, "set_disposition", target="card_self", timing="on_no_kill",
    condition="target_survived_this_attack",
    params={"disposition": "discard"},
))
a["effects"].append(eff(
    5, "set_instance_cost", target="card_self", amount_formula="20", timing="on_no_kill",
    condition="target_survived_this_attack", duration_kind="battle",
    params={"scope": "this_instance", "persist": "battle"},
))

# 18 战术重构
a = add(action(
    "01017", "战术重构", 18, "insight", "fixed", 0, "self", 0,
    "丢弃全部手牌，再抽取等量手牌。",
    notes="丢弃数与抽取数绑定为 x；英文名与稀有度为推补，其余字段无推补。",
))
a["effects"].append(eff(1, "discard_all_hand", target="all_hand_cards", params={"count_var": "x"}))
a["effects"].append(eff(2, "draw_cards", target="self", amount_formula="x", params={"count_from": "x"}))

# 19 飞闪架势
a = add(action(
    "01018", "飞闪架势", 19, "equipment", "fixed", 15, "self", 0,
    "武备：本场战斗内，每回合开始时获得 1 张「居合」。",
    category_source="inferred",
    notes="分类暂按武备、持续暂按本场战斗；若应为灵光请按 open_items 修订。",
))
a["effects"].append(eff(
    1, "generate_cards", target="self", generated_action_id="01015", amount_formula="1",
    timing="trigger", trigger_event="turn_start", duration_kind="battle", source="inferred",
    params={"destination": "hand", "trigger_lifetime": "battle", "source": "attachment"},
    notes="按武备附着持续本场战斗；每回合开始获得1张居合。",
))

# 20 散千乌
a = add(action(
    "01019", "散千乌", 20, "insight", "fixed", 5, "cell", None,
    "消耗选定的 x 张手牌，然后闪现至范围内任意位置（范围暂按 x 格推补；落点须满足闪现落点规则）。",
    target_mode_source="card_text", range_formula="x", _pending=True,
    notes="『基于x的范围』精确公式未给，暂按 range=x；x 为消耗手牌数；是否允许 x=0 未明确，暂按至少 1 张。",
))
a["effects"].append(eff(
    1, "exhaust_selected_hand_cards", target="selected_hand_cards", source="inferred",
    params={"count_var": "x", "min": 1, "max": "all", "zone": "hand"},
))
a["effects"].append(eff(
    2, "teleport", target="target_cell", source="inferred",
    params={
        "range_formula": "x",
        "ignore_path_blocking": True,
        "landing": "in_bounds_playable_passable_unoccupied",
    },
))

# 21 撤步架势
a = add(action(
    "01020", "撤步架势", 21, "insight", "fixed", 20, "self", 0,
    "行走至多 3 格，然后获得 1 张「居合」。",
    notes="英文名与稀有度为推补；其余字段无推补。",
))
a["effects"].append(eff(1, "move", target="self", params={"max_steps": 3}))
a["effects"].append(eff(
    2, "generate_cards", target="self", generated_action_id="01015", amount_formula="1",
    params={"destination": "hand"},
))

# 22 细雪
a = add(action(
    "01021", "细雪", 22, "attack", "fixed", 25, "cell", 3,
    "消耗手牌中所有「居合」并计为 x；对范围造成 3x 点普通伤害。",
    target_mode_source="inferred",
    area_template_id="disk_r1_attack", area_center="target_cell", area_source="inferred",
    notes="消耗居合的张数绑定为 x；范围半径与射程为推补。",
))
a["effects"].append(eff(
    1, "exhaust_hand_cards_by_tag", target="hand_cards_by_tag",
    params={"card_tag": "01015", "all_matching": True, "count_var": "x"},
))
a["effects"].append(eff(
    2, "damage_area", target="area_enemies", damage_type="normal", amount_formula="3*x",
    params={"x_source": "exhausted_juhe_count", "area_center": "target_cell"},
))

# 23 散华
a = add(action(
    "01022", "散华", 23, "attack", "fixed", 25, "single_enemy", 2,
    "消耗手牌中所有「居合」并计为 x；对单体造成 6x 点普通伤害。",
    target_mode_source="card_text",
    notes="消耗居合的张数绑定为 x；射程为推补。",
))
a["effects"].append(eff(
    1, "exhaust_hand_cards_by_tag", target="hand_cards_by_tag",
    params={"card_tag": "01015", "all_matching": True, "count_var": "x"},
))
a["effects"].append(eff(
    2, "damage_single", target="single_enemy", damage_type="normal", amount_formula="6*x",
    params={"x_source": "exhausted_juhe_count"},
))

# 24 流转
a = add(action(
    "01023", "流转", 24, "insight", "fixed", 15, "self", 0,
    "将手牌补至 6 张。",
    notes="英文名与稀有度为推补；其余字段无推补。",
))
a["effects"].append(eff(1, "draw_to_hand_size", target="self", amount_formula="6", params={"hand_size": 6}))

# 25 刃风
a = add(action(
    "01024", "刃风", 25, "equipment", "fixed", 25, "self", 0,
    "武备：本场战斗内，每打出手牌时（不含自身）对玩家周围范围造成 1 点普通伤害。",
    category_source="inferred", target_mode_source="inferred",
    area_template_id="disk_r1_attack", area_center="actor", area_source="inferred",
    notes="分类暂按武备、持续暂按本场战斗、范围中心暂按玩家、半径暂按 1；『不计入自身』按最新规则。",
))
a["effects"].append(eff(
    1, "damage_area", target="area_enemies", damage_type="normal", amount_formula="1",
    timing="trigger", trigger_event="card_played", duration_kind="battle", source="inferred",
    params={"exclude_self": True, "area_center": "actor", "trigger_lifetime": "battle",
            "source": "attachment", "each_trigger_is_separate_segment": True},
    notes="每打出一张手牌触发（不含自身）；需要按武备附着注册触发。",
))

# 26 虚无刀界
a = add(action(
    "01025", "虚无刀界", 26, "attack", "fixed", 15, "cell", 3,
    "只能在抽牌堆为空时打出；对范围造成 60 点普通伤害。",
    target_mode_source="inferred",
    area_template_id="disk_r1_attack", area_center="target_cell", area_source="inferred",
    play_restriction="draw_pile_empty", play_restriction_source="card_text",
    notes="射程与范围半径为推补；打出限制『抽牌堆为空』需自定义检查。",
))
a["effects"].append(eff(
    1, "damage_area", target="area_enemies", damage_type="normal", amount_formula="60",
    params={"area_center": "target_cell"},
))

# 27 浮舟架势
a = add(action(
    "01026", "浮舟架势", 27, "insight", "fixed", 15, "self", 0,
    "丢弃全部手牌并计为 x，然后获得 x 张「居合」。",
    notes="丢弃数与生成数量绑定为 x；英文名与稀有度为推补，其余字段无推补。",
))
a["effects"].append(eff(1, "discard_all_hand", target="all_hand_cards", params={"count_var": "x"}))
a["effects"].append(eff(
    2, "generate_cards", target="self", generated_action_id="01015", amount_formula="x",
    params={"destination": "hand", "count_from": "x"},
))

# 28 归刃
a = add(action(
    "01027", "归刃", 28, "attack", "fixed", 15, "single_enemy", 1,
    "对单体造成 5 点普通伤害；本回合此前每打出一张牌，额外造成一段 3 点普通伤害（不含自身）。",
    target_mode_source="card_text",
    notes="额外伤害段数=本回合在归刃之前已打出的牌数；每段独立结算；射程为推补。",
))
a["effects"].append(eff(1, "damage_single", target="single_enemy", damage_type="normal", amount_formula="5"))
a["effects"].append(eff(
    2, "damage_single", target="single_enemy", damage_type="normal", amount_formula="3", source="rule",
    params={"repeat": True, "repeat_count_formula": "played_cards_before", "each_repeat_is_segment": True, "exclude_self": True},
))

# 29 看破
a = add(action(
    "01028", "看破", 29, "insight", "fixed", 30, "self", 0,
    "获得 2 张「见切」。",
    notes="生成牌进入手牌；英文名与稀有度为推补，其余字段无推补。",
))
a["effects"].append(eff(
    1, "generate_cards", target="self", generated_action_id="01005", amount_formula="2",
    params={"destination": "hand"},
))

# 36 三日月
a = add(action(
    "01029", "三日月", 36, "insight", "fixed", 20, "self", 0,
    "本场战斗内准备区容量 +1（原文『准备次数+1』按最新口径解释）。",
    notes="按最新口径『准备区容量+1』；初始容量为1（旧『初始两次准备上限』及『每回合可准备1次』已作废）。",
))
a["effects"].append(eff(
    1, "increase_counter_capacity", target="self", amount_formula="1",
    duration_kind="battle", source="rule",
    params={"scope": "counter_prepared_zone", "capacity_delta": 1},
    notes="原文『准备次数+1』，按最新口径解释为准备区容量+1。",
))

# ---------------------------------------------------------------------------
# 派生变体
# ---------------------------------------------------------------------------

ACTION_VARIANTS = [
    {
        "variant_id": "cai_feng_counter",
        "base_action_id": "01003",
        "name": "裁风·逆构",
        "suffix_tag": "逆构",
        "cost_kind": "x",
        "base_cost": None,
        "target_mode": "cell",
        "range_formula": None,
        "area_template_id": "disk_r1_attack",
        "area_center": "triggering_enemy",
        "effect_summary": "对以触发者为中心的范围造成 x/4 点普通伤害。",
        "source_text": source_text(35),
        "source_line": 35,
        "source": "rule",
        "notes": "逆构化示例；X 在进入准备区时锁定，触发结算后去掉标记并进入弃牌堆；任何手牌均可被见切逆构化。",
    }
]

# ---------------------------------------------------------------------------
# 待补事项（每项附带做法）
# ---------------------------------------------------------------------------

OPEN_ITEMS = [
    {
        "target_type": "global", "target_id": None,
        "field_name": "actions.library_scope / actions.owner_hero",
        "issue": "行动 ID 已按『前 2 位角色/牌库号 + 后 3 位牌序号』分配为 01xxx；当前把 29 张行动全部暂按 01 号角色专属库处理，是否全部专属或有共享牌尚未确认。",
        "current_value": "library_scope='exclusive', owner_hero='01'（29张行动，暂定）",
        "how_to_fill": "若有共享牌：UPDATE actions SET library_scope='shared', owner_hero=NULL WHERE action_id=...; 若某牌属于其它角色，需同时修改 owner_hero、action_id 前两位及所有引用该 action_id 的表。共享牌的 ID 前缀约定（如 00）需由主创确定。",
        "priority": "medium",
    },
    {
        "target_type": "global", "target_id": None,
        "field_name": "actions.name_en",
        "issue": "英文名为按字面和术语暂译，尚未经主创校对（专名如 绝空、斯安韦斯坦、稻纹、散千乌、散华 等尤其需要确认）。",
        "current_value": "见 actions.name_en（29 张，均有值且唯一）",
        "how_to_fill": "逐条修改 actions.name_en；保持唯一。确认翻译后可把对应行动的 review_status 改为 complete。",
        "priority": "medium",
    },
    {
        "target_type": "global", "target_id": None,
        "field_name": "actions.rarity",
        "issue": "稀有度档位与分配尚未由主创定义；当前暂用五档 common/uncommon/rare/epic/legendary（中文标签见 lookup_values），并按卡牌强度暂填 common/uncommon/rare/epic。",
        "current_value": "common 7 / uncommon 12 / rare 9 / epic 1 / legendary 0（暂定）",
        "how_to_fill": "在 lookup_values(domain='rarity') 维护档位，在 actions.rarity 填对应代码；若采用其它档位体系，同步修改 schema、校验脚本与视图标签。",
        "priority": "medium",
    },
    {
        "target_type": "global", "target_id": None,
        "field_name": "actions.range",
        "issue": "多数行动卡面没有写射程；本库对所有需要目标点/范围中心的行动按常见战术距离推补（远程基础3、近战1-2、放置2）。",
        "current_value": "见 v_actions_overview 中 range_source='inferred' 的行",
        "how_to_fill": "按设计改 actions.range（六边形距离整数：玩家到生效中心/目标所在格；自身/不以格子为目标的行动用0）。公式射程（如散千乌）改 range_formula。",
        "priority": "medium",
    },
    {
        "target_type": "global", "target_id": None,
        "field_name": "area_templates.radius / actions.area_template_id",
        "issue": "卡面只写『对范围』，未给范围形状/半径；当前所有范围伤害共用半径1（含中心7格）的模板 disk_r1_attack，遮挡过滤按攻击视线（AttackRange）。",
        "current_value": "disk_r1_attack: radius=1, obstacle_filter='attack_range'",
        "how_to_fill": "在 area_templates 修改半径或新建/复制模板（如 disk_r2_attack），再 UPDATE actions SET area_template_id='...' WHERE action_id='...'。默认遮挡：攻击/伤害/灵光/移动=AttackRange，传送/增益=None，可逐模板覆盖。",
        "priority": "medium",
    },
    {
        "target_type": "action", "target_id": "01019",
        "field_name": "actions.range_formula / action_effects.seq2.params_json",
        "issue": "『闪现至基于x的范围内的任意位置』没有给出精确公式；x为消耗的手牌数。",
        "current_value": "range_formula='x'（暂按1张=1格），range=NULL；min=1（暂按至少消耗1张）",
        "how_to_fill": "确定公式后改 actions.range_formula（如 'x'、'x+1'、'2*x'），同时改 action_effects(action_id='01019', seq=2).params_json 里的 range_formula；若为固定值，把 actions.range 填整数并清空 range_formula。",
        "priority": "high",
    },
    {
        "target_type": "action", "target_id": "01008",
        "field_name": "action_effects.params_json / status_definitions(taunt).rules_json",
        "issue": "诱饵单位的具体属性（HP/护盾/速度）与『一定范围』的嘲讽半径未给。",
        "current_value": "hp=1, shield=0, speed=0, taunt_radius=1（推补）；duration_rounds=2、taunt=true 来自卡面",
        "how_to_fill": "修改 action_effects(action_id='01008', seq=1).params_json 中的 hp/shield/speed/taunt_radius；嘲讽语义可同步写入 status_definitions('taunt').rules_json。若以后有多个召唤物，建议加单位模板表。",
        "priority": "high",
    },
    {
        "target_type": "action", "target_id": "01013",
        "field_name": "status_definitions(dao_wen).rules_json / action_effects.seq2",
        "issue": "『以稻纹单位为目标的手牌返还2点时尺』的触发时点（选目标时/结算时）、是否每张目标牌都返还、重复施加稻纹是刷新还是叠加、是否与其它返还叠加，均未明确。",
        "current_value": "每次 card_targeted 且目标带稻纹 → 返还2点；稻纹2回合、暂不可叠加",
        "how_to_fill": "调整 status_definitions('dao_wen').rules_json 的 trigger_event/refund_time_ruler/stackable，并同步 action_effects(action_id='01013', seq=2) 的 trigger_event、condition 与 duration_rounds。",
        "priority": "high",
    },
    {
        "target_type": "action", "target_id": "01018",
        "field_name": "actions.category / action_effects.duration_kind",
        "issue": "『飞闪架势』未标分类、未写持续范围；当前暂按武备（附着、本场战斗），每回合开始获得1张居合。",
        "current_value": "category='equipment', duration_kind='battle', trigger_event='turn_start'",
        "how_to_fill": "若设计为灵光/一次性，改 actions.category='insight'，并把 action_effects(seq=1) 的 duration_kind 与触发生命周期改为对应值；若仅本回合生效改 'turn'。",
        "priority": "medium",
    },
    {
        "target_type": "action", "target_id": "01024",
        "field_name": "actions.category / actions.area_center / action_effects.duration_kind",
        "issue": "『刃风』未标分类、持续时间与范围中心；当前暂按武备本场战斗、范围以玩家为中心、半径1、每张手牌（不含自身）触发。",
        "current_value": "category='equipment', area_center='actor', area_template_id='disk_r1_attack', duration_kind='battle', exclude_self=true",
        "how_to_fill": "改 actions.category、area_center、area_template_id，或 action_effects(seq=1) 的 duration_kind / params_json（如将范围中心改成目标或其它规则）。",
        "priority": "medium",
    },
    {
        "target_type": "action", "target_id": "01029",
        "field_name": "action_effects.effect_type / 文案",
        "issue": "原文『本场战斗准备次数+1』；按最新主控口径解释为『准备区容量+1』（初始容量1；旧『初始两次准备上限』和『每回合可准备1次』均已作废）。",
        "current_value": "increase_counter_capacity +1，持续本场战斗",
        "how_to_fill": "若主创另有定义，修改 action_effects(seq=1).params_json 或 effect_type；当前数据按最新口径可直接用。",
        "priority": "low",
    },
    {
        "target_type": "action", "target_id": "01005",
        "field_name": "actions.exhaust / status_definitions(counter_mark).rules_json",
        "issue": "卡面未给见切标『消耗』；已按AI交流区最新口径补为消耗。逆构标记清除后能否再次被见切改造仍为待确认默认（当前默认可）。",
        "current_value": "exhaust=1；见切本身进消耗堆；标记清除后可再次改造（默认）",
        "how_to_fill": "若确认见切不带消耗：UPDATE actions SET exhaust=0 WHERE action_id='01005'; 若确认不可再次改造，改 status_definitions('counter_mark').rules_json 中 reapply_after_clear。",
        "priority": "low",
    },
    {
        "target_type": "global", "target_id": None,
        "field_name": "source conflicts",
        "issue": "原《卡牌与效果》与AI交流区最新口径有冲突：初始准备上限2→容量初值1；见切未标消耗→带消耗；三日月准备次数→准备区容量；X费受费用修正；时尺无硬上限；费用最终向下取整；数值取整总则（中间量不取整）；战斗包v0.1.0代码尚未同步最新X/时尺/武备口径。",
        "current_value": "本库已统一采用AI交流区2026-12-18最新口径；冲突明细见 mechanics / battle_constants。",
        "how_to_fill": "数据无需再改；待战斗会话同步战斗包后，可按 mechanics 与 battle_constants 核对。",
        "priority": "low",
    },
]

# ---------------------------------------------------------------------------
# 枚举字典
# ---------------------------------------------------------------------------

LOOKUPS = [
    ("action_category", "attack", "攻击", "一般直接造成伤害的行动"),
    ("action_category", "insight", "灵光", "一般是不直接造成伤害的行动"),
    ("action_category", "equipment", "武备", "附着在角色身上、持续一般为本场战斗；不进入弃牌堆或消耗堆；战斗结束后回到构筑/牌组"),
    ("action_category", "status", "状态", "持续效果、标记、被动状态类行动；具体机制待定"),
    ("action_category", "quest", "任务", "任务、目标、进度类行动；具体机制待定"),
    ("action_category", "story", "剧情", "剧情事件与分支类行动；具体机制待定"),
    ("action_category", "special", "特殊", "不归入其他七类的特殊规则行动；具体机制待定"),
    ("action_category", "assist", "协助者", "协助者类行动；具体机制待定"),
    ("target_mode", "self", "自身", "以施动者自身/所在格为中心，或只进行手牌选择"),
    ("target_mode", "single_enemy", "单体敌方", "选择一个敌方单位为目标"),
    ("target_mode", "cell", "指定格", "选择一个可战斗地格为效果中心/落点"),
    ("cost_kind", "fixed", "固定费用", "固有时为固定数值"),
    ("cost_kind", "x", "X费", "固有时为X；X受费用修正影响"),
    ("damage_type", "normal", "普通", "对本体×1，对护盾×0.5"),
    ("damage_type", "emp", "EMP", "对本体×0.5，对护盾×1"),
    ("source", "card_text", "卡面原文", "直接来自《卡牌与效果.txt》"),
    ("source", "rule", "规则口径", "来自AI交流区最新规则/实现口径"),
    ("source", "inferred", "推补", "本会话按理解补齐，需复核"),
    ("source", "pending", "待补", "缺少足够信息，留有占位/待补项"),
    ("timing", "resolve", "结算时", "行动自身结算阶段按 seq 顺序执行"),
    ("timing", "trigger", "触发", "由事件触发的效果"),
    ("timing", "on_kill", "目标死亡时", "本次攻击使目标死亡时的分支"),
    ("timing", "on_no_kill", "目标未死亡时", "本次攻击未使目标死亡时的分支"),
    ("duration_kind", "instant", "即时", "立即结算，不持续"),
    ("duration_kind", "turn", "本回合", "作用到本回合结束"),
    ("duration_kind", "rounds", "持续回合", "以整轮计数"),
    ("duration_kind", "battle", "本场战斗", "作用到本场战斗结束"),
    ("duration_kind", "permanent", "永久", "规则另有说明的永久效果"),
    ("review_status", "complete", "完整", "关键字段均有卡面/规则依据，无推补或待补"),
    ("review_status", "inferred", "含推补", "已填值但含推补字段，需复核"),
    ("review_status", "pending", "有待补", "存在尚未确定或暂用占位的字段，见 open_items"),
    ("library_scope", "exclusive", "主角专属", "仅指定主角可用"),
    ("library_scope", "shared", "共享", "所有主角共享"),
    ("library_scope", "unassigned", "未指定", "尚未归属到专属/共享库"),
    ("rarity", "common", "普通", "暂定稀有度：普通"),
    ("rarity", "uncommon", "罕见", "暂定稀有度：罕见"),
    ("rarity", "rare", "稀有", "暂定稀有度：稀有"),
    ("rarity", "epic", "史诗", "暂定稀有度：史诗"),
    ("rarity", "legendary", "传说", "暂定稀有度：传说"),
    ("area_center", "target_cell", "目标格中心", "以所选目标格为中心"),
    ("area_center", "target_unit", "目标单位所在格", "以所选目标单位所在格为中心"),
    ("area_center", "actor", "施动者所在格", "以玩家/施动者所在格为中心"),
    ("area_center", "triggering_enemy", "触发攻击的敌人所在格", "逆构触发时以触发者所在格为范围中心"),
    ("trigger_event", "turn_start", "回合开始", "玩家回合开始时"),
    ("trigger_event", "card_played", "打出一张牌", "一张行动被支付并移出手牌时"),
    ("trigger_event", "card_targeted", "选择目标时", "手牌选定目标时"),
    ("trigger_event", "card_resolved", "卡牌结算后", "一张行动结算完成后"),
    ("trigger_event", "unit_died", "单位死亡", "单位死亡时"),
    ("trigger_event", "round_end", "整轮结束", "敌方阶段之后的整轮结算时"),
    ("trigger_event", "enemy_attack_trigger", "敌方攻击段触发", "逆构牌拦截敌方攻击段时"),
    ("keyword_type", "keyword", "关键词", "规则关键词"),
    ("keyword_type", "token", "派生牌", "通常由其他牌生成的牌"),
    ("keyword_type", "archetype", "流派/体系", "流派或构筑体系"),
    ("keyword_type", "effect", "机制", "效果/计数机制"),
    ("keyword_type", "movement", "移动词条", "移动规则词条"),
    ("status_kind", "debuff", "减益", "持续负面状态"),
    ("status_kind", "buff", "增益", "持续正面状态"),
    ("status_kind", "mark", "标记/印记", "施加在目标上的标记"),
    ("status_kind", "marker", "卡牌标记", "施加在牌实例上的标记"),
    ("status_kind", "control", "控制", "影响目标选择等控制效果"),
    ("obstacle_filter", "none", "无遮挡过滤", "范围生成不应用遮挡过滤"),
    ("obstacle_filter", "attack_range", "攻击视线遮挡", "按地图攻击视线遮挡（AttackRange）"),
    ("obstacle_filter", "line_of_sight", "视线遮挡", "按LineOfSight过滤"),
    ("area_shape", "disk", "正六边形半径范围", "以锚点为中心的正六边形（半径N）"),
    ("area_shape", "custom", "自定义形状", "任意六边形集合，用范围资产表达"),
    ("open_item_target_type", "action", "行动", "指向 actions.action_id"),
    ("open_item_target_type", "status", "状态", "指向 status_definitions.status_id"),
    ("open_item_target_type", "variant", "变体", "指向 action_variants.variant_id"),
    ("open_item_target_type", "global", "全局", "不指向单条记录"),
    ("open_item_target_type", "area_template", "范围模板", "指向 area_templates.template_id"),
    ("open_item_priority", "high", "高", "会影响结算或必须由设计决定"),
    ("open_item_priority", "medium", "中", "影响构筑/数值，建议确认"),
    ("open_item_priority", "low", "低", "文案/实现备注"),
    ("open_item_status", "open", "未解决", "待处理"),
    ("open_item_status", "resolved", "已解决", "已补齐"),
    ("movement_trait", "ghost", "幽灵", "可穿过单位但不能停留，仍不能穿越障碍"),
    ("effect_type", "damage_single", "单体伤害", ""),
    ("effect_type", "damage_area", "范围伤害", ""),
    ("effect_type", "move", "移动", ""),
    ("effect_type", "move_with_damage", "移动并逐格伤害", ""),
    ("effect_type", "teleport", "闪现/传送", ""),
    ("effect_type", "draw_cards", "抽牌", ""),
    ("effect_type", "draw_to_hand_size", "补至手牌数", ""),
    ("effect_type", "discard_all_hand", "丢弃全部手牌", ""),
    ("effect_type", "exhaust_hand_cards_by_tag", "消耗带标签的手牌", ""),
    ("effect_type", "exhaust_selected_hand_cards", "消耗所选手牌", ""),
    ("effect_type", "generate_cards", "生成牌", ""),
    ("effect_type", "modify_cost", "费用修正", ""),
    ("effect_type", "block_draw", "禁止抽牌", ""),
    ("effect_type", "gain_time_ruler", "延长时尺", ""),
    ("effect_type", "refund_time_ruler", "返还时尺", ""),
    ("effect_type", "apply_status", "施加状态", ""),
    ("effect_type", "apply_counter_mark", "施加逆构标记", ""),
    ("effect_type", "increase_counter_capacity", "增加准备区容量", ""),
    ("effect_type", "set_disposition", "设置卡牌去向", ""),
    ("effect_type", "set_instance_cost", "设置牌实例固有时", ""),
    ("effect_type", "summon_unit", "召唤单位", ""),
    ("effect_target", "single_enemy", "单体敌方", ""),
    ("effect_target", "area_enemies", "范围内的敌方单位", ""),
    ("effect_target", "units_in_path_cells", "路径经过格内的敌方单位", ""),
    ("effect_target", "self", "自身", ""),
    ("effect_target", "actor", "施动者", ""),
    ("effect_target", "selected_hand_card", "选定的一张手牌", ""),
    ("effect_target", "selected_hand_cards", "选定的多张手牌", ""),
    ("effect_target", "all_hand_cards", "全部手牌", ""),
    ("effect_target", "hand_cards_by_tag", "手牌中符合标签的牌", ""),
    ("effect_target", "card_self", "此牌自身", ""),
    ("effect_target", "target_cell", "目标格", ""),
    ("effect_target", "target_unit", "目标单位", ""),
]


# ---------------------------------------------------------------------------
# 推导与检查
# ---------------------------------------------------------------------------

def compute_review(a):
    pending = a.get("_pending", False) or any(e["source"] == "pending" for e in a["effects"])
    # English names and rarity are first-pass fills and need review for every action.
    inferred_labels = ["英文名", "稀有度"]
    if a["category_source"] == "inferred":
        inferred_labels.append("分类")
    if a["target_mode_source"] == "inferred":
        inferred_labels.append("目标模式")
    if a["range_source"] == "inferred":
        inferred_labels.append("射程")
    if a["area_source"] == "inferred":
        inferred_labels.append("范围模板")
    if any(e["source"] == "inferred" for e in a["effects"]):
        inferred_labels.append("部分效果细节")
    if pending:
        status = "pending"
    elif inferred_labels:
        status = "inferred"
    else:
        status = "complete"
    if pending:
        note = "推补：" + "、".join(inferred_labels) + "；存在待补字段，见 open_items。" if inferred_labels else "存在待补字段，见 open_items。"
    elif status == "inferred":
        note = "推补：" + "、".join(inferred_labels) + "；详见 notes 与 open_items。"
    else:
        note = "无推补字段。"
    return status, note


def validate_source_lines():
    """用源文件核对名称、费用与行号。"""
    assert SOURCE_LINES[0].strip() == "初始时尺为50点"
    for a in ACTIONS:
        line = SOURCE_LINES[a["source_line"] - 1].strip()
        m = SOURCE_CARD_RE.match(line)
        assert m, f"无法解析源文件第{a['source_line']}行: {line}"
        name = m.group("name1") or m.group("name2")
        assert name == a["name_zh"], f"第{a['source_line']}行名称不匹配: {name} != {a['name_zh']}"
        cost = m.group("cost")
        if a["cost_kind"] == "x":
            assert cost == "x", f"{a['name_zh']} 应为X费，源行费用为 {cost}"
            assert a["base_cost"] is None
        else:
            assert cost != "x", f"{a['name_zh']} 应为固定费用，源行费用为 {cost}"
            assert int(cost) == a["base_cost"], f"{a['name_zh']} 费用不匹配: {cost} != {a['base_cost']}"
        assert a["source_text"] == line, f"{a['name_zh']} source_text 与源行不一致"
    for v in ACTION_VARIANTS:
        assert v["source_text"] == SOURCE_LINES[v["source_line"] - 1].strip()
    assert len(ACTIONS) == 29, f"行动数量应为29，实际 {len(ACTIONS)}"
    assert len({a['action_id'] for a in ACTIONS}) == len(ACTIONS)
    assert len({a['name_zh'] for a in ACTIONS}) == len(ACTIONS)
    assert len({a['name_en'] for a in ACTIONS}) == len(ACTIONS)
    action_ids = {a['action_id'] for a in ACTIONS}
    assert set(ACTION_EN_NAMES) == action_ids, "英文名映射与行动 ID 不一致"
    assert set(ACTION_RARITIES) == action_ids, "稀有度映射与行动 ID 不一致"
    for a in ACTIONS:
        assert len(a['action_id']) == 5 and a['action_id'].isdigit(), \
            f"行动 ID 应为 5 位数字: {a['action_id']}"


def validate_references():
    action_ids = {a["action_id"] for a in ACTIONS}
    area_ids = {t["template_id"] for t in AREA_TEMPLATES}
    keyword_ids = {k[0] for k in KEYWORDS}
    status_ids = {s["status_id"] for s in STATUSES}
    variant_ids = {v["variant_id"] for v in ACTION_VARIANTS}
    for a in ACTIONS:
        assert a["effects"], f"{a['action_id']} 没有效果"
        assert [e["seq"] for e in a["effects"]] == list(range(1, len(a["effects"]) + 1)), f"{a['action_id']} 的 seq 不连续"
        if a["area_template_id"] is not None:
            assert a["area_template_id"] in area_ids
        for e in a["effects"]:
            if e.get("generated_action_id") is not None:
                assert e["generated_action_id"] in action_ids
            if e.get("status_id") is not None:
                assert e["status_id"] in status_ids
    for v in ACTION_VARIANTS:
        assert v["base_action_id"] in action_ids
        if v["area_template_id"] is not None:
            assert v["area_template_id"] in area_ids
    for ak in ACTION_KEYWORDS:
        assert ak in action_ids
    for kw in ACTION_KEYWORDS.values():
        for k in kw:
            assert k in keyword_ids
    for item in OPEN_ITEMS:
        assert item["target_type"] in ("action", "status", "variant", "global", "area_template")
        if item["target_type"] == "action":
            assert item["target_id"] in action_ids, item
        elif item["target_type"] == "status":
            assert item["target_id"] in status_ids
        elif item["target_type"] == "variant":
            assert item["target_id"] in variant_ids
        elif item["target_type"] == "area_template":
            assert item["target_id"] in area_ids
    rarity_codes = {d[1] for d in LOOKUPS if d[0] == "rarity"}
    for a in ACTIONS:
        assert a["rarity"] in rarity_codes, f"{a['action_id']} 的稀有度不在 lookup_values: {a['rarity']}"
    print(f"OK: actions={len(ACTIONS)}, effects={sum(len(a['effects']) for a in ACTIONS)}, "
          f"variants={len(ACTION_VARIANTS)}, keywords={len(KEYWORDS)}, "
          f"statuses={len(STATUSES)}, open_items={len(OPEN_ITEMS)}")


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

    validate_source_lines()
    validate_references()

    conn = sqlite3.connect(str(output))
    conn.executescript("PRAGMA foreign_keys = ON;")
    conn.executescript(SCHEMA_PATH.read_text(encoding="utf-8"))

    # lookup_values
    fmt_and_insert(conn, "lookup_values", ["domain", "code", "label_zh", "description"],
                   [(d, c, zh, desc) for d, c, zh, desc in LOOKUPS])

    fmt_and_insert(conn, "area_templates",
                   ["template_id", "name", "shape", "radius", "obstacle_filter", "description", "source", "notes"],
                   [(t["template_id"], t["name"], t["shape"], t["radius"], t["obstacle_filter"],
                     t["description"], t["source"], t["notes"]) for t in AREA_TEMPLATES])

    fmt_and_insert(conn, "keywords",
                   ["keyword_id", "name_zh", "keyword_type", "description", "source"],
                   KEYWORDS)

    # actions
    for a in ACTIONS:
        a["review_status"], a["review_note"] = compute_review(a)
    fmt_and_insert(
        conn, "actions",
        ["action_id", "name_zh", "name_en", "rarity", "source_line", "category", "category_source", "cost_kind", "base_cost",
         "target_mode", "target_mode_source", "range", "range_formula", "range_source",
         "area_template_id", "area_center", "area_source", "exhaust", "movement_traits",
         "play_restriction", "play_restriction_source", "description", "source_text",
         "review_status", "review_note", "library_scope", "owner_hero", "notes"],
        [
            (a["action_id"], a["name_zh"], a["name_en"], a["rarity"], a["source_line"], a["category"], a["category_source"],
             a["cost_kind"], a["base_cost"], a["target_mode"], a["target_mode_source"],
             a["range"], a["range_formula"], a["range_source"], a["area_template_id"],
             a["area_center"], a["area_source"], a["exhaust"], a["movement_traits"],
             a["play_restriction"], a["play_restriction_source"], a["description"],
             a["source_text"], a["review_status"], a["review_note"], a["library_scope"],
             a["owner_hero"], a["notes"])
            for a in ACTIONS
        ],
    )

    # statuses (need actions existing for source_action_id)
    fmt_and_insert(
        conn, "status_definitions",
        ["status_id", "name", "kind", "default_duration_rounds", "stackable", "description",
         "rules_json", "source_action_id", "source", "notes"],
        [(s["status_id"], s["name"], s["kind"], s["default_duration_rounds"], s["stackable"],
          s["description"], s["rules_json"], s["source_action_id"], s["source"], s["notes"])
         for s in STATUSES],
    )

    # effects
    effect_rows = []
    for a in ACTIONS:
        for e in a["effects"]:
            effect_rows.append((
                a["action_id"], e["seq"], e["timing"], e["trigger_event"], e["effect_type"],
                e["target"], e["damage_type"], e["amount_formula"], e["duration_kind"],
                e["duration_rounds"], e["status_id"], e["generated_action_id"], e["condition"],
                e["params_json"], e["source"], e["notes"],
            ))
    fmt_and_insert(
        conn, "action_effects",
        ["action_id", "seq", "timing", "trigger_event", "effect_type", "target",
         "damage_type", "amount_formula", "duration_kind", "duration_rounds", "status_id",
         "generated_action_id", "condition", "params_json", "source", "notes"],
        effect_rows,
    )

    fmt_and_insert(
        conn, "action_keywords", ["action_id", "keyword_id"],
        [(aid, kid) for aid, kids in ACTION_KEYWORDS.items() for kid in kids],
    )

    fmt_and_insert(
        conn, "action_variants",
        ["variant_id", "base_action_id", "name", "suffix_tag", "cost_kind", "base_cost",
         "target_mode", "range_formula", "area_template_id", "area_center", "effect_summary",
         "source_text", "source_line", "source", "notes"],
        [(v["variant_id"], v["base_action_id"], v["name"], v["suffix_tag"], v["cost_kind"],
          v["base_cost"], v["target_mode"], v["range_formula"], v["area_template_id"],
          v["area_center"], v["effect_summary"], v["source_text"], v["source_line"],
          v["source"], v["notes"]) for v in ACTION_VARIANTS],
    )

    fmt_and_insert(conn, "battle_constants",
                   ["constant_id", "name", "value", "unit", "source", "notes"],
                   BATTLE_CONSTANTS)

    fmt_and_insert(conn, "mechanics",
                   ["mechanic_id", "name", "summary", "details", "source", "notes"],
                   [(m["mechanic_id"], m["name"], m["summary"], m["details"], m["source"], m["notes"])
                    for m in MECHANICS])

    fmt_and_insert(conn, "open_items",
                   ["target_type", "target_id", "field_name", "issue", "current_value",
                    "how_to_fill", "priority"],
                   [(o["target_type"], o["target_id"], o["field_name"], o["issue"],
                     o["current_value"], o["how_to_fill"], o["priority"]) for o in OPEN_ITEMS])

    now = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    fmt_and_insert(conn, "schema_meta", ["key", "value"], [
        ("schema_version", "0.2"),
        ("built_at", now),
        ("source_rule_doc", "AI交流区/主控_决策记录.md; AI交流区/00_项目基本设定总览_v0.2.md; AI交流区/战斗会话_规则口径确认_v0.1_20261218.md"),
        ("source_card_doc", "卡牌与效果.txt"),
        ("source_engine", "Packages/com.unfreeze.eternity.battle/Runtime/Core/ActionDefinition.cs"),
        ("source_priority", "主创最新答复 > 主控_决策记录 > 战斗规则口径 > 旧稿"),
        ("card_id_rule", "5-digit text CCNNN: CC = character/library code, NNN = card serial; current data all 01"),
        ("field_upgrade_v0_2", "name split into name_zh/name_en; added rarity; current data provisional"),
    ])

    conn.commit()

    # 完整性检查
    integrity = conn.execute("PRAGMA integrity_check").fetchall()
    assert integrity == [("ok",)], integrity
    fk = conn.execute("PRAGMA foreign_key_check").fetchall()
    assert not fk, f"外键错误: {fk}"

    # 统计
    counts = {}
    for table in ["actions", "action_effects", "action_keywords", "keywords", "area_templates",
                  "status_definitions", "action_variants", "battle_constants", "mechanics",
                  "open_items", "lookup_values"]:
        counts[table] = conn.execute(f"SELECT COUNT(*) FROM {table}").fetchone()[0]
    status_counts = dict(conn.execute("SELECT review_status, COUNT(*) FROM actions GROUP BY review_status").fetchall())
    category_counts = dict(conn.execute("SELECT category, COUNT(*) FROM actions GROUP BY category").fetchall())
    pending_actions = conn.execute(
        "SELECT action_id || ' / ' || name_zh FROM actions WHERE review_status='pending' ORDER BY source_line"
    ).fetchall()
    complete_actions = conn.execute(
        "SELECT action_id || ' / ' || name_zh FROM actions WHERE review_status='complete' ORDER BY source_line"
    ).fetchall()

    report_lines = [
        "Unfreeze the Eternity — test.db 导入报告",
        f"构建时间: {now}",
        f"目标: {output}",
        "",
        "== 行数统计 ==",
    ]
    for k, v in counts.items():
        report_lines.append(f"  {k}: {v}")
    report_lines.append("")
    report_lines.append("== actions.review_status ==")
    for k in ("complete", "inferred", "pending"):
        report_lines.append(f"  {k}: {status_counts.get(k, 0)}")
    report_lines.append("")
    report_lines.append("== actions.category ==")
    for k in ("attack", "insight", "equipment", "status", "quest", "story", "special", "assist"):
        report_lines.append(f"  {k}: {category_counts.get(k, 0)}")
    report_lines.append("")
    report_lines.append("== pending 行动 ==")
    report_lines.extend([f"  {x[0]}" for x in pending_actions] or ["  （无）"])
    report_lines.append("")
    report_lines.append("== complete 行动 ==")
    report_lines.extend([f"  {x[0]}" for x in complete_actions] or ["  （无）"])
    report_lines.append("")
    report_lines.append("== integrity_check ==")
    report_lines.append("  ok")
    report_lines.append("== foreign_key_check ==")
    report_lines.append("  ok")
    report_text = "\n".join(report_lines) + "\n"

    conn.close()
    return report_text


def main():
    parser = argparse.ArgumentParser(description="构建 Unfreeze the Eternity 行动测试库（SQLite）")
    parser.add_argument("--output", default=str(DB_DIR / "test.db"), help="输出数据库路径")
    parser.add_argument("--force", action="store_true", help="覆盖已存在的目标库")
    parser.add_argument("--report", default=None, help="把导入报告写入该 UTF-8 文本文件")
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
    # 控制台输出可能因终端编码显示异常，报告文件为 UTF-8，可优先读取报告。
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(report)


if __name__ == "__main__":
    main()
