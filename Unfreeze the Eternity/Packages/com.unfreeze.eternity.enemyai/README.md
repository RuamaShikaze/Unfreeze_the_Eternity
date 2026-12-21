# Unfreeze the Eternity — 敌人 AI 包

包名：`com.unfreeze.eternity.enemyai`  
版本：`0.2.0`  
目标：Unity 2022.3；核心为纯 C#，不依赖 `UnityEngine`。  
依赖：[战斗核心包](../com.unfreeze.eternity.battle/README.md)、地图包 Core/Queries。

本包实现 `IEnemyIntentPlanner`，并按 `敌人库/test.db` 生成测试内容（C#）。它不修改战斗包或地图包；攻击中心/旋转、护盾、自身增益通过自定义 `IEnemyIntentStep` 接入战斗核心的现有扩展点。

## 1. 文件

```text
Packages/com.unfreeze.eternity.enemyai/
  Runtime/
    EnemyAiDefinitions.cs        数据模型、EnemyAiCatalog
    EnemyAiRuntime.cs            按引擎保存的运行状态（冷却、次数、上一意图、攻击加成）
    EnemyAiAttackPlacement.cs    射程/中心/6 朝向/旋转/伤害评分
    EnemyAiPlanner.cs            IEnemyIntentPlanner 实现
    EnemyAiSteps.cs              EnemyAiAttackStep / EnemyAiGainShieldStep / EnemyAiSelfBuffStep
    EnemyAiSpawner.cs            AddUnit + BindEnemy 便捷生成
    Content/EnemyAiTestContent.g.cs  （由 test.db 生成，勿手工编辑）
    Unfreeze.Eternity.EnemyAI.asmdef
  package.json
  README.md
  CHANGELOG.md
```

离线工程：

- `Tools/EnemyAi.Package/EnemyAi.Package.csproj`：netstandard2.1 编译包源码 + 战斗/地图依赖。
- `Tools/EnemyAi.Tests/EnemyAi.Tests.csproj`：net7.0 控制台测试，当前 18 项。

## 2. 最小用法

```csharp
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.EnemyAI;

EnemyAiCatalog catalog = EnemyAiTestContent.CreateCatalog();
var planner = new EnemyAiPlanner(catalog);
engine.SetIntentPlanner(planner);

BattleUnit enemy = EnemyAiSpawner.Spawn(engine, planner, "0101", cellId);
engine.StartBattle();   // 回合开始抽牌后，引擎调用 planner 锁定意图
engine.EndPlayerTurn(); // 敌方阶段执行锁定的意图
```

也可以用自己构造的 `EnemyAiCatalog` 替换测试内容；数据模型见 `EnemyAiDefinitions.cs`。

`BattleUnit` 目前没有敌人定义 ID。`EnemyAiSpawner.Spawn` 会在生成后调用 `planner.BindEnemy(engine, unit, enemyId)`；手动调用 `AddEnemy/AddUnit` 时请自行绑定，否则规划器会按单位唯一 `name` 回退查找定义。

## 3. 规划流程

`EnemyAiPlanner.PlanIntent` 在每个存活敌人的意图锁定时执行：

1. **查找定义**：`unitId → enemy_id` 绑定，或唯一 `name` 回退。
2. **仇恨**：敌人到主角的六边形距离 ≤ `EnemyDefinition.AggroDistance`（同平面）才继续；否则直接返回 `null`（完全待机，连自身意图也不执行）。
3. **目标**：按 `TargetingRule` 取主要目标（同平面的存活玩家阵营单位）。`taunt_first_then_nearest` 可通过构造参数/`TauntRangeProvider` 注入 `IEnemyTauntRangeProvider`，按“敌人到嘲讽单位距离 ≤ 卡牌半径”过滤；本包提供 `TauntStatusRangeProvider`，从 `taunt` 状态层数读取半径，BattleFlow 的 `TestBattleEngineFactory` 已注入。未注入时退化为任意 `taunt` 状态单位都优先。
4. **选意图**：按 `Rules` 的启用、HP 阶段、冷却、每场次数、条件评估；按 `AiMode` 加权随机/优先级/序列选择。支持避免连续重复与已有约定的回退。
5. **站位与攻击**：
   - 无 `attack` 步骤（仅自身）：不移动，原地执行。
   - 每个 `attack` 步骤都必须有覆盖/中心覆盖放置（当前测试意图均为单攻击步骤）。
   - 当前格有覆盖且中心可覆盖目标 → 原地攻击（中心=目标）。
   - 当前格有覆盖但中心不可覆盖 → 若移动使中心可覆盖所需的路径费用 **小于** `MoveBudget`，则“移动＋原意图”（移动后中心=目标攻击）；否则原地攻击，落点按目标受击伤害最大。
   - 当前格无覆盖 → 若存在中心可覆盖的可达格且费用小于 `MoveBudget`，则移动后执行攻击；若费用恰等于 `MoveBudget`，只移动；否则只移动并在预算内尽量接近目标。`MoveBudget` 按路径费用计算（主创确认）。
6. **意图组装**：先放 `EnemyMoveStep`（若需要移动），再按原顺序放步骤；攻击步骤变为 `EnemyAiAttackStep`（锁定中心格 + 已旋转区域）；护盾/增益变为对应自定义步骤。
7. **状态更新**：只在产生非空意图后写入规则冷却/次数、上一意图、上一规则索引。

### 3.1 覆盖与中心

- 攻击模板的 `AttackCenter` 先归一化为 `(0,0)`；`Cells` 中的每个相对格在 0–5 步旋转下枚举。
- 候选中心格：目标格 − 旋转后的相对格；必须满足中心可选（同平面、可战斗、与攻击者距离 ≤ `Range`；当前实现还检查敌人→中心的攻击视线遮挡，见待确认）。
- 目标格必须在区域按 `ObstacleFilter`（以攻击中心为过滤起点，主创确认）解析后的有效区域内。
- 中心覆盖目标 = 攻击中心格就是目标格（且模板含中心格、中心可选）。
- 受击伤害评分按当前目标护盾/HP、战斗包伤害系数与当前 `attack_damage_bonus` 估算；并列取中心离目标更近、朝向更小、中心格 ID 更小。

### 3.2 状态与移动

- 状态按 `BattleEngine` 实例分别保存；同一规划器对象可服务多场战斗但不会跨场共享冷却/次数。状态包括规则冷却/次数、上一意图/规则、攻击伤害加成与护盾刷新值。
- `MoveBudget` 使用 `ReachabilityQuery` 的**路径费用**；移动步骤仍是 `EnemyMoveStep(destinationCellId)`，执行时由战斗包按最短路径移动。
- 目标选择与仇恨目前只处理**同平面**单位；跨平面（楼梯/连接）尚未纳入 AI。
- 护盾：规划器首次调用时注册 `TurnStarted`/`Battle` 触发器；每个玩家回合开始把所有已识别敌人的 `Shield` 刷回其 `ShieldRefreshValue`（`EnemyAiGainShieldStep` 负责累加该值；未获得过则 0）。特殊增益对刷新规则的修改尚未建模。

## 4. 自定义步骤

| 步骤 | 行为 |
|---|---|
| `EnemyAiAttackStep` | public，只读公开 `Region`、`CenterCellId`、`DamageType`、`RotationSteps` 供 UI 预览。在锁定的攻击中心格放置已旋转区域；逐格逐值、逐段结算；每段增加 `attack_damage_bonus`；使用 `DamageOrigin.EnemyAttack`，可被逆构拦截；命中不同阵营规则沿用战斗包。 |
| `EnemyAiGainShieldStep` | `Shield += floor(amount)`，并把同一数值累加到 `ShieldRefreshValue`；每个玩家回合开始由规划器触发刷新。非 `Battle`/`Permanent` 持续会记录 `enemy_ai_warning`，当前仍使用默认每回合刷新。 |
| `EnemyAiSelfBuffStep` | 支持 `AttackDamageBonus`，按段累加到该敌人后续攻击（当前测试为“本场战斗 +2”）；`SpeedBonus` 和其他持续记录警告，未实现。 |

这些步骤不修改战斗核心；攻击/护盾/伤害/逆构仍走战斗包的公开入口。

## 5. 内容生成

测试内容由 `敌人库/test.db` 生成：

```powershell
python 敌人库\tools\generate_enemy_ai_content.py
python 敌人库\tools\generate_enemy_ai_content.py --check
```

脚本只接受 `attack` / `gain_shield` / `self_buff` 意图步骤（遇到 `move` 会报错，因为移动由规划器生成），`amount_formula` 需为数值字面量。运行时直接读取 SQLite 未实现。

## 6. 测试

```powershell
dotnet build Tools\EnemyAi.Package\EnemyAi.Package.csproj -c Release
dotnet run --project Tools\EnemyAi.Tests\EnemyAi.Tests.csproj -c Release
```

当前覆盖：18 项（仇恨外待机、自身意图、移动/移动+攻击/原地攻击分支、预算阈值、中心攻击、6 朝向旋转、攻击中心归一化、最大伤害落点、自身增益、避免重复、HP 阶段、护盾被打破后下回合刷新、多攻击步骤要求每步可覆盖、嘲讽半径 provider 过滤、状态层数嘲讽半径 provider、生成内容可规划）。

## 7. 已知限制与待确认

- 未在 Unity 编辑器中实际导入/挂载；当前只做离线编译与测试。
- `BattleHost` 仍默认创建 `DebugEnemyIntentPlanner`；需要在宿主中改为 `new EnemyAiPlanner(catalog)` 并绑定/生成敌人。
- `BattleUnit` 无原生敌人定义 ID；映射由规划器/宿主维护，存档/回放未持久化规则状态。
- 自身增益作用粒度与持续、特殊护盾刷新增益、敌人→中心的攻击视线遮挡、非 `taunt` 状态的自定义半径映射、同平面限制等未确认；BattleFlow 已接入 `TauntStatusRangeProvider`，其他宿主仍需自行注入。旧 `move` 字段是否废弃待定。
- 意图名为显示用途：移动+攻击命名为“移动＋原意图名”，仅移动命名为“移动”；UI 图标映射尚未接入。
