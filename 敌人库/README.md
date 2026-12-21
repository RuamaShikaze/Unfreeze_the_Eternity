# 敌人库（敌人数据库与 enemyai 测试内容）v0.4

本目录是《Unfreeze the Eternity》敌人的结构化测试库，同时提供把数据库内容同步为 enemyai 测试内容的脚本。规则依据 AI交流区 2026-12-18 最新版，以及主创在「敌人类构筑」会话中的两轮答复。

> 2026-12-18 晚追加确认：若无特殊增益，护盾每回合刷新；攻击区域遮挡以攻击中心为起点；`move_budget` 按路径费用；多攻击步骤要求每个攻击步骤都可覆盖；嘲讽范围写在卡牌里。

> 2026-12-22 ID 规则：`enemy_id` 为 4 位数字，前 2 位表示阶段（`01`=第一阶段），后 2 位表示编号（从 `01` 开始）；当前测试敌人为 `0101`–`0105`。意图与攻击模板的内部 ID 暂保持可读字符串。

敌人 AI 实现位于独立 Unity 包 [`com.unfreeze.eternity.enemyai`](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/README.md>)，执行敌人意图规划与自定义意图步骤。

可视化编辑：Unity 菜单 `Tools > Unfreeze the Eternity > Enemy Database`，由独立 Editor 插件 [`com.unfreeze.eternity.enemydb`](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemydb/README.md>) 打开本目录的 `test.db`，支持所有表/字段的增删改查、枚举下拉、外键跳转与关联数据页。手工修改后仍需重新生成 enemyai 内容（`generate_enemy_ai_content.py`）。

## 0. 文件与结果

| 文件 | 用途 |
|---|---|
| `test.db` | **SQLite 测试库**：5 个测试敌人、13 个意图、13 条意图步骤、13 条 AI 规则、7 个攻击模板、10 条机制说明、17 条待办（10 未解决 / 7 已解决） |
| `schema.sql` | 表结构（创建空库、视图、索引；schema 版本 0.2） |
| `README.md` | 本文件：字段字典、AI 语义、修改指南、对接与缺口 |
| `敌人库总结.md` | 逐敌人摘要、AI 规则、模板、待办（由脚本生成） |
| `tools/build_test_db.py` | 从脚本内数据重建 `test.db`（**会覆盖手工修改**） |
| `tools/validate_test_db.py` | 只读校验库（手工修改后使用） |
| `tools/export_summary_md.py` | 从 `test.db` 重新生成 `敌人库总结.md` |
| `tools/export_region_json.py` | 把攻击模板导出为地图包可导入的 `RegionDocumentDto` JSON |
| `tools/generate_enemy_ai_content.py` | 从 `test.db` 生成 enemyai 的 `EnemyAiTestContent.g.cs` |
| `regions_export/*.json` | 攻击模板导出的 Region JSON（7 个） |

当前校验状态：`validate_test_db.py` **0 错误 0 警告**；SQLite `integrity_check=ok`、`foreign_key_check=ok`。  
敌人 AI 离线验证：`Tools/EnemyAi.Package`（netstandard2.1）编译通过；`Tools/EnemyAi.Tests` **18 项测试通过**。

### 主创确认的边界

- 独立 SQLite 库（`敌人库/test.db`），不改动 `卡牌库/test.db`。
- 敌人内容目前为测试起草；数值采用建议占位基线。
- 表范围：敌人本体、意图/攻击模式、AI 选择规则、敌人攻击范围模板（不含遭遇/编队/出生点、掉落/奖励/图鉴元数据）。
- AI：数据驱动意图池 + 条件/权重/冷却/阶段；敌人 AI 已实现为独立 Unity 包 `enemyai`。
- **敌人本体不含初始护盾**；护盾仅由意图步骤赋予/刷新。
- 首期行为：移动、攻击、自身增益/护盾刷新；不含施加减益/状态、召唤。
- 追加确认：新增**仇恨距离**；攻击模板新增**射程**与**攻击中心**；AI 枚举射程内中心格并旋转 **6 个朝向**；玩家在仇恨距离外**完全待机**；若移动后还有 `move_budget`，在移动后执行该次攻击；攻击落点优先“玩家受击伤害最大”。
- 追加确认：默认**护盾每回合刷新**（无特殊增益时）；攻击区域遮挡起点=攻击中心；`move_budget` 按路径费用；多攻击步骤要求每个攻击步骤都可覆盖；嘲讽范围由卡牌定义。

## 1. 快速查看

```sql
-- 敌人总览（含仇恨距离、中文标签与规则数）
SELECT * FROM v_enemies_overview;

-- 每个敌人可用的 AI 规则（含意图名与条件中文标签）
SELECT * FROM v_enemy_ai_rules;

-- 每个意图的有序步骤（含攻击模板名）
SELECT * FROM v_enemy_intent_steps;

-- 攻击模板（含射程、攻击中心、格数）
SELECT * FROM v_attack_templates;

-- 待补事项与补齐方法
SELECT * FROM v_open_items;

-- 某个敌人的规则与步骤
SELECT * FROM v_enemy_ai_rules WHERE enemy_id = '0105';
SELECT s.* FROM v_enemy_intent_steps s
JOIN (SELECT DISTINCT intent_id FROM enemy_ai_rules
      WHERE enemy_id = '0105') r ON r.intent_id = s.intent_id;
```

推荐用 DB Browser for SQLite、SQLite CLI、Python，或现有 Unity `Card Database` 插件（通过“浏览”选择本库）查看。本库自带脚本，可独立于 Unity 使用。

## 2. 每个敌人应拥有的字段

### 2.1 敌人本体（`enemies`）

| 字段 | 类型 | 必填 | 说明 |
|---|---|:---:|---|
| `enemy_id` | TEXT PK | 是 | 4 位数字 ID（用 TEXT 保留前导 0；前 2 位阶段 + 后 2 位编号，当前 `0101`–`0105`）；规划器映射与所有子表的引用键。 |
| `name` | TEXT UNIQUE | 是 | 中文名；运行时写入 `BattleUnit.Name`。 |
| `tier` | TEXT | 是 | `normal` 普通 / `elite` 精英 / `boss` 首领 / `summon` 召唤物 / `test` 测试。 |
| `max_hp` | INTEGER | 是 | 最大生命；对应 `BattleUnit.MaxHp`，必须 > 0。 |
| `speed` | INTEGER | 是 | 速度；对应 `BattleUnit.Speed`。敌方阶段速度降序，同速按单位 ID 升序（当前实现默认）。 |
| `aggro_distance` | INTEGER | 是 | **仇恨距离**：按与主角的六边形距离判定；范围外完全待机（主创追加确认）。 |
| `move_budget` | INTEGER | 是 | 每回合规划器可用的移动预算；0 表示原地。规划器使用路径费用计算，引擎本身不强制。 |
| `movement_traits` | TEXT | 是 | 逗号分隔移动词条；当前可用 `ghost`（幽灵）；对应 `MovementTraits`。 |
| `ai_mode` | TEXT | 是 | `weighted_random` / `priority` / `sequence`；默认 `weighted_random`。 |
| `ai_avoid_immediate_repeat` | INTEGER 0/1 | 是 | 有其他可用候选时，避免连续使用上一意图。 |
| `targeting_rule` | TEXT | 是 | 主要目标规则：`nearest_hostile` / `taunt_first_then_nearest` / `lowest_hp` / `player_only`。 |
| `description` | TEXT | 是 | 设计定位/行为摘要（不是图鉴文本、不含掉落/剧情元数据）。 |
| `source` | TEXT | 是 | `card_text` / `rule` / `inferred` / `pending`。 |
| `review_status` | TEXT | 是 | `complete` / `inferred` / `pending`。 |
| `review_note` | TEXT | 否 | 推补摘要。 |
| `notes` | TEXT | 否 | 人工备注。 |

**没有初始护盾列**：按主创确认，护盾只能由意图步骤赋予/刷新；生成敌人时 `Shield` 以 `0` 初始化。默认每玩家回合刷新到意图累计的护盾值（特殊增益例外未建模）；刷新值保存在 enemyai 运行时状态，不写入敌人表。

### 2.2 AI 选择规则（`enemy_ai_rules`）

| 字段 | 类型 | 必填 | 说明 |
|---|---|:---:|---|
| `rule_id` | INTEGER PK | 自动 | 规则序号。 |
| `enemy_id` | TEXT FK | 是 | 所属敌人。 |
| `intent_id` | TEXT FK | 是 | 候选意图。 |
| `priority` | INTEGER | 是 | 优先级；`priority` 模式取最大，`sequence` 模式按降序轮转。 |
| `weight` | REAL | 是 | `weighted_random` 模式权重，必须 > 0。 |
| `condition` | TEXT | 是 | 条件代码（见 `lookup_values(domain='ai_condition')`）。 |
| `condition_params_json` | TEXT JSON | 否 | 条件参数，如 `{"value":0}`、`{"status_id":"taunt"}`、`{"round":2}`。 |
| `min_hp_pct` / `max_hp_pct` | REAL NULL | 否 | 自身 HP 百分比区间（闭区间），用于阶段阈值。 |
| `cooldown_rounds` | INTEGER | 是 | 使用后接下来 N 个整轮不可再次选择；0=无冷却。 |
| `max_uses_per_battle` | INTEGER NULL | 否 | 每场战斗最多使用次数；NULL=不限。 |
| `enabled` | INTEGER 0/1 | 是 | 是否启用。 |
| `source` / `notes` | TEXT | 是/否 | 来源与备注。 |

### 2.3 意图（`enemy_intents`）

`intent_id`（PK）、`name`（显示名）、`icon`（头顶小图标键，可空）、`description`、`source`、`review_status`、`review_note`、`notes`。

### 2.4 意图步骤（`enemy_intent_steps`）

每个意图按 `seq` 顺序执行。当前测试数据的意图步骤类型为 `attack` / `gain_shield` / `self_buff`；**移动步骤由 enemyai 规划器生成**，当前数据不含 `move` 步骤（schema 仍保留 `move` 类型与旧 `move_rule` 字段作扩展，生成脚本遇到 `move` 会拒绝生成）。

| `step_type` | 必填字段 | 说明 |
|---|---|---|
| `attack` | `area_template_id`、`damage_type` | 引用攻击模板与 `normal`/`emp`。 |
| `gain_shield` | `amount_formula`、`duration_kind` | 护盾量、持续作用域；`rounds` 需 `duration_rounds`。当前实现把护盾累加到当前 Shield 与每回合刷新值。 |
| `self_buff` | `buff_type`、`amount_formula`、`duration_kind` | `attack_damage_bonus` / `speed_bonus`；当前测试使用 attack_damage_bonus。 |
| `move`（旧） | `move_rule` | 当前数据不使用；保留与 schema 兼容。 |

通用字段：`step_id`、`intent_id`、`seq`、`step_type`、`amount_formula`、`duration_kind`、`duration_rounds`、`buff_type`、`params_json`、`source`、`notes`。生成脚本目前要求 `amount_formula` 为数值字面量（如 `5`、`2`）。

### 2.5 敌人攻击范围模板（`enemy_attack_templates`）

| 字段 | 类型 | 必填 | 说明 |
|---|---|:---:|---|
| `template_id` | TEXT PK | 是 | 稳定 ID（对应地图 `RegionDefinition.Id`）。 |
| `name` | TEXT | 是 | 显示名；导出时作为 `displayName`。 |
| `shape` / `radius` | TEXT / INTEGER | 是 | `disk` / `ring` / `line` / `custom`；非 `custom` 必须有半径。 |
| **`range`** | INTEGER | 是 | **射程**：敌人到攻击中心的最大六边形距离（主创追加）。 |
| **`attack_center`** | TEXT JSON | 是 | **攻击中心**：模板内的中心格，如 `{"q":0,"r":0}`；必须是 `cells_json` 中的一格。主创追加。 |
| `cells_json` | TEXT JSON | 是 | 区域相对坐标数组：`[{"q":0,"r":0,"values":[5]}, ...]`；values 为有序数值列表。 |
| `anchor` | TEXT | 是 | `actor` / `target` / `trigger` / `fixed`；新数据设为 `target`（区域放置于所选攻击中心）。 |
| `obstacle_filter` | TEXT | 是 | `none` / `attack_range` / `line_of_sight`；示例使用 `attack_range`。 |
| `content_version` | INTEGER | 是 | 模板版本，≥1；导出为地图 `RegionDefinition.Version`。 |
| `description` / `source` / `review_status` / `notes` | TEXT | 是/是/是/否 | 形状/数值说明与来源校核。 |

语义：

- 模板坐标以 `attack_center` 为原点归一化后再按 6 个朝向旋转；`cells_json` 仍是数据库中的原始相对格。
- “攻击范围覆盖目标”= 存在某个射程内合法中心格 + 某个朝向，使目标处于放置后的有效区域。
- “攻击中心覆盖目标”= 所选攻击中心格就是目标所在格（且模板含中心格、中心可选）。
- 区域遮挡按模板 `obstacle_filter`、以所选攻击中心为起点（主创确认）；中心选择沿用玩家行动中心规则：可战斗、同平面、距离≤`range`、攻击视线遮挡检查（中心自身的攻击视线遮挡仍为推补假设，见 `open_items`）。

### 2.6 管理/校核表

- `lookup_values`：全部枚举/字典值（校验脚本要求枚举列能在对应 domain 找到）。
- `mechanics`：敌方行动顺序、意图锁定、攻击区域、护盾、移动、AI 选择、站位、目标选择、引擎映射等规则。
- `open_items`：待确认/待补事项与补齐方法，`status='open'/'resolved'`。
- `schema_meta`：schema 版本、构建时间、来源、主创决定、数据状态。

### 2.7 本库不含

遭遇/编队/出生点、掉落/奖励、图鉴/剧情元数据、敌人间召唤关系；按主创本轮选择暂不建表。

## 3. 敌人 AI（已实现）

### 3.1 包与文件

新包：`Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/`，程序集 `Unfreeze.Eternity.EnemyAI`（纯 C#，不依赖 UnityEngine）。包含：

- `Runtime/EnemyAiDefinitions.cs`：敌人、意图、步骤、AI 规则、攻击模板的数据定义与 `EnemyAiCatalog`。
- `Runtime/EnemyAiPlanner.cs`：`EnemyAiPlanner : IEnemyIntentPlanner`。
- `Runtime/EnemyAiAttackPlacement.cs`：射程/中心/6 朝向/伤害评分/旋转。
- `Runtime/EnemyAiRuntime.cs`：按引擎保存的规则冷却、使用次数、上一意图、攻击伤害加成、护盾刷新值等状态。
- `Runtime/EnemyAiSteps.cs`：`EnemyAiAttackStep`（中心攻击；public，公开 `Region`/`CenterCellId`/`DamageType`/`RotationSteps` 供 UI 预览）、`EnemyAiGainShieldStep`（护盾累加并写入刷新值）、`EnemyAiSelfBuffStep`。
- `Runtime/EnemyAiSpawner.cs`：用 `AddUnit` 生成敌人并绑定 `enemy_id`。
- `Runtime/Content/EnemyAiTestContent.g.cs`：由 `test.db` 生成，**不要手工编辑**。

### 3.2 仇恨、目标与规则选择

1. 仇恨：敌人到**主角**的六边形距离 ≤ `aggro_distance` 才进入战斗；不同平面视为范围外；范围外**完全待机**（连自身意图也不执行），直接返回空意图。
2. 绑定：`EnemyAiSpawner.Spawn` 或 `planner.BindEnemy(engine, unit, enemyId)` 建立 `unitId→enemy_id`；未绑定时按唯一 `name` 回退。`BattleUnit` 目前没有原生定义 ID。
3. 目标：按 `targeting_rule` 取主要目标（只考虑同平面的存活玩家阵营单位）。`taunt_first_then_nearest` 使用可选 `IEnemyTauntRangeProvider`：注入后按“敌人到嘲讽单位距离 ≤ 卡牌半径”过滤；未注入时退化为任意 `taunt` 状态单位都优先。
4. 规则：评估 `enabled`、HP 阶段、冷却、每场次数、条件。条件 `target_in_attack_region` / `target_outside_attack_region` 用当前格对该意图攻击步骤的覆盖判定（无攻击步骤则条件为假）。
5. 选择：`weighted_random` 用引擎 `IRandomSource` 加权随机；`priority` 取 priority 最大（并列取规则索引小）；`sequence` 按 priority 降序轮转。支持避免连续重复；无候选先忽略避免重复再选，仍无则不产生意图。规则状态只在产生非空意图后更新。

### 3.3 站位与攻击（本轮主创规则）

以下同时是 `mechanics.enemy_ai_positioning` 的实现说明：

- 意图仅含自身步骤（无 `attack`）：不移动，原地执行。
- 攻击意图：把本意图的**所有** `attack` 步骤作为判定对象，**每个攻击步骤都必须有覆盖/中心覆盖放置**（当前测试意图均为单攻击步骤）。
- 当前格已有合法覆盖，且当前格攻击中心也能覆盖目标：原地攻击，攻击中心=目标。
- 当前格已有合法覆盖，但当前格不能中心覆盖：求使“中心可覆盖”的最短可达格；若所需移动预算 **小于** `move_budget`，意图为“移动＋原意图”（移动到该格后攻击，中心=目标）；否则原地攻击，落点按“目标受击伤害最大”选择。
- 当前格没有合法覆盖：若存在中心可覆盖的可达格且所需预算小于 `move_budget`，则移动后执行攻击（主创补充）；若所需预算恰好等于 `move_budget`，只移动不攻击；否则只移动，并在 `move_budget` 内尽量接近目标。若没有更优移动格，则不产生意图。
- 攻击落点比较：受击伤害（按当前护盾/HP、伤害系数与当前 attack_damage_bonus 估算）最大；并列取攻击中心离目标更近；再按朝向 0..5、中心格 ID 升序。中心=目标的分支直接使用中心覆盖放置。
- 移动预算使用 `ReachabilityQuery` 的**路径费用**（不是原始格数）；意图中的 `EnemyMoveStep` 只保存目的格，执行时由战斗核心沿最短路径移动。

### 3.4 自定义步骤的语义

- `EnemyAiAttackStep`：锁定攻击中心格与已旋转模板；执行时按有效区域逐格、逐值结算伤害段；每段加敌方 `attack_damage_bonus`；触发战斗包伤害/护盾/逆构拦截。攻击中心/朝向在意图锁定后固定，玩家可通过站位躲避。该类为 public，并公开只读的 `Region`、`CenterCellId`、`DamageType`、`RotationSteps`，UI 可据此绘制锁定后的红格。
- `EnemyAiGainShieldStep`：把 `amount`（向下取整）累加到敌人 `Shield` 与 `ShieldRefreshValue`；规划器在每个玩家回合开始（`TurnStarted` 触发器）把存活敌人的 `Shield` 刷回 `ShieldRefreshValue`（未获得过则 0）。演示数据仍写 `duration_kind=battle`；特殊增益对刷新规则的修改尚未建模。
- `EnemyAiSelfBuffStep`：当前实现 `attack_damage_bonus`，按段累加到该敌人后续所有攻击（本场战斗）；`speed_bonus` 和其他持续未实现并记录警告。
- 特殊护盾刷新增益、增益作用粒度与持续仍是待确认项。

### 3.5 内容生成与测试

```powershell
python 敌人库\tools\generate_enemy_ai_content.py          # 生成 C# 测试内容
python 敌人库\tools\generate_enemy_ai_content.py --check  # 检查是否最新
dotnet build Tools\EnemyAi.Package\EnemyAi.Package.csproj -c Release
dotnet run --project Tools\EnemyAi.Tests\EnemyAi.Tests.csproj -c Release
```

`EnemyAi.Tests` 当前 **18 项**，覆盖上述分支外，还覆盖：护盾被打破后下回合刷新、多攻击步骤要求每步可覆盖、嘲讽半径 provider 过滤、状态层数嘲讽半径 provider，以及由 `test.db` 生成的测试内容可生成并规划。

## 4. 表关系与视图

- `enemies` 1 — N `enemy_ai_rules` N — 1 `enemy_intents`
- `enemy_intents` 1 — N `enemy_intent_steps`（当前只有 attack/gain_shield/self_buff）
- `enemy_intent_steps.area_template_id` N — 1 `enemy_attack_templates`
- 视图：`v_enemies_overview`、`v_enemy_intents`、`v_enemy_intent_steps`、`v_enemy_ai_rules`、`v_attack_templates`、`v_open_items`

当前行数：`enemies` 5、`enemy_intents` 13、`enemy_intent_steps` 13、`enemy_ai_rules` 13、`enemy_attack_templates` 7、`mechanics` 10、`open_items` 17（未解决 10）、`lookup_values` 70。

## 5. 采用的规则与边界

- 敌人按速度降序出手；同速按单位 ID 升序是当前默认（待确认）。
- 意图在玩家回合开始、抽 5 张后锁定；之后不因玩家移动重算。
- 敌方攻击模板含射程/攻击中心；AI 枚举中心格并旋转 6 朝向；攻击逐格逐值按段结算，同一步骤共用一种伤害类型。
- 主创确认：本体无初始护盾，护盾只在意图步骤中赋予/刷新；默认每回合刷新（无特殊增益时），刷新值为意图累计赋盾值。
- 主创确认：仇恨距离按主角判定，范围外完全待机。
- 主创确认：射程+中心格+6朝向旋转；攻击范围覆盖且有余量时移动后执行攻击；中心不可达时攻击落点优先玩家受击伤害最大；执行端实现中心攻击、护盾、自身增益。
- 主创追加确认：攻击区域遮挡起点=攻击中心；`move_budget` 按路径费用；多攻击步骤要求每个攻击步骤都可覆盖；嘲讽范围写在卡牌里。
- 主创追加确认（2026-12-22）：`enemy_id` 采用 4 位数字，前 2 位阶段（第一阶段=01）、后 2 位编号；当前为 `0101`–`0105`。意图/模板等内部 ID 未改。
- 数值仍为占位基线：普通 HP 22–28、aggro 4–5；精英 58–72、aggro 4–5；Boss 150、aggro 6；射程 1–2；单段 3–12（含多段）。EMP 对无护盾本体按 ×0.5。
- 不包含遭遇/编队/出生点、掉落/奖励、图鉴/剧情元数据。

## 6. 修改指南（你来做修改）

### 6.1 备份与校验

```powershell
Copy-Item '敌人库\test.db' '敌人库\test.backup.db'
python 敌人库\tools\validate_test_db.py
```

> 手工修改后不要直接运行 `build_test_db.py`（无 `--force` 会拒绝；`--force` 会用脚本初始数据覆盖修改）。  
> 修改数据库后需要重新运行 `generate_enemy_ai_content.py`，再用 `--check`/测试确认 AI 内容同步。

### 6.2 常见 SQL

```sql
-- 改敌人数值 / 仇恨距离
UPDATE enemies SET max_hp = 40, aggro_distance = 4 WHERE enemy_id = '0101';

-- 改 AI 模式 / 目标规则
UPDATE enemies SET ai_mode = 'priority', targeting_rule = 'lowest_hp'
WHERE enemy_id = '0102';

-- 改攻击模板射程与攻击中心
UPDATE enemy_attack_templates
SET range = 2, attack_center = '{"q":0,"r":0}'
WHERE template_id = 'enemy_attack_bolt_r2';

-- 改一格攻击数值（示例：cells_json 第 1 项第 1 个值改为 6）
UPDATE enemy_attack_templates
SET cells_json = json_set(cells_json, '$[0].values[0]', 6)
WHERE template_id = 'enemy_attack_slash_r1';

-- 新增 AI 规则
INSERT INTO enemy_ai_rules(enemy_id, intent_id, priority, weight, condition,
                           condition_params_json, max_hp_pct, cooldown_rounds,
                           max_uses_per_battle, enabled, source)
VALUES ('0101', 'xun_wei_slash', 8, 2,
        'self_shield_at_most', '{"value":0}', 100, 1, NULL, 1, 'inferred');

-- 标记待办已解决
UPDATE open_items SET status = 'resolved' WHERE item_id = 9;
```

### 6.3 新增模板 / 意图 / 敌人

基本结构见 `schema.sql` 与旧版 README 示例；新增时必须满足：

- 攻击模板的 `attack_center` 必须是 `cells_json` 中的一格；修改 `cells_json` 后保持磁盘形状与 `radius` 一致（若 shape=disk）。
- 意图步骤只能使用 `attack` / `gain_shield` / `self_buff`；`move` 由 AI 生成，不要写进新数据（生成脚本会报错）。
- gain_shield/self_buff 的 `amount_formula` 目前需为数值字面量。
- 每个敌人至少有一条启用的可攻击意图规则。

### 6.4 重建与校验命令

```powershell
# 仅在确认要丢弃手工修改时使用 --force
python 敌人库\tools\build_test_db.py --force
python 敌人库\tools\validate_test_db.py
python 敌人库\tools\generate_enemy_ai_content.py
python 敌人库\tools\export_summary_md.py
python 敌人库\tools\export_region_json.py

dotnet build Tools\EnemyAi.Package\EnemyAi.Package.csproj -c Release
dotnet run --project Tools\EnemyAi.Tests\EnemyAi.Tests.csproj -c Release
```

## 7. 与战斗包/地图包对接及剩余缺口

- **生成**：`EnemyAiSpawner` 用 `AddUnit` 创建敌人（shield=0，带 `MovementTraits`）并绑定 `enemy_id`；`EnemyAiPlanner` 需通过 `engine.SetIntentPlanner(planner)` 挂载。当前未修改 `BattleHost`，因此 Unity 中默认仍使用 `DebugEnemyIntentPlanner`，需要宿主改用它。
- **攻击**：`EnemyAiAttackStep` 支持中心格与 6 朝向，并公开只读 `Region`/`CenterCellId`/`DamageType`/`RotationSteps` 供 UI 预览红格；战斗包原有 `EnemyAttackStep` 仍只以敌人当前格为锚点，未被替换（原有调试内容不受影响）。
- **移动**：规划器生成 `EnemyMoveStep(destinationCellId)`，遵守 `move_budget`（按路径费用）；`BattleTraversalRules` 会合并敌人自身移动词条。`AddEnemy` 不接收 traits，故用 spawner/AddUnit。
- **状态**：规划器按引擎对象保存规则冷却、使用次数、上一意图、攻击伤害加成与护盾刷新值；未实现存档/回放持久化。
- **护盾刷新**：规划器首次调用时注册 `TurnStarted`/`Battle` 触发器，每个玩家回合开始把存活敌人的 `Shield` 刷回 `ShieldRefreshValue`；`EnemyAiGainShieldStep` 更新该刷新值。
- **嘲讽**：新增可选 `IEnemyTauntRangeProvider`；卡牌/宿主实现并注入后，`taunt_first_then_nearest` 只会在卡牌半径内把嘲讽单位视为目标；未注入时退化为任意 taunt 单位优先。
- **数据**：运行时仍不直接读取 SQLite；`test.db → 生成 C# → 编译进程序集`。后续可改 JSON 或运行时 SQLite。
- **未确认项**：自身增益作用粒度与持续、特殊护盾刷新增益、敌人→中心的攻击视线遮挡、卡牌嘲讽半径的运行时注入接线、旧 move 字段是否废弃、同平面限制、移动后阻挡时攻击如何处理、EMP 定位、正式敌人名单与数值。见 `open_items` 与 [`敌人库总结.md`](敌人库总结.md) 第 7 节。

## 8. 校验

```powershell
python 敌人库\tools\validate_test_db.py
python 敌人库\tools\validate_test_db.py --report 敌人库\validate_report.txt
python 敌人库\tools\generate_enemy_ai_content.py --check
dotnet run --project Tools\EnemyAi.Tests\EnemyAi.Tests.csproj -c Release
dotnet run --project Tools\EnemyDatabase.Tests\EnemyDatabase.Tests.csproj -c Release
dotnet build Tools\EnemyDatabase.EditorCompile\EnemyDatabase.EditorCompile.csproj -c Release
```

当前结果：数据库 0 错误 0 警告；enemyai 包/测试编译 0 警告 0 错误，18 项测试通过；敌人数据库编辑器核心 8 项测试通过，Editor 离线编译 0 错误 0 警告。

## 9. 来源

- [AI交流区 README](../AI交流区/README.md)
- [主控_决策记录.md](../AI交流区/主控_决策记录.md)
- [项目基本设定总览 v0.2](../AI交流区/00_项目基本设定总览_v0.2.md)
- [主控_系统结构综述 v0.2](../AI交流区/主控_系统结构综述_v0.2.md)
- [战斗会话_规则口径确认 v0.1](../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)
- [战斗会话_核心实现交付 v0.1](../AI交流区/战斗会话_核心实现交付_v0.1_20261218.md)
- [地图会话_区域系统交付 v0.3](../AI交流区/地图会话_区域系统交付_v0.3_20261218.md)
- [主控_给地图会话_范围默认遮挡](../AI交流区/主控_给地图会话_范围默认遮挡_20261218.md)
- [主控_给战斗会话_口径补充](../AI交流区/主控_给战斗会话_口径补充_20261218.md)
- [敌人会话_字段总结与test库交付 v0.3](<../AI交流区/敌人会话_字段总结与test库交付_v0.3_20261218.md>)
- [敌人会话_字段总结与test库交付 v0.4](<../AI交流区/敌人会话_字段总结与test库交付_v0.4_20261222.md>)
- [敌人会话_Unity数据库编辑器插件 v0.1](<../AI交流区/敌人会话_Unity数据库编辑器插件_v0.1_20261222.md>)
- [敌人会话_敌人ID规则调整 v0.1](<../AI交流区/敌人会话_敌人ID规则调整_v0.1_20261222.md>)
- [敌人 AI 包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/README.md>)
- [敌人数据库编辑器包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemydb/README.md>)
- [战斗包 README](<../Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/README.md>)
- [表结构](schema.sql)、[敌人库总结](敌人库总结.md)
