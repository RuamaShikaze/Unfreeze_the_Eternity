# Unfreeze the Eternity — Run & Deck

包名：`com.unfreeze.eternity.run`  
版本：`0.2.0`  
目标：Unity 2022.3；纯 C# 核心，不依赖 `UnityEngine`。  
依赖：[`com.unfreeze.eternity.cards`](../com.unfreeze.eternity.cards/README.md) 的运行时行动目录。

本包提供**本次闯关**层面的构筑（卡组）、进度与关卡奖励核心。它不负责主角数据、存档落盘、关卡战斗搭建或 UI 表现；这些分别由角色／存档层、战斗生命周期层与 UI 层接入。

## 1. 当前交付

- **全局当前闯关**：`RunSession.Current` 是进程级、跨场景保留的当前 `RunState`；提供 `RunSession.Deck`、`RunSession.PendingReward` 快捷读取。
- **构筑（牌堆）**：`RunDeck` 持有有序的牌副本列表，支持随时查看、增加、删除、按行动 ID 统计副本数，并通过 `Changed` 通知 UI。
- **初始牌组**：`RunStartConfig.InitialDeckActionIds` 定义开局牌组；`TestRunContent.CreateStartConfig()` 提供 test_hero 的暂定初始牌组。`RunState.InitialDeckActionIds` 保留开局快照，`ResetDeckToInitial()` 可恢复初始牌组。
- **构筑控制台后端**：`DeckConsole.Execute(run, command)` 支持 `add`、`remove`、`set`、`list`、`clear`、`reset`、`help` 及其命中的中文别名，返回 `DeckConsoleResult`；UI 侧由 `battleui` 的 `DeckConsoleOverlay` 接入。
- **关卡奖励**：胜利时调用 `RunState.OpenStageClearReward()`，生成 3 张三选一卡牌奖励与一笔货币奖励；`RunState.ClaimReward(...)` 将所选牌加入构筑并结算货币。默认候选池会排除未接入战斗定义的牌、派生牌与初始牌组中的牌。
- **进度与稀有度权重**：奖励生成读取 `StagesCleared`（打开奖励时 +1），调用 `RewardRaritySchedule.GetTier(progress)`；默认三档权重均为占位数值，可替换为自定义 `RunRewardSettings`。
- **确定性随机**：奖励使用 `SeededRunRandom`；相同种子、进度与配置得到同一组候选牌，便于回放与测试。
- **test 预设**：`TestRunContent` 给出当前 test 牌组、hero id、个人牌库归属号与默认种子。
- **离线测试**：`Tools/RunCore.Tests` 15 项通过；`Tools/RunPackage.Core`（netstandard2.1）编译通过。

## 2. 核心 API

### 2.1 闯关入口

```csharp
using Unfreeze.Eternity.Run;

// 游戏入口/测试入口：保证有一个 test 闯关；已有当前闯关时不会重置它。
RunState run = RunSession.EnsureTestRun();

// 明确开新局（开局统一从 RunStartConfig 的初始牌组开始）
RunState newRun = RunSession.StartTestRun();
// 或传入角色/存档层组装的 RunStartConfig
// RunState run = RunSession.StartNewRun(startConfig);

// 失败/退出本次闯关
RunSession.EndRun();
```

`StartNewRun` 会先结束旧闯关再开始新闯关，并依次触发 `RunSession.RunEnded`、`RunSession.RunStarted`。  
`RunState` 的构造函数是内部接口；外部只通过 `RunSession` 创建。

### 2.2 构筑（`RunDeck`）

```csharp
RunDeck deck = run.Deck;

int count = deck.Count;                    // 副本总数
IReadOnlyList<string> ordered = deck.ActionIds; // 有序副本 ID，只读视图
IReadOnlyList<RunDeckCount> grouped = deck.GetCounts(); // 首次出现顺序的 ID/数量
int copies = deck.CountOf("01002");

deck.Changed += (sender, args) =>
{
    // args.Kind: Added / Removed / Cleared
    // args.ActionId, args.Amount, args.DeckSize
};

deck.Add("01003", 2);       // 追加到牌堆末尾；可随时调用
deck.TryRemove("01003", 1); // 从末尾移除副本；数量不足返回 false 且不修改
deck.RemoveAll("01009");
deck.TryRemoveAt(0);
deck.Clear();

// 初始牌组快照与恢复（控制台 reset 命令使用）
IReadOnlyList<string> initial = run.InitialDeckActionIds;
run.ResetDeckToInitial();
```

当前存储是「有序副本列表」而不是 `ID → 数量` 字典：初始牌组顺序与战斗抽牌顺序保持一致，奖励新牌追加到末尾。按 ID 删除多个副本时从牌堆末尾向前移除。战斗使用开始时的快照；战斗进行中修改 `RunDeck` 不会回溯改变已开始的战斗。

### 2.3 关卡奖励（`RunState` / `RewardGenerator`）

```csharp
run.RewardOffered += (sender, args) => { /* args.Offer */ };
run.RewardClaimed += (sender, args) => { /* args.Offer, args.Chosen, args.CurrencyAdded, args.TotalCurrency */ };

RewardOffer offer = run.OpenStageClearReward(); // 进度 +1，生成 3 个不同候选
foreach (RewardOption option in offer.Options)
{
    RuntimeActionInfo info = option.Info; // 名称、稀有度、描述、费用等展示数据
}
int currencyOffer = offer.CurrencyAmount;

// 玩家选择其中一张
RewardOption chosen = run.ClaimReward(0);        // 也支持 ClaimReward(actionId)
// 进入 run.Deck（触发 deck.Changed）、增加 run.Currency，并清空 PendingReward
```

只有一份待领取奖励：`PendingReward` 不为空时再次调用 `OpenStageClearReward()` 会抛出 `InvalidOperationException`。没有待领取奖励时调用 `ClaimReward` 同样抛错。`TryClaimReward(int optionIndex, out RewardOption claimed)` 为不抛异常的选择入口。

`RewardOffer` 与 `RewardOption` 不可变；`RewardOption.Info` 直接引用 `ActionCatalog` 的目录对象，UI 可读取 `NameZh`、`Rarity`、`RarityZh`、`Description`、`CostDisplay`、`Category` 等全部展示字段。

### 2.4 独立生成奖励（测试或未来流程）

```csharp
RewardOffer offer = RewardGenerator.GenerateOffer(
    libraryOwnerHeroId: "01",
    progress: 1,
    settings: RunRewardSettings.CreateDefault(),
    random: new SeededRunRandom(20261218),
    initialDeckActionIds: TestRunContent.InitialDeckActionIds);
```

### 2.5 构筑控制台（`DeckConsole`）

```csharp
DeckConsoleResult result = DeckConsole.Execute(RunSession.Current, "add 01002 2");
// result.Success, result.ChangedDeck, result.Message
```

支持的命令：

| 命令 | 作用 |
|---|---|
| `add <牌ID或牌名> [数量]` | 添加牌，数量默认 1 |
| `remove <牌ID或牌名> [数量\|all]` | 移除牌，数量默认 1；`all`、`*` 或 `全部` 移除该牌所有副本 |
| `set <牌ID或牌名> <数量>` | 设置指定牌数量，0 为移除全部 |
| `list` | 按首次出现顺序列出当前牌组 |
| `clear` | 清空牌组 |
| `reset` | 恢复初始牌组 |
| `help` | 显示帮助 |

中文命令别名：添加／删除／设置／查看／清空／重置／帮助。牌可以写 5 位 ID（如 `01002`；少于 5 位数字会自动补零），也可以写中文牌名。当前 56 张都有战斗定义；若以后出现仅目录牌，添加会成功但会在消息中警告，因为下一场战斗构建会失败。控制台是纯逻辑层；界面、F9 热键与日志显示由 `battleui` 提供。

## 3. 当前规则（2026-12-21）

### 3.1 test 初始牌组

`TestRunContent` 暂定：

- `test_hero`，个人牌库归属号 `01`。
- 初始牌组数量：`01002` 绝空 ×3、`01001` 打击 ×1、`01009` 回避 ×4、`01028` 看破 ×1、`01014` 纳刀架势 ×1，共 10 张。
- 顺序沿用当前 `BattleTest1`／`TestBattleContent.TestDeckOrder`：`01028, 01014, 01002, 01009, 01001, 01002, 01002, 01009, 01009, 01009`，以保持当前开局抽牌体验。数量与主创给出的清单一致；若要求按清单顺序排列，只需改 `TestRunContent.InitialDeckOrder`。

### 3.2 奖励候选池

- 基础条件：`ActionCatalog` 中 `LibraryScope == "exclusive"` 且 `OwnerHero == LibraryOwnerHeroId`。
- 默认显式排除：`01001`（打击）、`01009`（回避），由 `RunRewardSettings.ExcludedActionIds` 提供。
- 默认开关（`RunRewardSettings.CreateDefault()`）：`RequireBattleReady = true`（只取有 `ActionDefinition` 的牌）、`ExcludeDerivedCards = true`（排除关键词含「派生牌」的牌）、`ExcludeInitialDeckCards = true`（排除本次闯关初始牌组中的牌）。
- 当前 56 张全部为 `exclusive`／`01`，56 张均有战斗定义；初始牌组涉及 `01001/01002/01009/01014/01028`，派生牌为 `01005/01015/01031`。按默认规则候选池为 48 张。
- 直接调用 `RewardGenerator.GetCandidates` / `GenerateOffer` 时，若开启初始牌组排除，必须把初始牌组 ID 列表作为参数传入，否则抛出 `InvalidOperationException`；`RunState.OpenStageClearReward()` 已自动传入。
- 三个过滤开关可在构造 `RunRewardSettings` 时关闭（用于测试或后续规则调整）。当前 56 张均有战斗定义；以后若出现仅目录牌，控制台可手动添加并会收到警告。

### 3.3 稀有度与候选生成

- 每次打开奖励时 `StagesCleared` +1，并使用该进度查 `RewardRaritySchedule.GetTier(progress)`。
- 每个奖励槽位独立按当前档位的稀有度权重抽取稀有度，再从该稀有度尚未出现在本次 offer 的候选牌中等概率抽取一张。
- 三个候选互不重复；候选牌可与当前构筑已有牌重复（允许重复获得）。
- 默认档位（**占位，待主创给正式数值**）：

| 进度（已通关数） | common | uncommon | rare | epic | legendary |
|---:|---:|---:|---:|---:|---:|
| 0–2 | 70 | 25 | 5 | 0 | 0 |
| 3–5 | 55 | 30 | 13 | 2 | 0 |
| 6+ | 40 | 32 | 22 | 6 | 0 |

- 默认配置：`RunRewardSettings.CreateDefault()` 使用 3 张候选、每关货币奖励 10（占位）、上述排除、三个过滤开关与稀有度表。

### 3.4 奖励领取

- 领取时加入构筑的是**一张**所选牌副本，追加到牌堆末尾。
- 同时增加 `RunState.Currency`（当前默认每关 10，占位）；币种名称与正式数额尚未定义。
- `OpenStageClearReward()` 成功生成候选后才增加 `StagesCleared`；候选池不足或稀有度权重无可用时会抛错且不推进进度。
- 单份待领取奖励；领取后清空。失败关卡不调用该接口。

## 4. 与 UI 的接入

UI 会话的 `asmdef` 需要增加 `Unfreeze.Eternity.Run` 引用。推荐接入点：

1. **进入游戏／测试场景时**：若 `RunSession.Current == null`，调用 `RunSession.EnsureTestRun()`；或由正式的开始流程调用 `RunSession.StartTestRun()` / `StartNewRun(config)`。
2. **全局卡组界面**：读取 `RunSession.Current.Deck`，订阅 `Deck.Changed`；卡面展示通过 `ActionCatalog.GetInfo(actionId)` 读取；增加／删除直接调用 `RunDeck` 方法。
3. **奖励窗口**：监听 `RunState.RewardOffered`，或场景初始化时检查 `RunState.PendingReward`；用 `RewardOffer.Options` 展示三个候选及 `CurrencyAmount`；点击某张牌调用 `ClaimReward(index)`/`ClaimReward(actionId)`；监听 `RewardClaimed` 关闭窗口。界面层无需自行操作构筑，领取会触发 `Deck.Changed`。
4. **失败**：调用 `RunSession.EndRun()`（如果由 UI 负责触发失败流程；具体归属待流程层联调）。

完整接入说明见本地交流文档 `AI交流区/流程会话_给UI会话_卡组与奖励接入_20261221.md`（该目录不纳入仓库）。

## 5. 暂定值、缺口与未决项

1. **战斗定义覆盖**：奖励候选默认只包含 `ActionCatalog.IsSupported` 的牌；当前 56 张均已接入，候选池为 48 张。控制台仍对以后新增的仅目录牌给出警告；这类牌会让下一场战斗无法开始。
2. **派生牌**：`01005` 见切、`01015` 居合默认按「派生牌」关键词排除，不再直接作为奖励；仍可通过控制台手动添加。
3. **稀有度权重与进度门槛**：默认三档表和权重均为占位，待主创给出正式数值与“整体进程”定义；可通过自定义 `RewardRaritySchedule` 替换。
4. **货币**：名称与每关数额未定，当前默认 10 仅为占位；`RunState.Currency` 仅本次闯关内使用，落盘由存档层负责。
5. **战斗接入（2026-12-21 已接通）**：`battleflow` v0.4.1 的 `TestBattleRuntime` 在 `RunSession.Current != null` 时会读取 `RunSession.Current.Deck.ActionIds` 组装抽牌堆；没有当前闯关时回退到 `TestBattleConfigAsset.deck`。UI 仍需在开始流程创建当前闯关（见交接文档）；若构筑中有无 `ActionDefinition` 的牌，战斗构建会明确报错。
6. **其他生命周期状态**：本包本轮只覆盖构筑、奖励与简单进度；主角 HP（跨关继承）、关卡流程、失败结束、存档落盘仍由后续流程／存档层接入。`RunSession.EndRun()` 只清空当前闯关。
7. **test 牌组顺序**：当前顺序沿用 BattleTest1 的开局手牌安排；若主创希望严格按清单分组顺序，修改 `TestRunContent.InitialDeckOrder` 即可。

## 6. 测试

```powershell
dotnet build Tools/RunPackage.Core/RunPackage.Core.csproj -c Release
dotnet run --project Tools/RunCore.Tests/RunCore.Tests.csproj -c Release
```

- `RunPackage.Core`：netstandard2.1 编译通过，0 警告 0 错误。
- `RunCore.Tests`：15 项通过（初始牌组、构筑增删查与事件、候选池支持/派生/初始牌过滤、三选一均不重复、确定性、稀有度权重与档位、进度、奖励领取与校验、单待领奖励、`DeckConsole` 命令与校验、`RunSession` 生命周期）。

## 7. 文件

```text
com.unfreeze.eternity.run/
  package.json
  README.md
  CHANGELOG.md
  Runtime/
    Unfreeze.Eternity.Run.asmdef
    RunDeck.cs
    RunStartConfig.cs
    RunSession.cs
    RunState.cs
    RunRandom.cs
    RunRewardSettings.cs
    RewardRaritySchedule.cs
    RewardOffer.cs
    RewardGenerator.cs
    DeckConsole.cs
    TestRunContent.cs
```
