# Card Database Editor（com.unfreeze.eternity.carddb）

Unity Editor 小插件：打开 [卡牌库 test.db](../../../卡牌库/test.db)，对库中**每张表的所有字段**做显式的新增 / 读取 / 修改 / 删除。

> 注意：本插件只写 SQLite。游戏运行时不直接读取 SQLite；修改后如何进入游戏见 2.6。

- 包版本：0.2.0
- 分类字段下拉：读取 `lookup_values` 的 `action_category` 域，当前含 attack / insight / equipment / status / quest / story / special / assist。
- 目标：Unity 2022.3，Editor 专用（Windows x64）
- 依赖：无（随包附带 SQLite 3.53.1 的 x64 原生库 `Editor/Plugins/x86_64/sqlite3.dll`）
- 入口：`Tools > Unfreeze the Eternity > Card Database`

## 1. 打开与连接

1. 打开菜单 `Tools > Unfreeze the Eternity > Card Database`。
2. 默认路径会指向工作区的 `卡牌库/test.db`（即 Unity 工程目录上一级的 `卡牌库/test.db`）；也可以在上方输入路径或点『浏览…』。
3. 勾选『只读』后点『打开/重新打开』可以只读浏览；不勾选则可写。
4. 打开后左侧列出数据库里的全部表和视图，右侧显示字段、记录、当前记录的编辑区。
5. 连接参数会记在 EditorPrefs；表结构变化后可点『刷新结构』。

如果路径不存在，插件会报错而不会自动新建数据库。当前牌效果以 `卡牌库/test.db` 为权威源；`tools/build_test_db.py` 是内嵌源数据已落后的历史脚本，不要直接用它覆盖现有库。若把 Unity 工程移动到其它机器，默认路径可能失效，用『浏览…』重新选择即可（路径会被记住）。

## 2. 功能

### 2.1 读取

- 左侧选择表或视图，右侧显示前 100 条记录，可分页。
- 搜索框会在**当前对象的所有字段**中按子串查找（英文不区分大小写），使用参数化 SQL，支持组合主键表。
- 选择一条记录后，右侧按表的列顺序显示全部字段；视图同样显示全部字段但只读。
- 字段名显示为「中文名（原始列名）」（如 `行动 ID（action_id）`）；主键、非空、隐藏标记也用中文显示。原始列名仍用于 SQL、搜索、查找和写入；未登记的新列回退显示原始列名。

### 2.2 新增 / 修改 / 删除

- **新增**：点击记录编辑区工具栏的『新增』，按列填完字段后『插入记录』。新记录的简单默认值会自动预填（如 `status='open'`）；`INTEGER PRIMARY KEY` 留空会由 SQLite 自动分配。带默认生成的列、隐藏列只读且不参与写入。
- **修改**：选中记录，修改任意字段（包括主键字段），点击『保存修改』。更新语句用**加载时记录的原主键值**定位，所以修改主键本身也是安全的。
- **删除**：点击『删除记录』并二次确认。
- **NULL 与空字符串**：每个可空字段左侧有 `NULL` 勾选；勾选表示写入 SQL `NULL`，不勾选但文本为空表示空字符串 `""`。NOT NULL 列和普通主键列的 `NULL` 勾选被禁用。
- **重置**：放弃当前未保存修改，重新读取这一行。
- 有未保存修改时，切换记录、切换表、翻页、搜索、刷新、打开/关闭数据库都会弹出确认；标题带 `*`。
- 所有写操作立即提交到 SQLite 文件（无内存事务缓冲，插件不提供撤销）；建议先备份数据库文件。
- 主键字段、NOT NULL、类型约束或外键导致的数据库错误会原样显示；本插件会开启 `PRAGMA foreign_keys = ON`。

### 2.3 类型

字段按声明类型转换后再绑定：

| 声明类型（包含） | 写入方式 |
|---|---|
| `INT*` | 解析为 64 位整数 |
| `REAL` / `FLOA` / `DOUB` | 解析为浮点数（英语小数点） |
| `CHAR` / `CLOB` / `TEXT` | 原样文本 |
| `BLOB` | Base64 文本解码为字节；显示时也为 Base64 |
| `NUMERIC` / `DECIMAL` / 无声明类型 | 先试整数，再试浮点，否则文本 |

JSON 文本字段（`*_json`）用多行文本框显示，保存时作为普通文本。每列的中文名、原始列名、类型、主键、非空、隐藏标记和默认值在字段标签与鼠标悬停提示中可见。

### 2.4 只读情况

- 视图（`sqlite_master.type='view'`）只读，不显示新增/修改/删除入口。
- 以只读方式打开的数据库只读。
- 没有显式主键的普通表当前也按只读处理（避免 `UPDATE/DELETE` 影响多行）。
- 隐藏 / 生成列只读，不参与写入。

### 2.5 枚举、外键与关联数据

- **枚举字段**：`category`、`target_mode`、`cost_kind`、`rarity`、`source`、`review_status`、`library_scope`、`effect_type`、`trigger_event`、`timing`、`damage_type`、`area_center` 等字段按 `lookup_values` 域显示下拉选择；下拉项显示中文标签和代码，未登记的值保留（显示为「未登记」）。
- **外键字段**：`action_id`、`generated_action_id`、`status_id`、`keyword_id`、`area_template_id`、`base_action_id`、`source_action_id` 等字段显示为引用选择器；右侧 `→` 按钮可直接打开引用记录。
- **行动关联数据**：在 `actions` 表选中记录后，右侧出现「字段 / 关联数据」切换页。关联页显示该行动的效果、关键词和待办事项，并提供：
  - 『打开表』：切换到子表并应用字段级筛选；
  - 『新增』：打开子表新增记录并预填 `action_id`（待办事项同时预填 `target_type=action`、`target_id`）。
- **字段级筛选**：关联导航产生的筛选显示在搜索框下方，例如 `行动 ID = 01001`；可与上方全字段搜索组合，并可单独清除。导航到子表后，页面标题会显示「筛选后」。
- **操作消息**：成功提示会在切换记录/表、分页、搜索或编辑字段时清除；错误/警告保留到下一次操作或切换上下文。

### 2.6 修改如何进入游戏（重要）

本插件修改的是 `卡牌库/test.db`；Unity 运行时使用的是 `com.unfreeze.eternity.cards` 里的生成元数据和手写 `ActionDefinition`，不是 SQLite。

- **展示/元数据修改**（名称、稀有度、描述、费用、目标模式、射程等）：改完 DB 后运行 [generate_runtime_catalog.py](../../../卡牌库/tools/generate_runtime_catalog.py)，等待 Unity 重新编译，然后退出并重新进入 PlayMode。当前生成物在 [GeneratedCardMetadata.g.cs](../com.unfreeze.eternity.cards/Runtime/Content/GeneratedCardMetadata.g.cs)。
- **战斗效果修改**（`action_effects`）：当前全部 56 张牌的 `ActionDefinition` 是 [ActionCatalog.cs](../com.unfreeze.eternity.cards/Runtime/ActionCatalog.cs) 与 [ActionCatalog.NewCards.cs](../com.unfreeze.eternity.cards/Runtime/ActionCatalog.NewCards.cs) 里手写的组合。`timing`/`trigger_event`/`condition`/`duration`/`repeat` 会由 [generate_runtime_catalog.py](../../../卡牌库/tools/generate_runtime_catalog.py) 生成到 `EffectSchedules`；改这些字段后需重新运行生成器并等 Unity 重编译。效果类型、数值和其他参数组合仍只改 SQLite 不会自动改变战斗行为，需要同步修改 `ActionCatalog.cs`。
- **当前没有仅目录行动**：56 张牌都有 `ActionDefinition`；以后新增的行动若要进入战斗，仍需在 `ActionCatalog.cs` / `ActionCatalog.NewCards.cs` 增加组合。
- 当前 `test.db` 是牌效果的权威源；[build_test_db.py](../../../卡牌库/tools/build_test_db.py) 的内嵌源数据已落后，不要直接 `--force` 重建覆盖它。

## 3. 代码 API

命名空间：`Unfreeze.Eternity.CardDatabase`（Editor 程序集 `Unfreeze.Eternity.CardDatabase.Editor`）。

```csharp
using System.Collections.Generic;
using Unfreeze.Eternity.CardDatabase;

var db = SqliteDatabase.Open(@"D:\Unfreeze the Eternity\卡牌库\test.db");
try
{
    // 表/视图与字段元数据
    foreach (SqliteObjectInfo obj in db.GetObjects())
        UnityEngine.Debug.Log(obj.Type + " " + obj.Name);
    IReadOnlyList<SqliteColumnInfo> columns = db.GetColumns("actions");

    // 查询（始终参数化；标识符由库内部加引号）
    SqliteQueryResult result = db.Query(
        "SELECT name_zh, name_en, rarity, base_cost FROM actions WHERE action_id = ?", "01001");

    // 显式按字段写入
    db.Insert("keywords", new Dictionary<string, object>
    {
        { "keyword_id", "demo" }, { "name_zh", "示例" },
        { "keyword_type", "keyword" }, { "description", "..." },
        { "source", "inferred" },
    });
    db.Update("keywords",
        new Dictionary<string, object> { { "description", "新说明" } },
        new Dictionary<string, object> { { "keyword_id", "demo" } });
    db.Delete("keywords", new Dictionary<string, object> { { "keyword_id", "demo" } });
}
finally
{
    db.Dispose();
}
```

- `Insert(table, IReadOnlyDictionary<string, object>)` → 写入行数
- `Update(table, values, keys)` → 影响行数；`keys` 是用于 WHERE 的定位字段（窗口里使用主键）
- `Delete(table, keys)` → 影响行数
- `Query(sql, params)` / `Execute(sql, params)` → 单条 SQL 语句；不接受多语句（`Prepare` 会拒绝剩余 SQL）
- `LastInsertRowId`、`IsReadOnly`、`IsOpen`、`LibraryVersion`
- 支持的值类型：`null`/`DBNull`、`string`、`byte[]`、`bool`、整数类型、浮点/decimal、`DateTime`（ISO 8601 文本）
- 标识符请通过 `SqliteDatabase.QuoteIdentifier(name)` 处理；`actions`、字段名等含有特殊字符时也安全。
- 命名空间在 Editor 程序集中；若需运行时（Player）访问数据库，需要把 Core 拆到 Runtime 程序集并为目标平台提供对应 `sqlite3` 原生库（当前未提供）。

## 4. 实现说明

- SQLite 访问通过 P/Invoke 直接调用 `sqlite3.dll`，全程使用 UTF-16 入口（`sqlite3_open16` / `sqlite3_prepare16_v2` / `sqlite3_bind_text16` / `sqlite3_column_text16`），中文路径和中文值不依赖系统代码页。
- 每次打开会显式调用 `sqlite3_initialize()`；打开后设置 `PRAGMA foreign_keys = ON` 和 5 秒 busy timeout。
- 带引号的标识符 + `?` 参数绑定，避免 SQL 注入；搜索使用 `instr(lower(CAST(col AS TEXT)), lower(?))`。
- 错误以 `SqliteException` 抛出（带 SQLite result code），窗口用顶部消息框展示。
- 不提供表结构修改（CREATE/ALTER/DROP）的 UI；可先用其他工具修改表结构后点『刷新结构』，或通过 `Execute` 调用。
- 外部工具修改数据库后，点『刷新』/『刷新结构』重新读取；插件不会自动监听文件变化。

## 5. 测试

- 核心 P/Invoke 与 CRUD：`Tools/CardDatabase.Tests`（net7.0 控制台，8 项通过：打开/表结构、中文查询、单主键 CRUD、复合主键、自增与 NULL/默认值、只读连接、约束与外键、参数/多语句校验）。`OpenAndSchema` 同时检查当前全部表/视图列都有中文显示标签、验证未知列回退原始名，并检查字段下拉域与外键映射。
- Editor 程序集离线编译：`Tools/CardDatabase.EditorCompile`（netstandard2.1，0 警告 0 错误）。
- 0.2.0 的枚举/外键下拉、引用跳转、`actions` 关联数据页与字段级筛选已通过 Editor 离线编译；当前打开的 Unity 窗口需重新导入脚本后再人工点击验证。
- **已在当前打开的 Unity 2022.3.0f1c1 工程中实际导入并编译通过**：Editor 日志确认 `Unfreeze.Eternity.CardDatabase.Editor.dll` 生成成功、原生 `sqlite3` 插件加载成功。
- **Unity 内的原生加载与 CRUD 自测已通过**（临时自测脚本使用数据库副本，真实 `test.db` 未被改动；自测脚本已删除）。卡牌库升到 v0.2 后，`Tools/CardDatabase.Tests` 已对 v0.2 库重新跑通全部 8 项核心测试；插件字段是动态读取的，无需改代码。
- 最终小改动（错误消息传递、默认路径保护）已通过 Editor 离线编译（0 错误 0 警告）；如 Unity 窗口未自动刷新脚本，按 Ctrl+R 或重新聚焦 Unity 即可载入最终版。
- 尚未人工点击 GUI 各处；打开菜单后请试一次刷新、搜索、修改、新增和删除。若遇界面或导入问题，把 Unity Console 报错发给卡牌会话/主控。

> 如果 Unity 插件窗口在卡牌库结构变更前已经打开，点一次『刷新结构』（或重新选择表）即可看到 v0.2 的 `name_zh` / `name_en` / `rarity` 等新字段。

离线复跑：

```powershell
dotnet run --project Tools/CardDatabase.Tests/CardDatabase.Tests.csproj -c Release
dotnet build Tools/CardDatabase.EditorCompile/CardDatabase.EditorCompile.csproj -c Release
```

## 6. 第三方

`Editor/Plugins/x86_64/sqlite3.dll` 为 SQLite 3.53.1（public domain）的 Windows x64 原生库，来自 DSH 运行环境的 Python 发行版。SQLite 的版权声明见 <https://www.sqlite.org/copyright.html>。

## 7. 相关

- 卡牌库说明：`../../../卡牌库/README.md`
- 卡牌导入总结：`../../../卡牌库/卡牌导入总结.md`
- 规则口径：`../../../AI交流区/主控_决策记录.md`、`../../../AI交流区/00_项目基本设定总览_v0.2.md`
