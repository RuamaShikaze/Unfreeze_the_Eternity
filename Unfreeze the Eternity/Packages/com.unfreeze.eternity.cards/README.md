# Unfreeze the Eternity - Cards

运行时卡牌目录（纯 C#，无 UnityEngine 依赖）。数据来源是 [卡牌库/test.db](../../../卡牌库/test.db)（schema v0.2），不要把 SQLite 带进玩家运行时。

## 当前交付

- **展示目录**：`ActionCatalog.All` / `TryGetInfo` / `GetInfo` 暴露全部 56 张牌（中英文名、稀有度、费用、目标、射程、范围模板、消耗、描述、关键词、所属库/主角）。
- **分类枚举**：`ActionCategory` 支持攻击/灵光/武备/状态/任务/剧情/特殊/协助者八类；当前 56 张仍只使用前三类，后五类为预留分类标签，尚无对应战斗机制。
- **战斗定义**：`ActionCatalog.SupportedDefinitions` / `GetDefinition` / `CreateSupportedDefinitionMap()` 暴露全部 56 个已接入战斗包的 `ActionDefinition`（共享基元引用 + 本牌参数）：

| ID | 中文名 | 行为 |
|---|---|---|
| 01001 | 打击 | 15 费，单体，射程 1，6 点 EMP 基础伤害 |
| 01002 | 绝空 | 15 费，单体，射程 2，6 点普通伤害 |
| 01003 | 裁风 | X 费，指定格，射程 2，半径 2；对范围造成 X/4 点普通伤害（最终向下取整） |
| 01004 | EMP手雷 | 20 费，指定格，射程 3，半径 1 范围 4 点 EMP，消耗 |
| 01005 | 见切 | 0 费，自身，消耗；选择/自动选一张手牌标记逆构 |
| 01006 | 镰鼬 | 15 费，自身，本回合所有手牌固有时减少 20%（X 费也受费用修正影响） |
| 01007 | 踏风 | 10 费，自身，抽 2 张牌，时尺延长 20 |
| 01008 | 布置诱饵 | 25 费，指定格，射程 2；布置持续 2 回合的嘲讽诱饵（1 HP、嘲讽半径 2） |
| 01009 | 回避 | 15 费，自身，沿路径移动至多 2 格 |
| 01010 | 袈裟斩 | 20 费，单体，射程 1；移动 1 格 → 5 点普通伤害 → 再移动 1 格 |
| 01011 | 电浆奔袭 | 30 费，自身，移动至多 3 格（可穿过单位），经过的每格对敌人造成 4 点 EMP |
| 01012 | 斯安韦斯坦 | 50 费，自身，本回合所有手牌固有时置 0；本回合无法再抽牌 |
| 01013 | 稻纹 | 25 费，单体，射程 5；施加「稻纹」2 回合；以带稻纹的单位为目标的手牌返还 2 点时尺 |
| 01014 | 纳刀架势 | 20 费，自身，生成 3 张 01015 居合 |
| 01015 | 居合 | 0 费，单体，射程 1，4 点普通伤害，消耗 |
| 01016 | 介错 | 20 费，单体，射程 2，8 点普通伤害；击杀目标则回到抽牌堆顶且固有时为 0，否则进入弃牌堆且固有时为 20 |
| 01017 | 战术重构 | 0 费，自身，丢弃全部手牌并抽等量，消耗 |
| 01018 | 飞闪架势 | 15 费，自身，武备；每回合开始时生成 1 张 01015 居合（持续本场战斗） |
| 01019 | 散千乌 | 0 费，指定格，射程 = 消耗手牌数 x（至少 1）；消耗选定 x 张手牌并传送到目标格 |
| 01020 | 撤步架势 | 20 费，自身，移动 2 格，生成 2 张 01015 居合 |
| 01021 | 细雪 | 25 费，指定格，射程 3，半径 1；消耗所有居合（数量 x），造成 3x 普通范围伤害 |
| 01022 | 散华 | 25 费，单体，射程 2；消耗所有居合（数量 x），造成 6x 普通伤害 |
| 01023 | 流转 | 15 费，自身，将手牌补至 6 张 |
| 01024 | 刃风 | 25 费，自身，武备；每打出一张手牌（不含自身），对玩家周围半径 2 范围造成 1 点普通伤害 |
| 01025 | 虚无刀界 | 0 费，自身，半径 6；仅抽牌堆为空时可打出，对范围造成 60 点普通伤害 |
| 01026 | 浮舟架势 | 0 费，自身，丢弃全部手牌，获得等量居合 |
| 01027 | 归刃 | 15 费，单体，射程 2，5 点普通伤害；本回合此前每打出一张牌，额外造成一段 3 点普通伤害（不含自身） |
| 01028 | 看破 | 30 费，自身，生成 2 张 01005 见切 |
| 01029 | 三日月 | 20 费，自身，装备；本场战斗准备区容量 +1 |

全部 56 张目前都有战斗用 `ActionDefinition`；第二批 01030–01056 的 27 张已全部接入，逐卡行为见 [卡牌库导入总结](../../../卡牌库/卡牌导入总结.md) 与 `Runtime/ActionCatalog.NewCards.cs`。数据校核状态和 `open_items` 仍以数据库为准。`01008` 的半径 2 与 `01025` 的角色中心按主创确认口径接入运行时，数据库中的对应参数同步状态以 `卡牌库/test.db` 为准。

## 使用

给用到它的包（如 `com.unfreeze.eternity.battleflow`）的 asmdef 加上 `Unfreeze.Eternity.Cards` 引用。

替换 `TestBattleContent` 的临时定义：

```csharp
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Cards;

// 原：Dictionary<string, ActionDefinition> actions = TestBattleContent.CreateActionCatalog();
Dictionary<string, ActionDefinition> actions = ActionCatalog.CreateSupportedDefinitionMap();
```

`TestBattleContent.TestDeckOrder` 是 test 牌组顺序，不是目录数据；可继续保留在测试内容里，或迁到 `TestBattleConfigAsset`。

展示/奖励候选：

```csharp
RuntimeActionInfo info = ActionCatalog.GetInfo("01003");
string name = info.NameZh;
string english = info.NameEn;
string rarityZh = info.RarityZh;
string description = info.Description;
bool playable = ActionCatalog.IsSupported(info.Id);
```

生成牌仍共享同一份定义：`ActionCatalog.GetDefinition("01014")` 生成的 01015、`ActionCatalog.GetDefinition("01028")` 生成的 01005，都引用目录里同一个 `ActionDefinition` 实例。效果基元也是共享单例；56 张牌中的伤害、移动、生成牌、逆构标记、触发、条件分支、弃牌选择与重复等分别引用战斗包/角色包中的同一个基元定义，不同数值只体现在每张牌的参数对象里。

## 效果基元与生成牌解析

- `ActionCatalog.EffectRegistry`：通用基元（`BasicEffects`）、逆构基元（`CounterEffects`）与第二批共享基元（`AdvancedEffects`）的 ID 注册表；按 ID 取定义失败会抛 `KeyNotFoundException`。
- `ActionEffectSchedules`：把数据库生成的 `GeneratedCardMetadata.EffectSchedules` 转成战斗包的 `EffectMetadata` / 条件 / 重复次数表达式。当前 `01013`、`01016`、`01018`、`01024`、`01027`，以及第二批的 `01039`、`01045`、`01053` 等行的 timing、触发事件、条件、持续时间和 repeat 字段由生成数据驱动；效果类型与数值参数仍在 `ActionCatalog.cs` / `ActionCatalog.NewCards.cs`。
- 56 张牌的拼接写法见 `Runtime/ActionCatalog.cs`（前 29 张）与 `Runtime/ActionCatalog.NewCards.cs`（01030–01056）：`AddEffect(registry, ActionEffectTypeMap.GetEffectId(effect_type), 参数)`；触发/条件/重复使用 `EffectMetadata` 与 `sequence.effect` / `conditional.effect` / `repeat.effect`，不再使用每牌一个的 `DelegateInstruction` 或 `*Instruction`。
- `ActionCatalogDefinitionResolver.Instance`：把 `ActionCatalog.TryGetDefinition` 暴露给战斗包的 `IActionDefinitionResolver`。战斗引擎若要执行 `generate.cards`，必须在战斗开始前（场景/工厂组装阶段）调用 `engine.SetActionDefinitionResolver(...)`；`TestBattleEngineFactory` 已接入。
- UI 通过 `EffectKind`、参数对象和 `ActionEffectQueries` 读取信息，不再模式匹配具体 instruction 类型。
- `ActionEffectTypeMap` 是固定的数据库 `effect_type` → 战斗效果基元 ID 映射；`ActionEffectTypeMap.All` 可供后续生成器/校验工具读取，未知 `effect_type` 会显式抛异常。test.db v0.2 的 42 种类型现已全部对应到已实现基元。

### 固定映射（test.db v0.2 的 42 种 effect_type）

| `effect_type` | 基元 ID | 当前状态 |
|---|---|---|
| `damage_single` | `damage.single` | 已实现 |
| `damage_area` | `damage.area` | 已实现 |
| `draw_cards` | `draw.cards` | 已实现 |
| `discard_all_hand` | `discard.all_hand` | 已实现 |
| `gain_time_ruler` | `time.gain` | 已实现 |
| `modify_cost` | `cost.modify` | 已实现 |
| `block_draw` | `draw.block` | 已实现 |
| `set_disposition` | `disposition.set` | 已实现 |
| `move` | `move.path` | 已实现 |
| `teleport` | `teleport` | 已实现 |
| `apply_status` | `status.apply` | 已实现 |
| `generate_cards` | `generate.cards` | 已实现 |
| `apply_counter_mark` | `counter.mark` | 已实现 |
| `draw_to_hand_size` | `draw.to_hand_size` | 已实现 |
| `exhaust_hand_cards_by_tag` | `exhaust.hand_by_tag` | 已实现 |
| `exhaust_selected_hand_cards` | `exhaust.selected_hand` | 已实现 |
| `increase_counter_capacity` | `counter.increase_capacity` | 已实现 |
| `move_with_damage` | `move.with_damage` | 已实现 |
| `refund_time_ruler` | `time.refund` | 已实现 |
| `set_instance_cost` | `cost.set_instance` | 已实现 |
| `summon_unit` | `summon.unit` | 已实现 |
| `discard_selected_hand_cards` | `discard.selected_hand` | 已实现 |
| `discard_deferred_hand_card` | `discard.deferred` | 已实现 |
| `move_away_from_target` | `move.away_from_target` | 已实现 |
| `schedule_secondary_card` | `schedule.secondary_card` | 已实现 |
| `teleport_recorded` | `teleport.recorded` | 已实现 |
| `mirror_damage_type` | `damage.mirror_type` | 已实现 |
| `interrupt_move_intent` | `intent.interrupt_move` | 已实现 |
| `modify_iai_splash` | `iai.splash` | 已实现 |
| `modify_iai_behind` | `iai.behind` | 已实现 |
| `modify_iai_damage` | `iai.damage_bonus` | 已实现 |
| `double_counter_damage` | `counter.damage_double` | 已实现 |
| `gain_iai_on_counter` | `counter.gain_iai` | 已实现 |
| `arm_next_insight_double` | `insight.double_next` | 已实现 |
| `play_exhausted_iai` | `exhaust.play_iai` | 已实现 |
| `double_movement_limit` | `movement.double_limit` | 已实现 |
| `play_when_discarded` | `discard.play_when_discarded` | 已实现 |
| `cost_zero_when_counter_marked` | `cost.zero_when_counter_marked` | 已实现 |
| `cost_reduction_per_discard` | `cost.reduction_per_discard` | 已实现 |
| `damage_per_insight_in_hand` | `damage.per_insight_in_hand` | 已实现 |
| `damage_area_shield_break_repeat` | `damage.area_shield_break_repeat` | 已实现 |
| `sector_damage` | `damage.sector` | 已实现 |

映射关系固定；后续生成器必须使用上表，不能按卡牌另造基元 ID。

数值/数量参数使用 `ValueExpression`（常量、动态 X、`played_cards_before`、步骤变量与四则运算）；当前 `01017`、`01021`、`01022`、`01026` 使用前一步效果写入的步骤变量，`01027` 使用 `played_cards_before`，其他已支持牌使用常量。表达式契约见战斗包 README。

## 数据生成

全量展示数据由脚本从 `卡牌库/test.db` 生成，不要手改：

```powershell
python 卡牌库/tools/generate_runtime_catalog.py
python 卡牌库/tools/generate_runtime_catalog.py --check
```

输出：`Runtime/Content/GeneratedCardMetadata.g.cs`，类 `GeneratedCardMetadata`（生成 56 个 `RuntimeActionInfo` 与 89 条 `RuntimeActionEffectSchedule`）。生成器已读取 `action_effects` 的 `timing`、`trigger_event`、`condition`、`duration_kind`、`duration_rounds`、`repeat`、`repeat_count_formula` 与 `each_repeat_is_segment`，`ActionEffectSchedules` 会使用这些数据构造触发元数据、条件与 repeat 次数。战斗用 `ActionDefinition` 的 56 张牌效果类型/数值/参数组合在 `Runtime/ActionCatalog.cs` 与 `Runtime/ActionCatalog.NewCards.cs` 中手写；修改这些内容时仍需同步该文件。当前范围模板几何（`disk_r1_attack`、`disk_r2 attack`、`disk r6 attack`、`disk_r3_attack`、`disk_r5_attack`）也在 `ActionCatalog.cs` 中镜像，修改 `area_templates` 后需同步。

## 当前剩余事项

- 全部 56 张牌的战斗 `ActionDefinition` 已接入；第二批包含延迟派生牌、意图打断、弃牌选择、居合/逆构架势、额外灵光打出、消耗堆居合等机制；主创确认的 01010 移动→伤害→移动、01019 射程=烧掉手牌数 X、01008 诱饵使用 `Decoy`（1 HP、半径 2）、01025 角色中心且抽牌堆为空时可打出，均已接入。引擎已提供 X 费/费用修正、动态射程、打出限制、落点前置校验、`Decoy` 召唤模板、统一选牌需求查询和 `TauntStatusRangeProvider`。
- `卡牌库/test.db` 中 `01008` 的 `taunt_radius=1`、`taunt` 状态规则半径 1，以及 `01025` effect 级 `area_center=target_cell` 仍是旧数据；运行时已按主创确认口径处理，数据库同步待完成。
- 01013 的 `CardTargeted` 已按主创确认实现：条件在选目标时判定，返还延迟到目标牌结算后；触发绑定目标，重复施加只累加状态/触发的持续轮数，不新增实例或叠加层数。01018/01024 暂按“装备后持续到战斗结束”接入；战斗包已支持牌离开 `Attached` 时移除其来源触发器（`TriggerRegistry.RemoveBySource`），用于后续卸下/破坏附件清理。
- UI 会话提出的 C2 每牌有序操作序列（`select_hand_cards` / `move_path` 等输入步骤）尚未建模；当前目录提供基础字段与 `Description`。
- 运行时读取 SQLite；本包只使用生成后的 C# 数据。

## 测试

```powershell
dotnet run --project Tools/CardCatalog.Tests/CardCatalog.Tests.csproj -c Release
```

26 项通过：全量元数据、目录查找、可用性、56 个战斗定义的结构、42 种 effect_type 固定映射与全部实现校验、基元共享单例、非法 ID/参数早失败、生成牌按 ID 解析与前置失败、打击/绝空/回避/生成牌/见切标记的实际战斗验证、新接入牌的区域/丢弃抽牌/消耗计数组合验证、`CardTargeted` 触发、击杀/未击杀分支、装备触发、按已打牌数重复、X 费/费用改写/诱饵/移动→伤害→移动/选牌传送/抽牌限制的实际战斗验证、见切自动选牌跳过已标记牌与标记基元参数，以及第二批 27 张的弃牌/成本/延迟/架势/意图/区域/触发机制验证。
