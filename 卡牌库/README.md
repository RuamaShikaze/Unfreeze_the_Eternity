# 卡牌库（行动数据库）v0.2

本目录是《Unfreeze the Eternity》行动（卡牌）的结构化测试库，依据 AI交流区 2026-12-18 最新规则口径、战斗包 `ActionDefinition` 字段与根目录 `卡牌与效果.txt` 构建。

## 0. 文件与结果

| 文件 | 用途 |
|---|---|
| `test.db` | **SQLite 测试库**，已导入 29 张行动、45 条有序效果、1 条逆构变体、3 个状态、13 个关键词、5 个全局常量、7 条机制说明、13 条待补事项 |
| `schema.sql` | 表结构（可执行创建空库；含视图、索引） |
| `卡牌导入总结.md` | 逐卡摘要、推补/待补说明、open_items 全表 |
| `tools/build_test_db.py` | 从源文件与本脚本内数据重建 `test.db`（**会覆盖手工修改**） |
| `tools/validate_test_db.py` | 只读校验库（手工修改后使用） |
| `tools/export_summary_md.py` | 从 `test.db` 重新生成 `卡牌导入总结.md` |
| `tools/generate_runtime_catalog.py` | 从 `test.db` 生成运行时目录的 C# 展示元数据（全部行动） |
| `backups/test_v0.1_20261218.db` | 本次 ID/字段升级前的旧库备份（ID 仍是文本 slug） |
| Unity 编辑器插件 | [com.unfreeze.eternity.carddb/README.md](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.carddb/README.md>)：在 Unity 内按表、按字段增删改查 `test.db` |
| 运行时行动目录 | [com.unfreeze.eternity.cards/README.md](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.cards/README.md>)：运行时展示元数据；7 张 test 牌组已有战斗 `ActionDefinition` |

当前导入状态：完整 0 张；含推补 27 张；有待补 2 张（01008 布置诱饵、01019 散千乌）。分类为攻击 12、灵光 15、武备 2。英文名与稀有度目前均为推补，因此所有行动至少为“含推补”。

**卡牌 ID 规则（v0.2）**：5 位数字文本，格式为 `CCNNN`：`CC` 是 2 位角色/牌库号，`NNN` 是 3 位牌序号。当前 29 张全部按 **01 号角色/牌库** 编号为 `01001`–`01029`（按原卡表顺序）。为了保留前导 0，`action_id` 使用 TEXT 而不是 INTEGER；数据库 `CHECK` 约束要求恰好 5 位数字。`library_scope`/`owner_hero` 也暂填为 `exclusive`/`01`，需确认。

> 数据库是 SQLite，直接用 DB Browser for SQLite、SQLite CLI、Python 等都能打开和修改。库内所有中文内容均为 UTF-8。若你更希望换成别的库（如 MySQL/SQL Server）或导出成 Excel，请告诉我，结构可以直接导出/迁移。

## 1. 快速查看

推荐用 DB Browser for SQLite 打开 `test.db`，然后执行：

```sql
-- 全部行动（含中文标签、射程、范围、校核状态）
SELECT * FROM v_actions_overview ORDER BY source_line;

-- 需要复核的行动
SELECT action_id, name_zh, name_en, rarity, review_status, review_note, notes
FROM v_actions_overview
WHERE review_status <> 'complete'
ORDER BY source_line;

-- 某张行动的效果链
SELECT seq, timing, trigger_event, effect_type, target, amount_formula,
       condition, params_json, source
FROM v_action_effects
WHERE action_id = '01016'
ORDER BY seq;

-- 待补事项与补齐方法
SELECT * FROM v_open_items;

-- 行动的标签
SELECT * FROM v_action_keywords;
```

用 Python 也可以（工作区自带的 Python 可直接运行）：

```python
import sqlite3
con = sqlite3.connect(r"卡牌库/test.db")
for row in con.execute(
    "SELECT name_zh, name_en, rarity, review_status, notes FROM v_actions_overview WHERE review_status <> 'complete'"
):
    print(row)
```

### 1.1 在 Unity 编辑器中管理（插件）

- 入口：Unity 菜单 `Tools > Unfreeze the Eternity > Card Database`。
- 默认连接本目录的 `test.db`；左侧选择表/视图，右侧可搜索、翻页、选择记录并编辑**全部字段**（含 `NULL` 勾选、主键字段、JSON 多行文本），支持新增 / 保存修改 / 删除。
- 视图、只读连接、无主键表为只读；表需有主键才能修改/删除。写操作立即提交，没有撤销，请先备份 `test.db`。
- 使用说明与 API 见 [插件 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.carddb/README.md>)。
- 注意：`tools/build_test_db.py --force` 会覆盖数据库；若已在 Unity 插件里做过修改，重建前请先备份或把修改同步回脚本。

### 1.2 运行时行动目录（战斗/UI）

- [com.unfreeze.eternity.cards](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.cards/README.md>) 从本库生成 C# 元数据，玩家运行时不需要携带 SQLite。
- 全部 29 张都有展示元数据（中英文名、稀有度、费用、目标模式、射程、描述、关键词、所属库/主角）。
- 当前有战斗 `ActionDefinition` 的 7 张：`01001`、`01002`、`01005`、`01009`、`01014`、`01015`、`01028`；其余 22 张为 metadata-only，需继续补战斗效果指令。
- 修改本库的名称/稀有度/描述后运行 `python 卡牌库/tools/generate_runtime_catalog.py` 重新生成；`--check` 可检查是否过期。
- UI 会话提出的 C2 每牌操作序列尚未加入该目录。

## 2. 每张行动应拥有的字段

### 2.1 引擎核心字段（对应 `ActionDefinition`）

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `action_id` | TEXT PK | 是 | 5 位数字文本 ID（前 2 位角色/牌库号 + 后 3 位牌序号），如 `01001`；对应 `ActionDefinition.Id`。存为 TEXT 以保留前导 0 |
| `name_zh` | TEXT UNIQUE | 是 | 中文名；对应 `Name` |
| `name_en` | TEXT UNIQUE | 是 | 英文名（本库扩展；当前为暂译） |
| `rarity` | TEXT | 是 | 稀有度代码（本库扩展；暂定档位 `common/uncommon/rare/epic/legendary`，中文标签见 `lookup_values`） |
| `category` | TEXT | 是 | `attack` 攻击 / `insight` 灵光 / `equipment` 武备；对应 `Category` |
| `cost_kind` | TEXT | 是 | `fixed` 固定费用 / `x` X费；对应 `CostKind` |
| `base_cost` | REAL NULL | 固定时必填 | 固定费用；X 费必须为 NULL；对应 `BaseCost` |
| `target_mode` | TEXT | 是 | `self` 自身 / `single_enemy` 单体敌方 / `cell` 指定格；对应 `TargetMode`。只选手牌的行动（如见切）也记为 `self`，实际手牌通过 `ActionPlayRequest.SelectedCardIds` 选择 |
| `range` | INTEGER NULL | 与公式至少填一个 | 射程（六边形距离）；对应 `Range` |
| `range_formula` | TEXT NULL | 与射程至少填一个 | 公式射程（如散千乌 `x`）；本库扩展 |
| `area_template_id` | TEXT FK NULL | 有范围时必填 | 引用 `area_templates`，对应 `Area`（地图包 `RegionDefinition`） |
| `area_center` | TEXT NULL | 有范围时 | `target_cell` / `target_unit` / `actor` / `triggering_enemy`（以何处为范围中心） |
| `exhaust` | INTEGER 0/1 | 是 | 是否带「消耗」；对应 `Exhaust` |
| `movement_traits` | TEXT | 是 | 移动词条，目前可用 `ghost`（幽灵）；对应 `MovementTraits`，多个可用逗号分隔扩展 |
| `effects` | 子表 | 是 | 有序效果列表，落在 `action_effects` 表；对应 `Effects` |

### 2.2 效果字段（`action_effects`）

| 字段 | 说明 |
|---|---|
| `action_id` + `seq` | 所属行动与顺序（1..N 连续） |
| `timing` | `resolve` 结算时 / `trigger` 触发 / `on_kill` 目标死亡时 / `on_no_kill` 目标未死亡时 |
| `trigger_event` | 触发事件：`turn_start`、`card_played`、`card_targeted`、`card_resolved`、`unit_died`、`round_end`、`enemy_attack_trigger` |
| `effect_type` | 效果类型；当前取值见 `lookup_values`（domain=`effect_type`），如 `damage_single`、`damage_area`、`move`、`generate_cards`、`modify_cost` 等 |
| `target` | 目标选择器；当前取值见 `lookup_values`（domain=`effect_target`） |
| `damage_type` | `normal` 普通 / `emp` EMP |
| `amount_formula` | 数值/公式文本，如 `6`、`x/4`、`3*x`、`x`、`played_cards_before` |
| `duration_kind` / `duration_rounds` | `instant` / `turn` / `rounds` / `battle` / `permanent`；持续回合数 |
| `status_id` | 施加/引用的状态（`status_definitions`） |
| `generated_action_id` | 生成的行动 ID（如生成居合/见切），引用 `actions` |
| `condition` | 条件文本，如 `target_died_from_this_attack`、`target_has_status:dao_wen` |
| `params_json` | 效果扩展参数（JSON），如移动步数、费用修正、嘲讽单位属性、范围中心规则等 |
| `source` | 该效果/参数来源：`card_text` / `rule` / `inferred` / `pending` |

`x` 在本库中表示“上一步效果绑定的数量”或“费用修正后的 X”，具体由 `params_json` 里的 `count_var`、`x_source`、`range_formula` 等字段说明。例如细雪：第一步消耗手中所有居合并把张数记为 x，第二步伤害公式为 `3*x`。

### 2.3 内容与构筑管理字段

| 字段 | 说明 |
|---|---|
| `description` | 规范化卡面描述 |
| `source_line` / `source_text` | 在 `卡牌与效果.txt` 中的行号与原文，便于追溯 |
| `category_source` / `target_mode_source` / `range_source` / `area_source` | 各字段来源：`card_text` 卡面 / `rule` 规则 / `inferred` 推补 / `pending` 待补 |
| `play_restriction` / `play_restriction_source` | 打出限制与来源；如虚无刀界 `draw_pile_empty` |
| `review_status` / `review_note` / `notes` | 校核状态（complete/inferred/pending）、自动推补摘要、人工假设说明 |
| `library_scope` / `owner_hero` | 行动属于主角专属库还是共享库；当前暂按全部 `exclusive`、`owner_hero='01'`（对应 01xxx ID），待确认 |
| `keywords` / `action_keywords` | 标签：居合、架势、消耗、逆构、触发、变量X、派生牌等 |
| `status_definitions` | 状态定义：稻纹、嘲讽、逆构标记等 |
| `action_variants` | 派生变体；如 `裁风·逆构` |
| `battle_constants` / `mechanics` | 全局数值与规则口径 |
| `open_items` | 待补/待确认事项及补齐方法 |

### 2.4 枚举与来源

所有枚举值在 `lookup_values(domain, code, label_zh, description)` 中；可直接查：

```sql
SELECT domain, code, label_zh FROM lookup_values ORDER BY domain, code;
```

`source` 口径：`card_text` = 卡面原文；`rule` = AI交流区最新规则/实现口径；`inferred` = 我按理解补的；`pending` = 信息不足，暂用占位或留待确认。

> 未纳入本库的字段：美术/音效资源、获取来源、升级/强化、卡牌版本等；当前 AI交流区与卡面尚未定义。需要时可在 `actions` 加列或另建表扩展。

## 3. 表关系概览

- `actions` 1 —— N `action_effects`（有序效果）
- `actions` N —— N `keywords`（经 `action_keywords`）
- `actions` 1 —— N `action_variants`（派生变体）
- `actions` N —— 1 `area_templates`（范围模板）
- `action_effects` N —— 1 `status_definitions`（如有）
- `action_effects` N —— 1 `actions`（`generated_action_id`）
- `open_items` 指向 action/status/variant/global/area_template，附 `how_to_fill`
- 视图：`v_actions_overview`、`v_action_effects`、`v_action_keywords`、`v_open_items`

## 4. 已采用的最新口径（与旧文本/旧代码的差异）

数据来源优先级：主创最新答复 > `AI交流区/主控_决策记录.md` > `00_项目基本设定总览_v0.2.md` > 战斗会话规则口径 > 旧稿。本库采用 2026-12-18 最新版，并处理了以下冲突：

- `卡牌与效果.txt` 里「初始拥有两次准备上限」已作废；准备区按容量+队列管理，**初始容量 1**。三日月按最新口径解释为**准备区容量 +1**。
- 见切原文未标 `[消耗]`；按最新口径 **补为消耗**（`actions.exhaust=1`），且见切本身带「消耗」。
- **X 费受费用修正影响**；X 是修正前的变量，效果使用该 X 值。时尺为 50、镰鼬 -20% 时，实付 50、效果 X=62.5。费用置零 → 实付 0、X=0。结算后的费用变化不追溯本次 X。
- **数值取整总则**：全程浮点，只在最终落地向下取整；中间量（X、系数、溢出等）不取整，不同独立结算项分别取整。例：裁风 X=62.5 → x/4=15.625 → 15。
- 费用修正全部计算完成后向下取整，下限 0；不再先取整再加固定值。
- 时尺不设硬上限；武备战斗结束后回到构筑/牌组。
- 行动范围默认遮挡：攻击/伤害、灵光、移动类默认 `AttackRange`；传送、增益类默认 `None`；这是新建模板时的默认，不追溯覆盖已有模板的显式设置，且需要按模板用途分类确定（不能只靠地图 `RegionKind`）。
- 战斗包 v0.1.0 代码仍按旧默认（X 不受修正、时尺上限占位 999、中间取整、武备战终待定等），这些属于战斗会话待同步项，不影响本库数据已按最新口径记录。
- **v0.2 卡牌字段变更**（主创 2026-12-18 要求）：卡牌 ID 改为 5 位数字 `CCNNN`（当前全部按 01 号角色/牌库分配）；`name` 拆为 `name_zh`（中文名）和 `name_en`（英文名）；新增 `rarity` 稀有度字段。英文名和稀有度暂按理解补齐，需校对。

## 5. 如何修改（你来做修改）

### 5.1 先备份

```powershell
Copy-Item '卡牌库\test.db' '卡牌库\test.backup.db'
```

修改后运行校验：

```powershell
python 卡牌库\tools\validate_test_db.py
```

> **不要**在手工修改后直接运行 `build_test_db.py`（无 `--force` 会拒绝；`--force` 会用脚本初始数据覆盖你的修改）。如果希望保留修改并重建，请先把改动同步进脚本数据或先导出。

### 5.2 常见修改 SQL 示例

```sql
-- 1) 修改某张行动的稀有度 / 英文名
UPDATE actions
SET rarity = 'rare', name_en = 'Slash Gale'
WHERE action_id = '01003';

-- 2) 改某张行动的射程
UPDATE actions
SET range = 2, range_source = 'inferred'
WHERE action_id = '01016';

-- 3) 改某张行动的分类/消耗
UPDATE actions SET category = 'insight' WHERE action_id = '01018';
UPDATE actions SET exhaust = 0 WHERE action_id = '01005';

-- 4) 新建一个范围模板（半径2），并把某行动指向它
INSERT INTO area_templates(template_id, name, shape, radius, obstacle_filter, description, source, notes)
VALUES ('disk_r2_attack', '半径2六边形范围（攻击遮挡）', 'disk', 2, 'attack_range',
        '以锚点为中心、半径2的正六边形范围', 'inferred', '按需新建');
UPDATE actions SET area_template_id = 'disk_r2_attack' WHERE action_id = '01025';

-- 5) 改效果 JSON 参数（SQLite 3.45+ 通常带 JSON1；不带可用 Python 读取-修改）
UPDATE action_effects
SET params_json = json_set(params_json, '$.taunt_radius', 2)
WHERE action_id = '01008' AND seq = 1;

-- 6) 修改稻纹退款触发规则
UPDATE status_definitions
SET rules_json = json_set(rules_json, '$.refund_time_ruler', 2)
WHERE status_id = 'dao_wen';

-- 7) 记录“该项已确认”
UPDATE open_items SET status = 'resolved' WHERE item_id = 6;
UPDATE actions SET review_status = 'complete', review_note = '已确认' WHERE action_id = '01019';
```

如果你用 DB Browser for SQLite，可以在“执行 SQL”页签直接运行上述语句，双击表数据也能编辑 `actions`、`action_effects` 等表（`params_json` 是纯文本 JSON，注意括号与引号）。

### 5.3 不能直接补齐的字段怎么补

详见 `卡牌与效果` 导入后生成的 `open_items` 表，以及 `卡牌导入总结.md` 第 6 节。最需要你先定的三项（高优先级）：

1. **`散千乌` 的范围公式**：当前暂按 `x` 格（每消耗 1 张手牌 = 1 格），x 为消耗手牌数，至少 1 张。确定后在 `actions.range_formula` 和 `action_effects(seq=2).params_json` 两处同步改（如 `x`、`x+1`、`2*x`；固定范围则把 `actions.range` 填整数并清空公式）。
2. **`布置诱饵` 的诱饵单位属性**：HP、护盾、速度、嘲讽半径未给；当前暂按 `hp=1, shield=0, speed=0, taunt_radius=1`，持续 2 回合与嘲讽来自卡面。改 `action_effects(action_id='01008', seq=1).params_json`；嘲讽规则可同步改 `status_definitions('taunt').rules_json`。
3. **`稻纹`（01013）的返还细节**：触发时点（选目标时还是结算时）、每张目标牌是否都返、重复施加是刷新还是叠加、是否与其他返还叠加，当前暂按“每次选目标时成立、返还 2 点、不可叠加、持续 2 回合”。改 `status_definitions('dao_wen').rules_json`，并同步 `action_effects(action_id='01013', seq=2)` 的 `trigger_event`/`condition`/`duration_rounds`。

另外的中/低优先级事项：

- **所属库/主角**当前暂按全部 01 号角色专属（`library_scope='exclusive'`、`owner_hero='01'`）。若有共享牌，改 `library_scope='shared'`、`owner_hero=NULL`，并需另行约定共享牌 ID 前缀。
- **英文名**（`name_en`）与**稀有度**（`rarity`）均为首版暂填：英文名需校对，稀有度需确认档位与分配；见 `open_items` 的前 3 条。
- **射程与范围半径**大多是我推补的（远程基础 3、近战 1-2、放置 2；范围统一半径 1）。按设计改 `actions.range` / `area_templates.radius`；改完把 `review_status` 更新为 `complete`。
- **`飞闪架势` / `刃风`** 暂按武备、持续本场战斗、范围以玩家为中心（刃风）处理；如设计不是这样，改 `actions.category`、`area_center`、`action_effects.duration_kind` 等。
- **`三日月`** 已按“准备区容量+1”记录；若主创另有定义再改。
- **`见切`** 已按最新口径补“消耗”；如确认不带消耗可把 `actions.exhaust` 改 0。
- `open_items` 中每条都有 `how_to_fill`，可直接照做，解决后把 `status` 置为 `resolved`。

### 5.4 新增一张行动

最少需要插入 `actions` 一行与 `action_effects` 至少一行；如果引用范围/状态/关键词，再补对应表。示例结构（数值请替换）：

```sql
INSERT INTO actions(action_id, name_zh, name_en, rarity, source_line, category, category_source, cost_kind, base_cost,
                    target_mode, target_mode_source, range, range_source,
                    area_template_id, area_center, area_source, exhaust, movement_traits,
                    play_restriction, play_restriction_source, description, source_text,
                    review_status, review_note, library_scope, owner_hero, notes)
VALUES ('01030', '新行动', 'New Action', 'common', NULL, 'attack', 'inferred', 'fixed', 10,
        'single_enemy', 'inferred', 1, 'inferred',
        NULL, NULL, 'rule', 0, '',
        NULL, NULL, '对单体造成 5 点普通伤害。', '（卡面原文）',
        'inferred', '新增行动，待复核', 'exclusive', '01', NULL);

INSERT INTO action_effects(action_id, seq, timing, trigger_event, effect_type, target,
                           damage_type, amount_formula, duration_kind, duration_rounds,
                           status_id, generated_action_id, condition, params_json, source, notes)
VALUES ('01030', 1, 'resolve', NULL, 'damage_single', 'single_enemy',
        'normal', '5', 'instant', NULL,
        NULL, NULL, NULL, NULL, 'inferred', NULL);
```

也可以用 `tools/build_test_db.py` 里的 `action(...)` / `eff(...)` 写法加卡后重建（会覆盖 DB 中的手工修改）。

### 5.5 修改效果类型/目标等枚举

`effect_type`、`target`、`trigger_event` 等枚举目前没有 CHECK 限制，但校验脚本会检查其值是否存在于 `lookup_values`。新增自定义类型时：

```sql
INSERT INTO lookup_values(domain, code, label_zh, description)
VALUES ('effect_type', 'my_effect', '自定义效果', '说明');
```

若只是改数值或改已有类型，不需要动 `lookup_values`。

## 6. 与战斗包对接时的实现缺口（给战斗/实现会话）

本库数据已尽量按 `ActionDefinition` 对齐，但下列效果/字段 **当前战斗包 v0.1.0 没有现成实现或需要扩展**，不是数据问题，随便改数据不会让它们自动生效：

- `play_restriction`（虚无刀界的“抽牌堆为空”）无内置检查。
- `move_with_damage`（电浆奔袭的逐格伤害）需自定义效果指令；`MovePathInstruction` 不含逐格伤害。
- `card_targeted`、`turn_start`、`card_played` 等触发注册（稻纹、飞闪架势、刃风）；`TriggerType` 目前没有 `CardTargeted`，需要扩展或由内容/实现侧包装。
- 介错的“攻击致死分支 + 牌去向改写 + 牌实例固有时改写”需要判定攻击结果与实例级费用覆盖；当前 `EffectContext` 支持 `SetDisposition`，但没有现成的 on-kill 条件分支和实例费用字段。
- 细雪/散华/散千乌/浮舟/战术重构等依赖“前一步计数/消耗张数绑定为 x”，需要顺序效果之间的变量传递；当前内置指令未覆盖。
- 布置诱饵/嘲讽需要召唤单位与优先级选敌规则；当前一格一单位、召唤物以普通单位支持，但无现成诱饵/嘲讽 AI 处理。
- `modify_cost` 的 `scope`（本回合手牌 vs 全局）与“X 费参与修正”需要与战斗包同步；当前内核仍按旧口径。
- 武备的附着、战斗结束后回牌组、附着期间触发注册（飞闪架势/刃风）需要实现侧接线；本库仅记录数据意图。
- 范围模板 `disk_r1_attack` 只是本库的轻量描述；真正接入时应映射为地图包 `RegionDefinition` 资产 ID，并遵循新建模板的默认遮挡规则。

## 7. 来源

- [卡牌与效果.txt](<../卡牌与效果.txt>)
- [主控_决策记录.md](../AI交流区/主控_决策记录.md)（2026-12-18 最新版）
- [卡牌会话：行动字段与test库交付 v0.2](../AI交流区/卡牌会话_行动字段与test库交付_v0.2_20261218.md)
- [卡牌会话：运行时行动目录 v0.1](../AI交流区/卡牌会话_运行时行动目录_v0.1_20261218.md)
- [项目基本设定总览 v0.2](../AI交流区/00_项目基本设定总览_v0.2.md)
- [主控_系统结构综述 v0.2](../AI交流区/主控_系统结构综述_v0.2.md)
- [战斗会话_规则口径确认 v0.1](../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)
- [战斗会话_核心实现交付 v0.1](../AI交流区/战斗会话_核心实现交付_v0.1_20261218.md)
- [给战斗会话：主创补充口径](../AI交流区/主控_给战斗会话_口径补充_20261218.md)
- [给地图会话：行动范围模板默认遮挡](../AI交流区/主控_给地图会话_范围默认遮挡_20261218.md)
- [战斗包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/README.md>)
- [ActionDefinition.cs](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/Runtime/Core/ActionDefinition.cs>)
- [表结构](schema.sql)、[逐卡总结](卡牌导入总结.md)

## 8. 校验

`python 卡牌库/tools/validate_test_db.py` 当前结果：错误 0、警告 0；`integrity_check=ok`、`foreign_key_check=ok`。行数：actions 29、action_effects 45、action_keywords 32、keywords 13、area_templates 1、status_definitions 3、action_variants 1、battle_constants 5、mechanics 7、open_items 13、lookup_values 104。校核状态：完整 0、含推补 27、有待补 2。
