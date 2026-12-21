# Changelog

## 0.2.0

- 枚举字段改为下拉选择：值来自 `lookup_values`，显示中文标签和代码；未知值保留为“未登记”选项。覆盖 `category`、`target_mode`、`cost_kind`、`rarity`、`source`、`review_status`、`library_scope`、`effect_type`、`trigger_event`、`timing`、`damage_type`、`area_center` 等字段。
- 外键字段提供选择器，并在右侧提供 `→` 按钮跳转到引用记录（行动、状态、关键词、范围模板）。
- `actions` 记录增加「字段 / 关联数据」页：可查看该行动的效果、关键词、待办事项，并可直接打开对应表或新增带预填关联字段的记录。
- 关联导航使用字段级精确筛选（如 `action_id = 01001`、`target_type = action AND target_id = 01001`），与搜索框可组合；搜索栏显示筛选条件并可单独清除。
- 操作消息区分成功/错误：切换记录、表、分页或编辑字段时会清除旧的 Info 提示，错误/警告保留到下一次操作。
- 记录操作按钮统一到同一行；没有选中记录时保存/删除/重置禁用，新增仍可用。

## 0.1.1

- 字段显示改为中文名 + 原始列名，例如 `行动 ID（action_id）`；主键 / 非空 / 隐藏标记也用中文显示。
- 原始列名继续用于 SQL、搜索、查找和写入；未登记的新列自动回退显示原始列名。
- 字段区标签宽度调整以容纳中英文标签，窗口最小宽度同步调整。

## 0.1.0

- Added the Card Database editor window (`Tools > Unfreeze the Eternity > Card Database`).
- Explicit CRUD for every normal column of every table, with primary-key identity, search across all fields and 100-row pages.
- Added read-only handling for views, read-only connections and tables without a primary key.
- Added `SqliteDatabase` wrapper (P/Invoke over bundled SQLite 3.53.1 x64): schema introspection, parameterized queries, Insert/Update/Delete.
- Added Chinese/UTF-16-safe SQLite access and NULL/empty-string distinction in the editor.
