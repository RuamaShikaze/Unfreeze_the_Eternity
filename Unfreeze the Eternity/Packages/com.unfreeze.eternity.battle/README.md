# Unfreeze the Eternity — 战斗核心包

包名：`com.unfreeze.eternity.battle`  
版本：`0.3.0`  
目标：Unity 2022.3，核心逻辑为纯 C#，不依赖 `UnityEngine`。  
规则口径：[战斗会话规则口径确认 v0.1](../../../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)（主创答复与实现默认口径都记录在那里）。

本包是战斗**逻辑**，不含具体卡牌效果设计、敌人 AI、界面与表现。卡牌设计/内容会话负责每张 `ActionDefinition` 的类别、费用、射程、范围模板与效果基元引用/参数组合；敌人 AI/内容会话负责意图规划；UI 会话负责输入与展示。

行动分类枚举 `ActionCategory` 现包含 Attack / Insight / Equipment / Status / Quest / Story / Special / Assist；后五类当前仅为分类标签，尚未定义专属战斗机制。

## 1. 程序集与目录

```text
Packages/com.unfreeze.eternity.battle/
  Runtime/
    Core/        Unfreeze.Eternity.Battle.Core       数据、时序、牌堆、伤害、移动、目标、敌方阶段执行
    Characters/  Unfreeze.Eternity.Battle.Characters 逆构模块（独立程序集，按需注册）
    Unity/       Unfreeze.Eternity.Battle.Unity      一个 MonoBehaviour 宿主 + ScriptableObject 配置 + 调试内容
  package.json
  README.md
```

引用关系：

- `Battle.Core` → `Map.Core`、`Map.Queries`（不依赖 `UnityEngine`）。
- `Battle.Characters` → `Battle.Core`、`Map.Core`、`Map.Queries`（不依赖 `UnityEngine`）。
- `Battle.Unity` → `Battle.Core`、`Battle.Characters`、`Map.Core`、`Map.Queries`、`Map.Unity`。

离线验证工程（不挂 Unity）：

```text
Tools/
  BattlePackage.Core/       用 netstandard2.1 只编译 Core + 地图包源码
  BattlePackage.Characters/ 用 netstandard2.1 编译 Characters + Core + 地图包源码
  BattlePackage.Unity/      用 netstandard2.1 + Unity 2022.3 的 UnityEngine 程序集编译 Unity 适配层
  BattleCore.Tests/         控制台测试运行器（net7.0），102 项测试
```

## 2. 模块划分（为什么这样拆）

| 关注点 | 类/文件 | 说明 |
|---|---|---|
| 回合/整轮时序 | `TurnScheduler` | 回合开始顺序、敌方阶段、轮末清理、下一回合 |
| 每张牌的时序 | `ActionResolver` + `ActionDefinition.Effects` | 支付→打出计数→“打出时”触发→按顺序执行 `EffectUse`→“结算后”触发→去向；“每张牌自己的顺序”写在行动定义里 |
| 效果基元 | `EffectPrimitives.cs` / `BasicEffects.cs` | 基本效果定义是共享、无状态单例；卡牌只保存“基元引用 + 参数”的有序 `EffectUse` 列表 |
| 伤害/护盾 | `DamageResolver` / `DamageSystem.cs` | 只负责伤害段与系数；不知道回合、牌、逆构 |
| 牌堆/手牌 | `CardPileService` | 抽牌、弃牌、消耗、附着、洗牌；不知道回合阶段 |
| 时尺 | `TimeRulerService` | 重置、消耗、延长、上限 |
| 回合内修正 | `TurnState` | 费用修正、无法抽牌、本回合已打出数 |
| 触发 | `TriggerRegistry` | 注册顺序执行、快照调度，保证新装的触发不计入本次 |
| 目标/范围 | `ActionTargeting` + 地图包 | 射程：六边形距离 + 地图攻击线遮挡；范围：`RegionDefinition` + `RegionPlacementQuery` |
| 移动 | `BattleBoard`、`BattleTraversalRules`、`BattleEngine.MoveUnitAlongPath` | 占位、幽灵词条、连接/楼梯、闪现落点校验 |
| 敌方阶段 | `EnemyPhaseExecutor` + `EnemyIntent` | 按速度执行锁定的意图；意图步骤可含移动、攻击或“移动后攻击” |
| 逆构 | `Characters/CounterModule.cs` | 仅通过核心的 `IActionPlayHandler`、`IDamageInterceptionModule`、`IRoundEndListener` 三个钩子接入；核心不引用它 |

核心的程序集不包含任何“逆构”字样；`Characters` 程序集可以整体替换/删除而不影响基础战斗。

## 3. 规则实现摘要

完整口径见 AI交流区文档；这里只列实现要点：

- **回合开始**：恢复时尺（50+重置修正，封顶）→ 回合开始时触发 → 抽 5 → 规划并锁定敌方意图。
- **结束回合**：回合结束触发 → 手牌进弃牌堆 → 清除本回合作用域修正/触发 → 敌方阶段 → 轮末状态递减、逆构准备区清空 → 下一回合。
- **敌方速度**：速度大者先；同速按单位 ID 升序。每个敌人完整执行自己的意图步骤。
- **时尺**：本回合内可超过 50；当前实现仍保留可配置上限（默认 999 占位，主创“无硬上限”口径尚未同步）。X 费：X 是修正前变量，费用修正作用于 X，正常 X 费扣空当前时尺；置零时实付 0、X=0；最终费用向下取整、下限 0。费用修正为当前回合全局、同类可叠加。
- **伤害段**：每个造成伤害条目是一段。普通：本体 ×1 / 护盾 ×0.5；EMP：本体 ×0.5 / 护盾 ×1。先按对盾系数取整、盾吸收，溢出再按对体系数取整。每段独立结算。
- **效果组合**：基本效果模板全局单例（如 `damage.single`、`move.path`、`generate.cards`、`counter.mark`），数值/伤害类型/生成牌 ID 等是卡牌自己的参数；生成牌按行动 ID 解析，运行时引擎通过 `SetActionDefinitionResolver` 获得解析器。非法基元 ID、参数类型/取值错误在组合或预检时显式失败，不静默变成空效果。
- **数值表达式**：数值/数量参数使用 `ValueExpression`（常量、`cost_x`、`played_cards_before`、步骤变量与 `+ - * /`），全程浮点、最终落地向下取整。步骤变量通过 `EffectContext.SetVariable/TryGetVariable` 在同一张牌的相邻步骤之间传递。
- **逆构**：
  - 标记牌只能“支付固有时进入准备区”打出；准备区容量初值 1，可被效果增加。
  - 队列 FIFO；超出容量时移除队首，去标记并进弃牌堆。
  - 未触发准备牌在敌方阶段之后（整轮结束）清除，去标记并进弃牌堆。
  - 敌方攻击命中玩家的**每一段**消耗一张准备牌；该段取消、按顺序立即完整结算准备牌（目标/中心为触发攻击的敌人），结算后去标记进弃牌堆。准备时保存的 `ActionPlayRequest`（移动路径、选中手牌等）会带入触发结算；因此标记的移动牌在触发结算阶段真正移动，触发它的那一段仍无效。
  - 触发结算中移动玩家后，触发本次逆构的那一段对玩家无效；之后其他段按新位置结算。
- **移动**：行走至多 N 格，路径由调用方给出；普通规则不能进入/停留在其他单位格；带 `MovementTraits.Ghost`（幽灵）可以穿过单位但不能停留，且仍不能穿越不可通行地形；楼梯/连接算一步；闪现忽略路径、落点必须在边界内、可战斗、可通行且未被占用。
- **目标**：`Self` / `SingleEnemy` / `Cell`；`Range` 对中心和单位目标均按六边形距离与地图攻击线遮挡（`cell.blocks_attack_range`）校验。
- **触发**：`CardPlayed` 在本牌自身效果之前触发，`CardResolved` 在之后；本次出牌中新安装的触发不会因本次出牌触发。计数“本回合已打出”在自身效果前加一，同时上下文提供不含自身的 `PlayedCardsBeforeThisCard`。
- **状态**：`RemainingRounds` 按整轮计数，在轮末递减；`-1` 为永久。
- **战斗结束**：玩家死亡 / 敌人全灭自动结束；`EndBattle(outcome, reason)` 供其他事件结束本场战斗。

## 4. 纯 C# 使用示例

```csharp
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Characters;
using Unfreeze.Eternity.Map;

var map = new HexMap("demo");
HexCell start = map.AddCell(new HexCoord(0, 0));
HexCell enemyCell = map.AddCell(new HexCoord(2, 0));

var engine = new BattleEngine(map, new BattleRules(), new SeededRandom(42));
var counter = new CounterModule(engine);          // 如不需要逆构，可以不注册

BattleUnit player = engine.AddPlayer("主角", 40, 0, start.Id);
BattleUnit enemy = engine.AddEnemy("敌人", 20, 0, 5, enemyCell.Id);

var strike = new ActionDefinition
{
    Id = "strike",
    Name = "打击",
    Category = ActionCategory.Attack,
    BaseCost = 15,
    TargetMode = TargetMode.SingleEnemy,
    Range = 5
};
strike.AddEffect(BasicEffects.DamageSingle, new DamageSingleParameters(6, DamageType.Emp));
engine.Cards.CreateCardInDrawPile(strike);

engine.StartBattle();                              // 自动开始第 1 回合、抽 5
ActionInstance first = engine.Cards.Hand[0];
engine.PlayCard(first.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
engine.EndPlayerTurn();                            // 敌方阶段、轮末、下一回合
```

若想先看伤害而不经过回合：

```csharp
engine.Damage.Deal(new DamageSegment
{
    Target = enemy,
    Source = player,
    Amount = 6,
    Type = DamageType.Emp,
    Origin = DamageOrigin.CardEffect
});
```

完整 API 见源码注释与下面“扩展点”。

## 5. 扩展点（给内容/卡牌/敌人/UI 会话）

| 扩展点 | 用途 |
|---|---|
| `ActionDefinition` | 一张行动的数据：类别、费用（固定/X）、目标模式、射程/动态射程、区域模板、打出限制、消耗/武备、移动词条、有序 `EffectUse` 列表 |
| `EffectUse` / `EffectMetadata` / `EffectParameters` | 一张牌对共享基元的一次引用 + 本牌参数 + 可选触发元数据（`Resolve`/`Trigger`、触发事件、条件、持续时间）；参数对象不是效果实现 |
| `ValueExpression` | 组合式数值表达式：常量、`X`、`PlayedCardsBefore`、自定义步骤变量与四则运算；`EvaluateInt` 负责最终向下取整 |
| `IEffectDefinition` / `EffectDefinition<T>` | 基本效果模板的契约与类型化基类；无战斗状态，所有 per-play 状态放在 `EffectContext` |
| `BasicEffects` / `EffectRegistry` | 通用内置基元单例与 ID 注册表；`ActionCatalog.EffectRegistry` 同时包含通用基元和逆构基元 |
| `CounterEffects` | 首位角色的逆构专属基元（当前为 `counter.mark` / `counter.increase_capacity`） |
| `ActionEffectQueries` | UI/工具用只读查询：是否含某类效果、总移动步数、生成牌 ID 列表；会递归进入高阶基元，不再依赖具体实现类 |
| `IActionDefinitionResolver` / `BattleEngine.SetActionDefinitionResolver` | 让 `generate.cards` 按行动 ID 解析共享 `ActionDefinition`；未注册时在付费用前显式失败 |
| `IEffectInstruction` / `DelegateInstruction` | 旧自定义代码回调的**兼容入口**，仅保留给低层扩展/测试；内容牌不应再用每牌 Delegate |
| `EffectContext` | 当前行动、施动者、目标、中心、X、请求（`MovePath`、`SelectedCardIds`）、区域解析、`TriggerInfo`、步骤变量、结果去向覆盖 |
| `IEnemyIntentStep` / `IEnemyIntentPlanner` | 自定义意图步骤、意图规划（AI 会话实现） |
| `IActionPlayHandler` | 接管一张牌的打出流程（逆构模块用；其他流派可复用） |
| `IDamageInterceptionModule` | 在伤害段生效前拦截（逆构/格挡等） |
| `IRoundEndListener` | 整轮结束清理回调（逆构准备区清空用） |
| `BattleEngine.Events` | 全量结构化事件（`BattleEvent`），可订阅 `Published` 给表现层/日志 |
| `CounterModule` | 逆构独立模块：`MarkForCounter`、`RemoveCounterMark`、`IncreaseCapacity`、`PreparedCards` |

### 效果基元总览（21 / 21）

| ID | 参数类型 | 作用 |
|---|---|---|
| `damage.single` | `DamageSingleParameters` | 对当前单体目标造成一段伤害（数值、普通/EMP） |
| `damage.area` | `DamageAreaParameters` | 对行动范围内每个单位各造成一段伤害 |
| `draw.cards` | `DrawCardsParameters` | 抽牌 |
| `draw.to_hand_size` | `DrawToHandSizeParameters` | 将手牌补至指定张数（遵守手牌上限与封锁抽牌） |
| `discard.all_hand` | `DiscardAllHandParameters` | 弃掉全部手牌，可把弃牌张数写入步骤变量 |
| `exhaust.hand_by_tag` | `ExhaustHandCardsByTagParameters` | 消耗手牌中所有匹配行动 ID 或运行时标签的牌，并绑定数量 |
| `exhaust.selected_hand` | `ExhaustSelectedHandCardsParameters` | 消耗 `SelectedCardIds` 中的手牌，支持最少/最多张数并绑定数量 |
| `time.gain` | `GainTimeRulerParameters` | 增减时尺 |
| `time.refund` | `RefundTimeRulerParameters` | 返还时尺（触发/条件由后续契约负责） |
| `cost.modify` | `AddCostModifierParameters` | 增加本回合费用修正 |
| `cost.set_instance` | `SetInstanceCostParameters` | 改写本牌实例的“固有时”，仅固定费用牌，战斗内持续 |
| `draw.block` | `EmptyEffectParameters` | 封锁本回合抽牌 |
| `disposition.set` | `SetDispositionParameters` | 覆盖本行动结算后的去向 |
| `move.path` | `MovePathParameters` | 消耗请求路径移动至多 N 步（可附带移动词条） |
| `move.with_damage` | `MoveWithDamageParameters` | 沿路径移动，对经过格子的目标阵营单位逐格造成伤害；可穿过单位 |
| `teleport` | `TeleportParameters` | 传送到固定格，或 `ToTargetCell()` 指定的行动中心格 |
| `status.apply` | `ApplyStatusParameters` | 施加状态（持续轮数、目标、层数） |
| `generate.cards` | `GenerateCardsParameters` | 按行动 ID 生成若干张牌到指定牌区 |
| `summon.unit` | `SummonUnitParameters` | 在选定中心格召唤单位，支持属性、嘲讽、临时生命周期 |
| `counter.mark` | `MarkCounterParameters` | 选择/自动选择一张合法手牌标记为逆构准备牌（排除自身与已标记牌） |
| `counter.increase_capacity` | `CounterCapacityParameters` | 本场战斗内提高逆构准备区容量 |

42 种 `effect_type` 现在都有对应基元。当前 56 张已接入牌使用 `damage.single`、`damage.area`、`move.path`、`move.with_damage`、`generate.cards`、`counter.mark`，以及第二批的弃牌选择、费用规则、居合/逆构架势、意图打断、额外打出与延迟派生等共享基元（`AdvancedEffects`）；新增只使用现有能力的牌时不需要新增 C# 效果类。

### 扩展基元行为说明

- `draw.to_hand_size`：按当前手牌数补到目标张数，底层仍走 `CardPileService.Draw`，所以手牌上限与 `BlockDraw` 都生效。
- `exhaust.hand_by_tag`、`exhaust.selected_hand`：按顺序消耗手牌并可通过 `CountVariable` 绑定步骤变量（例如 `x`）；选牌不足、选中牌已不在手牌或数量超过上限会抛 `BattleRuleException`。
- `move.with_damage`：参数 `PassThroughUnits` 为 true（默认）时给移动加 `Ghost` 语义，经过的目标阵营单位在移动完成后各受一段伤害；UI 用 `ActionEffectQueries.GetMovementTraits` 得到包含 `Ghost` 的寻路词条，`TotalMoveSteps` 也会计入该基元。
- `time.refund` 本身只负责把时尺加回；触发时点/条件由 `EffectUse` 的触发元数据提供（01013 的接法见下节）。
- `cost.set_instance` 写入当前 `ActionInstance.InstanceCostOverride`；费用修正仍在该值上计算，`SetInstanceCost` 不接受 X 费行动。
- `summon.unit` 当前每次使用只能召唤 1 个单位（`Count` 必须为 1）；正数 `DurationRounds` 会在整轮结束时递减并到期移除，-1 表示永久。嘲讽状态 `taunt` 的层数存放了 `TauntRadius`，敌人 AI 的 `IEnemyTauntRangeProvider` 仍需读取它才能强制执行半径。
- `discard.all_hand` 改为 `DiscardAllHandParameters`（旧的无参数调用不再适用）；`teleport` 保留固定格构造，并新增 `TeleportParameters.ToTargetCell()`。

### 触发元数据与 `CardTargeted`

简单触发不新增效果实现，而是通过 `EffectUse` 上的 `EffectMetadata` 声明：

```csharp
card.AddEffect(
    BasicEffects.RefundTimeRuler,
    new RefundTimeRulerParameters(2),
    EffectMetadata.Trigger(
        TriggerType.CardTargeted,
        EffectDuration.Rounds(2),
        EffectConditions.TargetHasStatus("dao_wen")));
```

- `EffectMetadata.Resolve(condition = null)`：立即结算；传入条件时条件满足才执行。
- `EffectMetadata.Trigger(triggerEvent, duration, condition = null)`：注册触发，事件发生且条件成立时执行。
- 触发事件目前包括 `TurnStarted`（`turn_start`）、`TurnEnding`、`CardPlayed`（`card_played`）、`CardResolved`、`CardTargeted`（`card_targeted`）、`UnitDied`、`RoundEnded`。
- 持续时间：`EffectDuration.Instant`、`.Turn`、`.Rounds(n)`、`.Battle`、`.Permanent`；`Instant` 不能用于触发。`Rounds(n)` 在整轮结束时递减，`Turn` 在玩家回合结束清理。
- 条件：`EffectConditions.TargetHasStatus(statusId)`、`EffectConditions.TargetDiedFromThisAttack`、`EffectConditions.TargetSurvivedThisAttack`。触发器条件在发生事件的上下文里检查，而不是安装时检查。
- 触发步骤在牌结算走到该步时安装，不会在同一次结算中立即执行；触发回调沿用来源牌、施动者、X 与 `played_cards_before`，并拿到事件目标（如果有）。`CardPlayed` / `CardResolved` 使用预先快照，因此一张牌安装的触发不会听见自己那次事件。
- `CardTargeted` 在目标解析完成且牌已支付/移出手牌后派发（普通出牌流程；被 `IActionPlayHandler` 接管的准备牌不派发），但其触发**效果延迟到该牌全部结算完成之后执行**。触发条件仍在目标选定事件发生时判定；`BattleTriggerContext.TargetUnit` 是单体目标，`TargetCellId` 是目标格。
- `CardTargeted` 触发会绑定到安装时选定的目标单位，只响应目标为该单位的后续事件；同一来源卡牌定义、同一效果、同一目标重复安装时不新增触发，只增加现有触发的持续轮数。通过 `apply_status` 重复施加同一状态时同样只延长剩余回合数，不新增状态实例、不叠加状态层数或退款触发（状态与触发的新时长按加法累加）。
- `01013` 的接法是：`status.apply` 后接一条 `time.refund(2)`，元数据使用 `CardTargeted` + `TargetHasStatus("dao_wen")` + `Rounds(2)`；条件在目标选择时成立，返还则在目标牌结算完成后执行。01018/01024 的装备触发使用 `TurnStarted`/`CardPlayed` + `Battle`；牌离开 `Attached` 时其来源触发会被移除。

### 高阶控制流基元

需要组合步骤时使用三个共享高阶基元；它们仍是单例定义，参数里持有子 `EffectUse` 列表，子步骤只允许 `Resolve` 元数据：

| ID | 参数类型 | 作用 |
|---|---|---|
| `sequence.effect` | `SequenceEffectParameters` | 顺序执行子步骤，共享同一 `EffectContext` 与步骤变量，适合变量链 |
| `conditional.effect` | `ConditionalEffectParameters` | 用 `IEffectCondition` 选择 `ThenEffects` 或 `ElseEffects` |
| `repeat.effect` | `RepeatEffectParameters` | 先求值 `Count`，再把 `Body` 重复执行；每次伤害执行各自形成独立伤害段 |

```csharp
// 01016：攻击后按本次伤害结果分支。
card.AddEffect(
    BasicEffects.Conditional,
    new ConditionalEffectParameters(
        EffectConditions.TargetDiedFromThisAttack,
        new[] { setDispositionTop, setCostZero },
        new[] { setDispositionDiscard, setCostTwenty }));

// 01027：按已出牌数重复一段伤害。
card.AddEffect(
    BasicEffects.Repeat,
    new RepeatEffectParameters(
        ValueExpression.PlayedCardsBefore,
        new[] { new EffectUse(BasicEffects.DamageSingle, new DamageSingleParameters(3, DamageType.Normal)) }));
```

`ActionEffectQueries` 的移动、生成牌等查询会递归进入这三个高阶基元；触发步骤应挂在最外层效果上，不应放进子步骤列表。依赖本次伤害结果的条件使用 `EffectContext.TargetWasDamagedThisAttack` / `TargetDiedFromThisAttack` / `TargetSurvivedThisAttack`。

### 手牌多选入口

- `ActionEffectQueries.GetHandSelectionRequirement(definition)` 是 UI 的统一入口，返回 `ActionHandSelectionRequirement`：`HasSelection`、`RequiresSelection`、`MinimumCount`、`MaximumCount`（-1 表示不限）。UI 不应按卡牌 ID 或具体效果类分支。
- `ExhaustSelectedHandCards` 报告其最小/最大张数；`MarkCounter` 报告可选单张（0–1）。查询会递归进入高阶基元。
- 提交时把所选牌实例 ID 放进 `ActionPlayRequest.SelectedCardIds`；动态射程牌用 `ActionDefinition.ResolveRange(engine, card, request)` 计算合法目标格。01019 的射程公式就是选中手牌数 X，至少选 1 张。
- 当前拖拽 UI 的多选交互由 UI 会话实现；战斗侧只提供需求查询、射程计算与请求校验。

### 召唤模板与诱饵

- `SummonUnitTemplate` 是可复用的召唤单位数据/行为模板；`Decoy` 是标准诱饵模板：1 HP、0 护盾、0 速度、嘲讽半径 2、持续 2 轮。
- `SummonUnitParameters` 新增 `SummonUnitParameters(SummonUnitTemplate template, int count = 1)`，原字段构造继续可用。召唤完成后会调用 `template.OnSummoned(engine, unit)`，后续诱饵变体可继承 `Decoy` 并覆写该 hook。
- 01008 可接成 `new SummonUnitParameters(new Decoy())`；卡牌库的旧诱饵参数（半径仍为 1）需由卡牌会话同步到新默认值。

### 费用修正与 X 费

- `BattleEngine.CalculateCost(card)` 返回实际支付时尺；`CalculateXValue(card)` 返回 X 费行动在修正前的 X（固定费牌为 0）。
- 费用修正全部计算完成后向下取整，下限 0。当前 `AddCostModifier` 是本回合全局修正，并作用于 X 费。
- X 是修正前的变量，费用修正作用于 X，效果使用 X；X 可为小数。正常 X 费行动扣空当前剩余时尺，因此先求出使“修正后的价格 = 当前时尺”的修正前 X。例：时尺 50、-20% 修正 → 实付 50、效果 X=62.5；`set_to_zero` 时实付 0、X=0。费用修正也可以用固定值；当前实现会调整 X 以保持上述支付规则。
- 结算后才出现的费用变化不追溯本次 X。`EffectContext.X`、`ValueExpression.X` 与 `ActionInstance.LockedX` 现在是 `double`；效果数值仍按各自规则的最终向下取整落地。

### 动态射程、打出限制与落点校验

- `ActionDefinition.PlayRestriction` 使用 `PlayRestrictionKind`；当前实现了 `DrawPileEmpty`，在支付和移出手牌前由 `BattleEngine.GetPlayRestrictionFailure(card)` 校验。UI 的 `GetPlayBlockReason` 也会显示不满足条件。
- `ActionDefinition.RangeFormula` 使用 `ActionRangeFormula`；当前提供 `ActionRangeFormula.SelectedCardCount(multiplier = 1, offset = 0)`，可按选中的手牌数计算射程（x、2*x、x+1）。`ActionTargeting.Resolve(engine, card, request)` 会用 `ActionPlayRequest.SelectedCardIds` 计算本次射程；固定射程仍使用 `Range`。
- 01019 的引擎侧已支持 `TargetMode.Cell` + `RangeFormula = SelectedCardCount()` + `exhaust.selected_hand` + `teleport`；UI 需要先收集手牌选择，再把 `SelectedCardIds` 与目标格一起提交。仅通过 `ActionDefinition` 的旧重载做目标校验时无法解析动态射程。
- `ActionEffectQueries.RequiresOpenTargetCell(definition)` 识别“召唤单位”或“传送至目标格”的牌；这类 `TargetMode.Cell` 行动的目标格必须在支付前存在、可战斗、可通行且没有存活单位。UI 的合法格预览与 `ActionTargeting` 都会做此校验，避免费用已付后 `Board.Place` 才失败。

### 附件触发器清理

`TriggerRegistry.RemoveBySource(card)` 可移除由某张来源牌安装的触发器；`CardPileService` 在牌从 `Attached` 区移出时会自动调用。装备被卸下/移回牌组后，其 `CardPlayed`、`TurnStarted` 等触发不会继续响应。非装备牌（例如 01013）的触发仍按 `Rounds` / `Battle` 等生命周期管理。

### 数值表达式契约

```csharp
new DamageSingleParameters(ValueExpression.X / 4, DamageType.Normal)
new DamageSingleParameters(ValueExpression.Variable("focus") * ValueExpression.PlayedCardsBefore, DamageType.Normal)
```

- `ValueExpression.X` 对应内建变量 `cost_x`（由修正前 X 注入，可为小数）；`ValueExpression.PlayedCardsBefore` 对应 `played_cards_before`。
- 步骤变量是 `EffectContext` 级别的，只在一张牌的一次结算内有效；`SetVariable` 不允许覆盖内建变量名。
- 当前 Expression 化参数：`DamageSingleParameters.Amount`、`DamageAreaParameters.Amount`、`DrawCardsParameters.Count`、`DrawToHandSizeParameters.HandSize`、`GainTimeRulerParameters.Amount`、`RefundTimeRulerParameters.Amount`、`AddCostModifierParameters.Value`、`SetInstanceCostParameters.Cost`、`GenerateCardsParameters.Count`、`MoveWithDamageParameters.Amount`。移动步数、持续轮数、堆叠数、格子 ID 等结构性整数仍保持 `int`。
- 常量表达式在构造参数时仍执行非负校验；动态表达式在最终取值时检查变量存在、除零和整数范围。

### 卡牌内容示例（组合基本效果）

```csharp
// 像 袈裟斩 这样的多段时序：共享基元 + 本牌参数，按顺序拼接。
var card = new ActionDefinition
{
    Id = "kesa",
    Name = "袈裟斩",
    Category = ActionCategory.Attack,
    BaseCost = 20,
    TargetMode = TargetMode.SingleEnemy, // 或按需要 Self/Cell
    Range = 5
};
card.AddEffect(BasicEffects.MovePath, new MovePathParameters(1));
card.AddEffect(BasicEffects.DamageSingle, new DamageSingleParameters(5, DamageType.Normal));
card.AddEffect(BasicEffects.MovePath, new MovePathParameters(1));
// 调用方在 ActionPlayRequest.MovePath 中给出两格路径，两条 move.path 会依次消耗。
```

也可以走 ID 注册表（便于以后从版本化数据生成）：

```csharp
var effects = new EffectRegistry(BasicEffects.All);
card.AddEffect(effects, EffectIds.DamageSingle, new DamageSingleParameters(6, DamageType.Emp));
```

每张牌的不同行为放在行动定义自己的效果列表中；回合时序（何时抽牌、何时敌人出手）在 `TurnScheduler`，不要写进行动效果。

## 6. 编译与测试

```powershell
dotnet build Tools/BattlePackage.Core/BattlePackage.Core.csproj -c Release
dotnet build Tools/BattlePackage.Characters/BattlePackage.Characters.csproj -c Release
dotnet build Tools/BattlePackage.Unity/BattlePackage.Unity.csproj -c Release
dotnet run --project Tools/BattleCore.Tests/BattleCore.Tests.csproj -c Release
```

- Core / Characters 以 netstandard2.1 编译（0 警告、0 错误），不引用 UnityEngine。
- Unity 适配层用 Unity 2022.3 的 `UnityEngine.CoreModule.dll` / `UnityEngine.JSONSerializeModule.dll` 离线编译通过（0 警告、0 错误）。
- `BattleCore.Tests` 共 **102** 项，覆盖：回合时序与回合开始顺序、时尺/X/费用修正、牌堆与手牌上限/洗牌、伤害与护盾分段、触发顺序与自我排除、状态持续、移动/幽灵/连接/闪现、目标射程与范围、敌方速度/移动后攻击/逐值时序、逆构准备区容量与队列/拦截/见切标记/轮末清除/移动时同段豁免/攻击者被反杀后继续结算，以及基元注册表、参数校验、按 ID 生成牌、数值表达式（动态 X/步骤变量）、8 个新增基元与变量绑定、触发元数据/`CardTargeted`/条件分支/重复/序列、X 费修正、动态射程、打出限制、落点前置校验、装备触发器清理、CardTargeted 延迟返还/目标绑定/重复施加、选牌需求查询和诱饵模板测试。
- 过滤器使用：`dotnet run --project Tools/BattleCore.Tests/BattleCore.Tests.csproj -c Release -- Counter`。

## 7. Unity 接入（创建物体并挂载）

核心纯 C# 层已经可以脱离 Unity 使用；Unity 侧只需一个宿主组件。**推荐方式：一个 GameObject + 一个 `BattleHost`，不要为系统各建物体**——地图、单位、牌堆都是纯 C# 对象，表现层通过 `BattleHost.Engine` 和 `Engine.Events.Published` 驱动即可。

### 最小步骤

1. 用 Unity 2022.3 打开工程 `Unfreeze the Eternity/Unfreeze the Eternity`，等待包导入与脚本编译（本包在 `Packages/com.unfreeze.eternity.battle`）。检查 Console 无编译错误。
2. 在场景中创建一个空物体，命名例如 `BattleRoot`。
3. 选中它，在 Inspector 点 `Add Component`，添加 `BattleHost`（脚本位于 `Packages/com.unfreeze.eternity.battle/Runtime/Unity/BattleHost.cs`，命名空间 `Unfreeze.Eternity.Battle.Unity`）。
4. 拖入引用：
   - `Map Asset`：`Assets/GameData/Maps/DebugArena.asset`
   - `Debug Enemy Attack Region`（可选）：`Assets/GameData/Regions/EnemyAttack_Demo.asset`；留空则使用内置调试区域（半径 1、每格 4 点普通伤害）。
   - `Config`（可选）：创建一个 `BattleConfigAsset` 再拖入；见下一步。留空使用 `BattleRules` 默认值。
5. 若要调数值：在 Project 窗口右键/Assets 菜单 `Create > Unfreeze the Eternity > Battle Config`，生成 `BattleConfig.asset`，即可在 Inspector 改时尺基准/上限、手牌上限、开局抽牌、伤害系数，然后拖到 `BattleHost.Config`。
6. `BattleHost` 的调试字段默认：`Player Spawn Slot = player_start`、`Enemy Spawn Slots = enemy_1, enemy_2`、`Start On Start = true`、`Log Events = true`。如需一键看完整流程，勾选 `Run Scripted Demo`。
7. 按 Play。Console 应出现 `[BattleHost] Engine built...` 和每条 `[Battle] #...` 事件日志；勾选 `Run Scripted Demo` 时会看到调试“见切”牌、攻击牌、回合结束时敌方行动与逆构触发日志。

### 用代码/UI 驱动

```csharp
BattleHost host = GetComponent<BattleHost>();
BattleEngine engine = host.Engine;
// 读取手牌
IReadOnlyList<ActionInstance> hand = engine.Cards.Hand;
// 选择单位目标（或格子目标：ActionPlayRequest.TargetCellId）
engine.PlayCard(card.InstanceId, new ActionPlayRequest { TargetUnitId = enemy.Id });
// 移动牌目标：在 ActionPlayRequest.MovePath 里逐格给出路径
engine.PlayCard(moveCard.InstanceId, new ActionPlayRequest { MovePath = cells });
host.EndTurn();
```

`BattleHost` 的调试字段与 `DebugBattleContent` 只是占位：正式内容应由卡牌设计/内容会话提供 `ActionDefinition`；`DebugEnemyIntentPlanner` 只是演示“玩家在射程外则移动”的意图规划，不是正式 AI。把 `Start On Start` 关掉后可在宿主外部按自己的节奏调用 `StartBattle / PlayCard / EndTurn`。

### 外部引擎接入（场景／流程层提供 BattleEngine）

`BattleHost` 也支持由场景／流程层构建战斗，再交给宿主对外暴露 `Engine`：

```csharp
host.SetExternalEngineMode(true);                 // 可在 Awake 之前调用；Awake/Start 不再自动建调试战斗
host.InstallExternalEngine(engine, counter);      // 安装外部引擎与 CounterModule；会按 logEvents 挂事件日志
host.StartBattle();                               // 由调用方选择开始时机
```

- `SetExternalEngineMode(true)` 应在 `BattleHost.Awake` 之前调用（例如另一个 `DefaultExecutionOrder` 更早的组件），或在场景的 Inspector 中把 `Use External Engine` 勾上。
- `InstallExternalEngine(engine, counter)` 可传入 `null` 的 counter，此时使用 `engine.GetModule<CounterModule>()`；该方法会把 `BattleHost.Engine/Counter` 指向外部对象，并在 `OnDestroy` 时取消事件日志订阅。
- 外部模式下 `BattleHost.Start()` 不会调用 `StartBattle`，也不会运行 `Run Scripted Demo`；战斗流程由场景／流程层决定。UI 仍按 `BattleHost.Engine` 读取战斗。
- `com.unfreeze.eternity.battleflow` 的 `TestBattleRuntime` 是第一个使用该接口的场景层示例（TestMap1 + EnemyAI + test 牌组）。

### 当前状态说明

本会话未在 Unity 编辑器中实际挂载/点击运行；上面的编译验证是用 Unity 2022.3 的 UnityEngine 程序集离线完成的。打开 Unity 后如出现导入或挂载问题，请把 Console 报错发回本会话或主控。

## 8. 已知边界与待主创确认

1. **准备区清除时点**：按“整轮结束（敌方阶段之后）”清除，否则逆构牌无法被本回合敌方攻击触发；与“不跨回合保留”一并记录为默认口径。
2. **状态持续时点**：按整轮结束递减；打出当回合算第 1 回合。
3. **X 费与费用修正**：已同步 X 受费用修正的口径；X 是可小数的修正前变量，正常 X 费扣空当前时尺，置零时实付 0、X=0。费用修正的 scope（只影响当前手牌 vs 全局）与逐条 `affects_x=false` 尚未建模；当前是本回合全局修正并作用于 X。
4. **费用修正顺序**：百分比合计与固定值全部用浮点计算，最终向下取整、下限 0；不再“先取整再加固定值”。同类可叠加。
5. **见切标记再次施加**：标记消失（触发/替换/轮末）后目前允许再次被“见切”类效果改造；这是待确认口径。牌上仍带标记时拒绝重复改造。
6. **敌方攻击**：一次 `EnemyAttackStep` 的所有格值使用同一伤害类型；每格 `RegionCellData.Values` 是时序多段，值向下取整；暂不支持一个意图步骤内逐值不同伤害类型。敌人攻击默认不伤同阵营。
7. **每格至多一个单位**：棋盘占位为一格一单位；诱饵/召唤物作为普通单位（Team/Kind）支持，但“布置诱饵”的具体牌面未实现。
8. **手牌满时抽牌**：抽牌直接停止，多出的牌留在抽牌堆；效果生成牌进手牌满时进弃牌堆（默认）。
9. **触发顺序**：`CardPlayed` 触发在卡牌自身效果之前；如果牌组设计希望“先自身效果后触发”，可改用 `CardResolved`。
10. **尚未实现**：具体卡牌内容与数值、正式敌人 AI/敌人数据、存档/读档、Unity UI/表现、联网/回放。`DebugBattleContent` 与 `DebugEnemyIntentPlanner` 只用于演示与冒烟测试。
11. **生成牌引擎接线**：使用 `generate.cards` 的战斗必须在 `BattleEngine` 上注册 `IActionDefinitionResolver`（战斗场景可用 `ActionCatalogDefinitionResolver.Instance`）；未注册时在付费/移出手牌前显式失败。
12. **步骤级语义**：触发元数据、`CardTargeted`（延迟到结算后、目标绑定）、条件/持续时间、高阶控制流、X 费、动态射程、打出限制、落点前置校验、装备卸下触发清理和 `TauntRadius` 的 EnemyAI provider 已实现。01013 的返还时点与重复施加规则、01010 的移动-伤害-移动顺序与 DB 射程、01008 的标准诱饵（1 HP/半径 2）、01019 的选牌数射程（至少 1 张）和 01025 的角色中心/抽牌堆为空限制已由主创确认并落到引擎接口；剩余卡牌接入与 01019 UI 多选交互分别待卡牌/UI 会话。01018/01024 类别/持续范围 OI、`modify_cost` scope、时尺无硬上限口径仍未关闭。
13. **兼容入口**：`IEffectInstruction`、`DelegateInstruction` 与旧 `*Instruction` 类仍保留，通过 `AddEffect(IEffectInstruction)` 转成 `legacy.instruction` 使用；它们只作低层扩展/测试兼容，不作为内容牌写法。
14. **逆构移动的输入时点**：当前准备时记录移动路径，逆构触发时立即执行该路径；尚未支持“触发时暂停敌方阶段、现场选路径”的交互模式。后者需要可暂停/恢复的敌方阶段交互链路，是后续战役层/UI 契约。
15. **时尺上限**：当前 `TimeRulerCap` 默认 999 仍作为硬上限执行；主创已确认的“不设硬上限”口径尚未同步。
