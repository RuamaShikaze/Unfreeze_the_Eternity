#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
校验 敌人库/test.db（用于手工修改后自查）。
只读，不会改动数据库。

用法：
    python 敌人库/tools/validate_test_db.py
    python 敌人库/tools/validate_test_db.py --db 敌人库/test.db
    python 敌人库/tools/validate_test_db.py --report out.txt
"""

from __future__ import annotations

import argparse
import json
import pathlib
import re
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DEFAULT_DB = HERE.parent / "test.db"

ENUM_CHECKS = [
    ("enemy_attack_templates", "shape", "area_shape"),
    ("enemy_attack_templates", "anchor", "region_anchor"),
    ("enemy_attack_templates", "obstacle_filter", "obstacle_filter"),
    ("enemy_attack_templates", "source", "source"),
    ("enemy_attack_templates", "review_status", "review_status"),
    ("enemies", "tier", "tier"),
    ("enemies", "ai_mode", "ai_mode"),
    ("enemies", "targeting_rule", "targeting_rule"),
    ("enemies", "source", "source"),
    ("enemies", "review_status", "review_status"),
    ("enemy_intents", "source", "source"),
    ("enemy_intents", "review_status", "review_status"),
    ("enemy_intent_steps", "step_type", "step_type"),
    ("enemy_intent_steps", "damage_type", "damage_type"),
    ("enemy_intent_steps", "move_rule", "move_rule"),
    ("enemy_intent_steps", "duration_kind", "duration_kind"),
    ("enemy_intent_steps", "buff_type", "buff_type"),
    ("enemy_intent_steps", "source", "source"),
    ("enemy_ai_rules", "condition", "ai_condition"),
    ("enemy_ai_rules", "source", "source"),
    ("mechanics", "source", "source"),
    ("open_items", "target_type", "open_item_target_type"),
    ("open_items", "priority", "open_item_priority"),
    ("open_items", "status", "open_item_status"),
]


def hex_distance(q: int, r: int) -> int:
    return (abs(q) + abs(r) + abs(q + r)) // 2


def hex_disk(radius: int) -> set[tuple[int, int]]:
    return {
        (q, r)
        for q in range(-radius, radius + 1)
        for r in range(-radius, radius + 1)
        if hex_distance(q, r) <= radius
    }


def main():
    parser = argparse.ArgumentParser(description="校验敌人库 test.db")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--report", default=None)
    args = parser.parse_args()

    db_path = pathlib.Path(args.db)
    if not db_path.exists():
        raise SystemExit(f"数据库不存在：{db_path}")
    conn = sqlite3.connect(str(db_path))
    conn.row_factory = sqlite3.Row
    errors: list[str] = []
    warnings: list[str] = []
    info: list[str] = []

    integrity = [r[0] for r in conn.execute("PRAGMA integrity_check").fetchall()]
    if integrity != ["ok"]:
        errors.append(f"integrity_check 失败: {integrity}")
    fk = conn.execute("PRAGMA foreign_key_check").fetchall()
    if fk:
        errors.append(f"foreign_key_check 失败: {[tuple(r) for r in fk]}")

    lookup: dict[tuple[str, str], str] = {}
    for r in conn.execute("SELECT domain, code, label_zh FROM lookup_values"):
        key = (r["domain"], r["code"])
        if key in lookup:
            errors.append(f"lookup_values 重复: {key}")
        lookup[key] = r["label_zh"]

    # 1) 枚举值必须存在于 lookup_values
    for table, column, domain in ENUM_CHECKS:
        rows = conn.execute(
            f"SELECT DISTINCT {column} FROM {table} WHERE {column} IS NOT NULL"
        ).fetchall()
        for r in rows:
            value = r[0]
            if (domain, value) not in lookup:
                errors.append(
                    f"{table}.{column}='{value}' 缺少 lookup_values({domain})"
                )

    # 2) 敌人本体
    enemies = {r["enemy_id"]: r for r in conn.execute("SELECT * FROM enemies")}
    for e in enemies.values():
        if not re.fullmatch(r"\d{4}", e["enemy_id"]):
            errors.append(
                f"敌人 ID '{e['enemy_id']}' 不符合4位数字规则（前2位阶段+后2位编号，如 0101）"
            )
        if e["max_hp"] is None or e["max_hp"] <= 0:
            errors.append(f"敌人 {e['enemy_id']} max_hp 非正: {e['max_hp']}")
        if e["move_budget"] is not None and e["move_budget"] < 0:
            errors.append(f"敌人 {e['enemy_id']} move_budget 为负")
        if e["aggro_distance"] is None or e["aggro_distance"] < 0:
            errors.append(f"敌人 {e['enemy_id']} aggro_distance 非法")
        traits = [x.strip() for x in (e["movement_traits"] or "").split(",") if x.strip()]
        for trait in traits:
            if ("movement_trait", trait) not in lookup:
                errors.append(
                    f"敌人 {e['enemy_id']} movement_traits 非法: {trait}"
                )
        if e["ai_mode"] not in ("weighted_random", "priority", "sequence"):
            errors.append(f"敌人 {e['enemy_id']} ai_mode 非法: {e['ai_mode']}")
        if e["speed"] is None:
            errors.append(f"敌人 {e['enemy_id']} 缺少 speed")

    # 3) 意图与步骤
    intents = {r["intent_id"]: r for r in conn.execute("SELECT * FROM enemy_intents")}
    steps_by_intent: dict[str, list[sqlite3.Row]] = {}
    for s in conn.execute("SELECT * FROM enemy_intent_steps ORDER BY intent_id, seq"):
        steps_by_intent.setdefault(s["intent_id"], []).append(s)
    for intent_id in intents:
        steps = steps_by_intent.get(intent_id, [])
        if not steps:
            errors.append(f"意图 {intent_id} 没有任何步骤")
            continue
        seqs = [s["seq"] for s in steps]
        if seqs != list(range(1, len(seqs) + 1)):
            errors.append(f"意图 {intent_id} 的步骤 seq 不连续: {seqs}")

    template_ids = {
        r["template_id"] for r in conn.execute("SELECT template_id FROM enemy_attack_templates")
    }
    for intent_id, steps in steps_by_intent.items():
        for s in steps:
            tid = s["step_type"]
            if tid == "attack":
                if not s["area_template_id"]:
                    errors.append(f"攻击步骤 {intent_id}#{s['seq']} 缺少 area_template_id")
                elif s["area_template_id"] not in template_ids:
                    errors.append(
                        f"攻击步骤 {intent_id}#{s['seq']} 引用不存在的模板 "
                        f"{s['area_template_id']}"
                    )
                if not s["damage_type"]:
                    errors.append(f"攻击步骤 {intent_id}#{s['seq']} 缺少 damage_type")
            elif tid == "move":
                if not s["move_rule"]:
                    errors.append(f"移动步骤 {intent_id}#{s['seq']} 缺少 move_rule")
            elif tid in ("gain_shield", "self_buff"):
                if not s["amount_formula"]:
                    errors.append(f"{tid} 步骤 {intent_id}#{s['seq']} 缺少 amount_formula")
                if not s["duration_kind"]:
                    errors.append(f"{tid} 步骤 {intent_id}#{s['seq']} 缺少 duration_kind")
                if s["duration_kind"] == "rounds" and not s["duration_rounds"]:
                    errors.append(
                        f"{tid} 步骤 {intent_id}#{s['seq']} duration_kind=rounds 但无 duration_rounds"
                    )
                if tid == "self_buff" and not s["buff_type"]:
                    errors.append(f"self_buff 步骤 {intent_id}#{s['seq']} 缺少 buff_type")
            else:
                errors.append(f"未知 step_type: {tid}")
            _check_json_object(s["params_json"], f"步骤 {intent_id}#{s['seq']}", errors)

    attack_intents = {
        iid for iid, steps in steps_by_intent.items()
        if any(s["step_type"] == "attack" for s in steps)
    }

    # 4) 攻击模板与逐格数据
    for t in conn.execute("SELECT * FROM enemy_attack_templates"):
        template_id = t["template_id"]
        if t["range"] is None or t["range"] < 0:
            errors.append(f"模板 {template_id} range 非法: {t['range']}")
        try:
            center = json.loads(t["attack_center"])
        except Exception as exc:
            errors.append(f"模板 {template_id} attack_center 不是合法 JSON: {exc}")
            center = None
        if center is not None:
            if not isinstance(center, dict) or set(center.keys()) != {"q", "r"} \
                    or not isinstance(center.get("q"), int) \
                    or not isinstance(center.get("r"), int):
                errors.append(f"模板 {template_id} attack_center 结构非法: {center}")
        try:
            cells = json.loads(t["cells_json"])
        except Exception as exc:
            errors.append(f"模板 {template_id} cells_json 不是合法 JSON: {exc}")
            continue
        if not isinstance(cells, list) or not cells:
            errors.append(f"模板 {template_id} cells_json 必须是非空数组")
            continue
        seen: set[tuple[int, int]] = set()
        for cell in cells:
            if not isinstance(cell, dict) or set(cell.keys()) != {"q", "r", "values"}:
                errors.append(f"模板 {template_id} 单元格字段异常: {cell}")
                continue
            q, r, values = cell["q"], cell["r"], cell["values"]
            if not isinstance(q, int) or not isinstance(r, int):
                errors.append(f"模板 {template_id} 坐标非整数: {cell}")
                continue
            key = (q, r)
            if key in seen:
                errors.append(f"模板 {template_id} 重复单元格: {key}")
            seen.add(key)
            if not isinstance(values, list) or not values:
                errors.append(f"模板 {template_id} 单元格 {key} values 必须非空")
            else:
                for value in values:
                    if not isinstance(value, (int, float)) or value <= 0:
                        errors.append(
                            f"模板 {template_id} 单元格 {key} 数值必须为正数: {value}"
                        )
        if isinstance(center, dict) and isinstance(center.get("q"), int) \
                and isinstance(center.get("r"), int):
            if (center["q"], center["r"]) not in seen:
                errors.append(
                    f"模板 {template_id} attack_center {center} 不在 cells_json 中"
                )
        if t["shape"] == "disk" and t["radius"] is not None:
            expected = hex_disk(t["radius"])
            if seen != expected:
                errors.append(
                    f"模板 {template_id} disk 半径 {t['radius']} 与 cells 不一致: "
                    f"缺 {sorted(expected - seen)[:5]} 多 {sorted(seen - expected)[:5]}"
                )
    move_step_count = conn.execute(
        "SELECT COUNT(*) FROM enemy_intent_steps WHERE step_type = 'move'"
    ).fetchone()[0]
    if move_step_count:
        warnings.append(
            f"意图步骤中有 {move_step_count} 条 move；enemyai 规划器会自行生成移动，"
            "当前测试数据约定不写 move 步骤"
        )

    # 5) AI 规则
    rules = list(conn.execute("SELECT * FROM enemy_ai_rules ORDER BY rule_id"))
    for r in rules:
        if r["enemy_id"] not in enemies:
            errors.append(f"AI 规则 {r['rule_id']} 引用不存在敌人 {r['enemy_id']}")
        if r["intent_id"] not in intents:
            errors.append(f"AI 规则 {r['rule_id']} 引用不存在意图 {r['intent_id']}")
        if not r["weight"] or r["weight"] <= 0:
            errors.append(f"AI 规则 {r['rule_id']} weight 必须为正")
        if r["cooldown_rounds"] is None or r["cooldown_rounds"] < 0:
            errors.append(f"AI 规则 {r['rule_id']} cooldown_rounds 非法")
        if (r["min_hp_pct"] is not None and r["max_hp_pct"] is not None
                and r["min_hp_pct"] > r["max_hp_pct"]):
            errors.append(f"AI 规则 {r['rule_id']} HP 百分比区间反了")
        if (r["max_uses_per_battle"] is not None
                and r["max_uses_per_battle"] <= 0):
            errors.append(f"AI 规则 {r['rule_id']} max_uses_per_battle 必须为正")
        params = None
        if r["condition_params_json"] not in (None, ""):
            try:
                params = json.loads(r["condition_params_json"])
            except Exception as exc:
                errors.append(f"AI 规则 {r['rule_id']} condition_params_json 非法: {exc}")
            if params is not None and not isinstance(params, dict):
                errors.append(f"AI 规则 {r['rule_id']} condition_params_json 不是对象")
        cond = r["condition"]
        if cond in ("self_shield_at_most", "self_shield_at_least"):
            if not isinstance(params, dict) or not isinstance(params.get("value"), (int, float)):
                errors.append(
                    f"AI 规则 {r['rule_id']} 条件 {cond} 需要 condition_params_json.value 数值"
                )
        elif cond == "target_has_status":
            if not isinstance(params, dict) or not params.get("status_id"):
                errors.append(
                    f"AI 规则 {r['rule_id']} 条件 target_has_status 需要 status_id"
                )
        elif cond == "round_at_least":
            if not isinstance(params, dict) or not isinstance(params.get("round"), int):
                errors.append(
                    f"AI 规则 {r['rule_id']} 条件 round_at_least 需要 round 整数"
                )
        elif cond in ("target_in_attack_region", "target_outside_attack_region"):
            if r["intent_id"] not in attack_intents:
                errors.append(
                    f"AI 规则 {r['rule_id']} 条件 {cond} 但意图 {r['intent_id']} 没有攻击步骤"
                )

    for enemy_id in enemies:
        enabled = [r for r in rules if r["enemy_id"] == enemy_id and r["enabled"] == 1]
        if not enabled:
            errors.append(f"敌人 {enemy_id} 没有启用的 AI 规则")
        elif not any(r["intent_id"] in attack_intents for r in enabled):
            warnings.append(f"敌人 {enemy_id} 没有可攻击的可用意图")

    # 6) 意图/敌方移动与移动力
    for enemy_id, e in enemies.items():
        enemy_rules = [r for r in rules if r["enemy_id"] == enemy_id and r["enabled"] == 1]
        intent_ids_for_enemy = {r["intent_id"] for r in enemy_rules}
        has_move = any(
            s["step_type"] == "move"
            for iid in intent_ids_for_enemy
            for s in steps_by_intent.get(iid, [])
        )
        if has_move and not e["move_budget"]:
            warnings.append(
                f"敌人 {enemy_id} 有移动步骤但 move_budget=0"
            )

    # 7) 未被规则引用的意图
    used_intents = {r["intent_id"] for r in rules}
    for iid in intents:
        if iid not in used_intents:
            info.append(f"意图 {iid} 当前没有被任何 AI 规则引用")

    # 8) open_items 引用检查
    for o in conn.execute("SELECT * FROM open_items"):
        tt = o["target_type"]
        if tt == "enemy" and o["target_id"] and o["target_id"] not in enemies:
            errors.append(f"open_item #{o['item_id']} 引用不存在敌人 {o['target_id']}")
        if tt == "intent" and o["target_id"] and o["target_id"] not in intents:
            errors.append(f"open_item #{o['item_id']} 引用不存在意图 {o['target_id']}")
        if tt == "attack_template" and o["target_id"] and o["target_id"] not in template_ids:
            errors.append(
                f"open_item #{o['item_id']} 引用不存在模板 {o['target_id']}"
            )
        if tt in ("global", "engine_gap") and o["target_id"] is not None:
            warnings.append(
                f"open_item #{o['item_id']} 是 {tt} 但仍有 target_id={o['target_id']}"
            )

    # 9) mechanics
    for m in conn.execute("SELECT * FROM mechanics"):
        if not m["summary"] or not m["details"]:
            errors.append(f"mechanics {m['mechanic_id']} summary/details 为空")

    # 10) 视图可查询性
    for view in ("v_enemies_overview", "v_enemy_intents", "v_enemy_intent_steps",
                 "v_enemy_ai_rules", "v_attack_templates", "v_open_items"):
        try:
            conn.execute(f"SELECT * FROM {view} LIMIT 1").fetchall()
        except Exception as exc:
            errors.append(f"视图 {view} 查询失败: {exc}")

    # 行数摘要
    for table in ("enemies", "enemy_intents", "enemy_intent_steps", "enemy_ai_rules",
                  "enemy_attack_templates", "mechanics", "open_items", "lookup_values"):
        count = conn.execute(f"SELECT COUNT(*) FROM {table}").fetchone()[0]
        info.append(f"{table}: {count}")

    conn.close()

    report_lines = [
        "敌人库 test.db 校验报告",
        f"数据库: {db_path}",
        "",
        f"错误 {len(errors)} 条，警告 {len(warnings)} 条。",
    ]
    if errors:
        report_lines += ["", "== 错误 =="] + [f"- {x}" for x in errors]
    if warnings:
        report_lines += ["", "== 警告 =="] + [f"- {x}" for x in warnings]
    if info:
        report_lines += ["", "== 信息 =="] + [f"- {x}" for x in info]
    report = "\n".join(report_lines) + "\n"
    if args.report:
        path = pathlib.Path(args.report)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(report, encoding="utf-8")
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(report)
    if errors:
        raise SystemExit(1)


def _check_json_object(text, label, errors):
    if text in (None, ""):
        return
    try:
        value = json.loads(text)
    except Exception as exc:
        errors.append(f"{label} params_json 非法: {exc}")
        return
    if not isinstance(value, dict):
        errors.append(f"{label} params_json 不是对象")


if __name__ == "__main__":
    main()
