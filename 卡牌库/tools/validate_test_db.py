#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
校验 卡牌库/test.db（用于手工修改后自查）。
只读，不会改动数据库。

用法：
    python 卡牌库/tools/validate_test_db.py
    python 卡牌库/tools/validate_test_db.py --db 卡牌库/test.db
    python 卡牌库/tools/validate_test_db.py --report out.txt
"""

from __future__ import annotations

import argparse
import pathlib
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DEFAULT_DB = HERE.parent / "test.db"

ENUM_CHECKS = [
    # (table, column, lookup domain)
    ("actions", "category", "action_category"),
    ("actions", "target_mode", "target_mode"),
    ("actions", "cost_kind", "cost_kind"),
    ("actions", "area_center", "area_center"),
    ("actions", "review_status", "review_status"),
    ("actions", "library_scope", "library_scope"),
    ("actions", "rarity", "rarity"),
    ("actions", "category_source", "source"),
    ("actions", "target_mode_source", "source"),
    ("actions", "range_source", "source"),
    ("actions", "area_source", "source"),
    ("actions", "play_restriction_source", "source"),
    ("action_effects", "timing", "timing"),
    ("action_effects", "trigger_event", "trigger_event"),
    ("action_effects", "effect_type", "effect_type"),
    ("action_effects", "target", "effect_target"),
    ("action_effects", "damage_type", "damage_type"),
    ("action_effects", "duration_kind", "duration_kind"),
    ("action_effects", "source", "source"),
    ("area_templates", "shape", "area_shape"),
    ("area_templates", "obstacle_filter", "obstacle_filter"),
    ("area_templates", "source", "source"),
    ("status_definitions", "kind", "status_kind"),
    ("status_definitions", "source", "source"),
    ("keywords", "keyword_type", "keyword_type"),
    ("keywords", "source", "source"),
    ("action_variants", "source", "source"),
    ("battle_constants", "source", "source"),
    ("mechanics", "source", "source"),
    ("open_items", "target_type", "open_item_target_type"),
    ("open_items", "priority", "open_item_priority"),
    ("open_items", "status", "open_item_status"),
]


def main():
    parser = argparse.ArgumentParser(description="校验卡牌库 test.db")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--report", default=None)
    args = parser.parse_args()

    db_path = pathlib.Path(args.db)
    if not db_path.exists():
        raise SystemExit(f"数据库不存在：{db_path}")
    conn = sqlite3.connect(str(db_path))
    conn.row_factory = sqlite3.Row
    errors = []
    warnings = []
    info = []

    integrity = [r[0] for r in conn.execute("PRAGMA integrity_check").fetchall()]
    if integrity != ["ok"]:
        errors.append(f"integrity_check 失败: {integrity}")
    fk = conn.execute("PRAGMA foreign_key_check").fetchall()
    if fk:
        errors.append(f"foreign_key_check 失败: {[tuple(r) for r in fk]}")

    # 表/视图存在性
    objects = {r[0] for r in conn.execute("SELECT name FROM sqlite_master WHERE type IN ('table','view')").fetchall()}
    required = {
        "actions", "action_effects", "action_keywords", "keywords", "area_templates",
        "status_definitions", "action_variants", "battle_constants", "mechanics",
        "open_items", "lookup_values", "schema_meta",
        "v_actions_overview", "v_action_effects", "v_action_keywords", "v_open_items",
    }
    missing = required - objects
    if missing:
        errors.append(f"缺少表/视图: {sorted(missing)}")

    # 枚举值必须在 lookup_values 中
    for table, column, domain in ENUM_CHECKS:
        rows = conn.execute(
            f"SELECT DISTINCT {column} FROM {table} WHERE {column} IS NOT NULL"
        ).fetchall()
        for (value,) in rows:
            found = conn.execute(
                "SELECT 1 FROM lookup_values WHERE domain=? AND code=?", (domain, value)
            ).fetchone()
            if not found:
                errors.append(f"{table}.{column} 的值 '{value}' 不在 lookup_values(domain='{domain}')")

    # 每张行动必须有连续的效果序号
    for row in conn.execute("SELECT action_id, name_zh FROM actions ORDER BY action_id"):
        aid = row["action_id"]
        seqs = [r[0] for r in conn.execute(
            "SELECT seq FROM action_effects WHERE action_id=? ORDER BY seq", (aid,)
        ).fetchall()]
        if not seqs:
            errors.append(f"行动 {aid}({row['name_zh']}) 没有 action_effects 记录")
        elif seqs != list(range(1, len(seqs) + 1)):
            errors.append(f"行动 {aid}({row['name_zh']}) 的效果 seq 不是 1..N: {seqs}")

    # 引用完整性（除 FK 外的业务引用）
    action_ids = {r[0] for r in conn.execute("SELECT action_id FROM actions").fetchall()}
    status_ids = {r[0] for r in conn.execute("SELECT status_id FROM status_definitions").fetchall()}
    area_ids = {r[0] for r in conn.execute("SELECT template_id FROM area_templates").fetchall()}
    variant_ids = {r[0] for r in conn.execute("SELECT variant_id FROM action_variants").fetchall()}
    keyword_ids = {r[0] for r in conn.execute("SELECT keyword_id FROM keywords").fetchall()}
    for r in conn.execute(
        "SELECT action_id, seq, generated_action_id, status_id FROM action_effects "
        "WHERE generated_action_id IS NOT NULL OR status_id IS NOT NULL"
    ):
        if r["generated_action_id"] is not None and r["generated_action_id"] not in action_ids:
            errors.append(f"action_effects({r['action_id']}#{r['seq']}).generated_action_id 引用不存在: {r['generated_action_id']}")
        if r["status_id"] is not None and r["status_id"] not in status_ids:
            errors.append(f"action_effects({r['action_id']}#{r['seq']}).status_id 引用不存在: {r['status_id']}")
    for r in conn.execute("SELECT action_id, keyword_id FROM action_keywords"):
        if r["action_id"] not in action_ids:
            errors.append(f"action_keywords 引用不存在行动: {r['action_id']}")
        if r["keyword_id"] not in keyword_ids:
            errors.append(f"action_keywords 引用不存在关键词: {r['keyword_id']}")
    for r in conn.execute("SELECT action_id, area_template_id FROM actions WHERE area_template_id IS NOT NULL"):
        if r["area_template_id"] not in area_ids:
            errors.append(f"actions({r['action_id']}).area_template_id 引用不存在: {r['area_template_id']}")
    for r in conn.execute("SELECT variant_id, base_action_id, area_template_id FROM action_variants"):
        if r["base_action_id"] not in action_ids:
            errors.append(f"action_variants({r['variant_id']}).base_action_id 引用不存在: {r['base_action_id']}")
        if r["area_template_id"] is not None and r["area_template_id"] not in area_ids:
            errors.append(f"action_variants({r['variant_id']}).area_template_id 引用不存在: {r['area_template_id']}")
    for r in conn.execute(
        "SELECT status_id, source_action_id FROM status_definitions WHERE source_action_id IS NOT NULL"
    ):
        if r["source_action_id"] not in action_ids:
            errors.append(f"status_definitions({r['status_id']}).source_action_id 引用不存在: {r['source_action_id']}")
    for r in conn.execute("SELECT item_id, target_type, target_id FROM open_items"):
        if r["target_type"] == "action" and r["target_id"] not in action_ids:
            errors.append(f"open_items#{r['item_id']} 引用不存在行动: {r['target_id']}")
        if r["target_type"] == "status" and r["target_id"] not in status_ids:
            errors.append(f"open_items#{r['item_id']} 引用不存在状态: {r['target_id']}")
        if r["target_type"] == "variant" and r["target_id"] not in variant_ids:
            errors.append(f"open_items#{r['item_id']} 引用不存在变体: {r['target_id']}")
        if r["target_type"] == "area_template" and r["target_id"] not in area_ids:
            errors.append(f"open_items#{r['item_id']} 引用不存在范围模板: {r['target_id']}")

    # 统计信息
    info.append("== 行数 ==")
    for table in ("actions", "action_effects", "keywords", "action_keywords", "area_templates",
                  "status_definitions", "action_variants", "battle_constants", "mechanics",
                  "open_items", "lookup_values"):
        n = conn.execute(f"SELECT COUNT(*) FROM {table}").fetchone()[0]
        info.append(f"  {table}: {n}")
    info.append("== 校核状态 ==")
    for row in conn.execute(
        "SELECT review_status, COUNT(*) FROM actions GROUP BY review_status ORDER BY review_status"
    ):
        info.append(f"  {row['review_status']}: {row['COUNT(*)']}")
    pending = conn.execute(
        "SELECT action_id, name_zh FROM actions WHERE review_status='pending' ORDER BY source_line"
    ).fetchall()
    info.append("== 待补行动 ==")
    info.extend([f"  {r['action_id']} / {r['name_zh']}" for r in pending] or ["  （无）"])
    open_count = conn.execute("SELECT COUNT(*) FROM open_items WHERE status='open'").fetchone()[0]
    info.append(f"== 未解决 open_items: {open_count} ==")

    lines = []
    lines.extend(info)
    lines.append("")
    lines.append("== 错误 ==")
    lines.extend([f"  {e}" for e in errors] or ["  （无）"])
    lines.append("== 警告 ==")
    lines.extend([f"  {w}" for w in warnings] or ["  （无）"])
    report = "\n".join(lines) + "\n"

    conn.close()
    if args.report:
        p = pathlib.Path(args.report)
        if not p.is_absolute():
            p = (pathlib.Path.cwd() / p).resolve()
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(report, encoding="utf-8")
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(report)
    if errors:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
