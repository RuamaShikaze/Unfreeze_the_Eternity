# Unfreeze the Eternity — 战斗核心包

包名：`com.unfreeze.eternity.battle`  
版本：`0.1.0`  
目标：Unity 2022.3，核心逻辑为纯 C#，不依赖 `UnityEngine`。  
规则口径：[战斗会话规则口径确认 v0.1](../../../AI交流区/战斗会话_规则口径确认_v0.1_20261218.md)（主创答复与实现默认口径都记录在那里）。

本包是战斗**逻辑**，不含具体卡牌效果设计、敌人 AI、界面与表现。卡牌设计/内容会话负责每张 `ActionDefinition` 的类别、费用、射程、范围模板与效果指令；敌人 AI/内容会话负责意图规划；UI 会话负责输入与展示。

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
  BattleCore.Tests/         控制台测试运行器（net7.0），64 项测试
```

## 2. 模块划分（为什么这样拆）

| 关注点 | 类/文件 | 说明 |
|---|---|---|
| 回合/整轮时序 | `TurnScheduler` | 回合开始顺序、敌方阶段、轮末清理、下一回合 |
| 每张牌的时序 | `ActionResolver` + `ActionDefinition.Effects` | 支付→打出计数→“打出时”触发→本牌效果→“结算后”触发→去向；“每张牌自己的顺序”写在行动定义里 |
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
- **时尺**：本回合内可超过 50，至可配置上限（默认占位 999）；X = 支付前剩余全部时尺，支付时锁定。固定费用修正：百分比求和后乘算向下取整、再加固定值、下限 0；置零覆盖；同类可叠加；X 费不受修正影响。
- **伤害段**：每个造成伤害条目是一段。普通：本体 ×1 / 护盾 ×0.5；EMP：本体 ×0.5 / 护盾 ×1。先按对盾系数取整、盾吸收，溢出再按对体系数取整。每段独立结算。
- **逆构**：
  - 标记牌只能“支付固有时进入准备区”打出；准备区容量初值 1，可被效果增加。
  - 队列 FIFO；超出容量时移除队首，去标记并进弃牌堆。
  - 未触发准备牌在敌方阶段之后（整轮结束）清除，去标记并进弃牌堆。
  - 敌方攻击命中玩家的**每一段**消耗一张准备牌；该段取消、按顺序结算准备牌（目标/中心为触发攻击的敌人），结算后去标记进弃牌堆。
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
strike.AddEffect(new DamageTargetInstruction(6, DamageType.Emp));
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
| `ActionDefinition` | 一张行动的数据：类别、费用（固定/X）、目标模式、射程、区域模板、消耗/武备、移动词条、效果列表 |
| `IEffectInstruction` | 每张牌自己的时序逻辑。可直接实现，也可用 `DelegateInstruction`；内置：`DamageTargetInstruction`、`DamageAreaInstruction`、`MovePathInstruction`、`TeleportInstruction`、`DrawCardsInstruction`、`DiscardAllHandInstruction`、`GainTimeRulerInstruction`、`AddCostModifierInstruction`、`BlockDrawInstruction`、`SetDispositionInstruction`、`ApplyStatusInstruction`、`GenerateCardsInstruction` |
| `EffectContext` | 当前行动、施动者、目标、中心、X、请求（`MovePath`、`SelectedCardIds`）、区域解析、`TriggerInfo`、结果去向覆盖 |
| `IEnemyIntentStep` / `IEnemyIntentPlanner` | 自定义意图步骤、意图规划（AI 会话实现） |
| `IActionPlayHandler` | 接管一张牌的打出流程（逆构模块用；其他流派可复用） |
| `IDamageInterceptionModule` | 在伤害段生效前拦截（逆构/格挡等） |
| `IRoundEndListener` | 整轮结束清理回调（逆构准备区清空用） |
| `BattleEngine.Events` | 全量结构化事件（`BattleEvent`），可订阅 `Published` 给表现层/日志 |
| `CounterModule` | 逆构独立模块：`MarkForCounter`、`RemoveCounterMark`、`IncreaseCapacity`、`PreparedCards` |

### 卡牌内容示例（张张牌的时序分开写）

```csharp
// 像 袈裟斩 这样的多段时序：移动 → 伤害 → 再移动。
var card = new ActionDefinition
{
    Id = "kesa",
    Name = "袈裟斩",
    Category = ActionCategory.Attack,
    BaseCost = 20,
    TargetMode = TargetMode.SingleEnemy, // 或按需要 Self/Cell
    Range = 5
};
card.AddEffect(new MovePathInstruction(1));
card.AddEffect(new DamageTargetInstruction(5, DamageType.Normal));
card.AddEffect(new MovePathInstruction(1));
// 调用方在 ActionPlayRequest.MovePath 中给出两格路径，两条 MovePathInstruction 会依次消耗。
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
- `BattleCore.Tests` 共 **64** 项，覆盖：回合时序与回合开始顺序、时尺/X/费用修正、牌堆与手牌上限/洗牌、伤害与护盾分段、触发顺序与自我排除、状态持续、移动/幽灵/连接/闪现、目标射程与范围、敌方速度/移动后攻击/逐值时序、逆构准备区容量与队列/拦截/见切标记/轮末清除/移动时同段豁免/攻击者被反杀后继续结算。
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
3. **X 费与费用修正**：X 费不受镰鼬/斯安韦斯坦类修正影响，X = 剩余全部时尺；若牌组设计希望“置零/减费”作用于 X，需要改核心。
4. **费用修正顺序**：百分比合计后向下取整，再加固定值，下限 0；同类可叠加。
5. **见切标记再次施加**：标记消失（触发/替换/轮末）后目前允许再次被“见切”类效果改造；这是待确认口径。牌上仍带标记时拒绝重复改造。
6. **敌方攻击**：一次 `EnemyAttackStep` 的所有格值使用同一伤害类型；每格 `RegionCellData.Values` 是时序多段，值向下取整；暂不支持一个意图步骤内逐值不同伤害类型。敌人攻击默认不伤同阵营。
7. **每格至多一个单位**：棋盘占位为一格一单位；诱饵/召唤物作为普通单位（Team/Kind）支持，但“布置诱饵”的具体牌面未实现。
8. **手牌满时抽牌**：抽牌直接停止，多出的牌留在抽牌堆；效果生成牌进手牌满时进弃牌堆（默认）。
9. **触发顺序**：`CardPlayed` 触发在卡牌自身效果之前；如果牌组设计希望“先自身效果后触发”，可改用 `CardResolved`。
10. **尚未实现**：具体卡牌内容与数值、正式敌人 AI/敌人数据、存档/读档、Unity UI/表现、联网/回放。`DebugBattleContent` 与 `DebugEnemyIntentPlanner` 只用于演示与冒烟测试。
