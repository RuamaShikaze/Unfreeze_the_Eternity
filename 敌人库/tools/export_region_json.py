#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
把敌人攻击范围模板从 敌人库/test.db 导出为地图包可直接导入的 Region JSON。

用法：
    python 敌人库/tools/export_region_json.py
    python 敌人库/tools/export_region_json.py --db 敌人库/test.db --output-dir 敌人库/regions_export

输出格式对应地图包 RegionDocumentDto（格式版本 1）：
{
  "formatVersion": 1,
  "region": {
    "id": "...", "displayName": "...", "version": 1,
    "kind": "enemy_attack", "anchor": "actor", "obstacleFilter": 1,
    "metadata": [],
    "cells": [{"q": 0, "r": 0, "values": [5], "properties": []}]
  }
}
可在 Unity 区域编辑器的 JSON 导入功能中使用，或作为生成 RegionAsset 的数据源。
"""

from __future__ import annotations

import argparse
import json
import pathlib
import sqlite3
import sys

HERE = pathlib.Path(__file__).resolve().parent
DB_DIR = HERE.parent
DEFAULT_DB = DB_DIR / "test.db"
DEFAULT_OUTPUT_DIR = DB_DIR / "regions_export"

OBSTACLE_FILTER = {
    "none": 0,
    "attack_range": 1,
    "line_of_sight": 2,
}


def main():
    parser = argparse.ArgumentParser(description="导出敌人攻击模板为 Region JSON")
    parser.add_argument("--db", default=str(DEFAULT_DB))
    parser.add_argument("--output-dir", default=str(DEFAULT_OUTPUT_DIR))
    args = parser.parse_args()

    conn = sqlite3.connect(args.db)
    conn.row_factory = sqlite3.Row
    rows = conn.execute(
        "SELECT * FROM enemy_attack_templates ORDER BY template_id").fetchall()
    out_dir = pathlib.Path(args.output_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    written = []
    for row in rows:
        cells = []
        for cell in json.loads(row["cells_json"]):
            cells.append({
                "q": cell["q"],
                "r": cell["r"],
                "values": cell["values"],
                "properties": [],
            })
        document = {
            "formatVersion": 1,
            "region": {
                "id": row["template_id"],
                "displayName": row["name"],
                "version": row["content_version"],
                "kind": "enemy_attack",
                "anchor": row["anchor"],
                "obstacleFilter": OBSTACLE_FILTER[row["obstacle_filter"]],
                "metadata": [],
                "cells": cells,
            },
        }
        path = out_dir / f"{row['template_id']}.json"
        path.write_text(
            json.dumps(document, ensure_ascii=False, indent=2) + "\n",
            encoding="utf-8",
        )
        written.append(path)
    conn.close()

    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    print(f"已导出 {len(written)} 个区域 JSON 到：{out_dir}")
    for path in written:
        print(f"  {path.name}")


if __name__ == "__main__":
    main()
