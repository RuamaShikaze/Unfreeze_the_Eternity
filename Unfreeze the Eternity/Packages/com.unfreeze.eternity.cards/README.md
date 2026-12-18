# Unfreeze the Eternity - Cards

运行时卡牌目录（纯 C#，无 UnityEngine 依赖）。数据来源是 [卡牌库/test.db](../../../../卡牌库/test.db)（schema v0.2），不要把 SQLite 带进玩家运行时。

## 当前交付

- **展示目录**：`ActionCatalog.All` / `TryGetInfo` / `GetInfo` 暴露全部 29 张牌（中英文名、稀有度、费用、目标、射程、范围模板、消耗、描述、关键词、所属库/主角）。
- **战斗定义**：`ActionCatalog.SupportedDefinitions` / `GetDefinition` / `CreateSupportedDefinitionMap()` 暴露 7 个已接入战斗包的效果实现：

| ID | 中文名 | 行为 |
|---|---|---|
| 01001 | 打击 | 15 费，单体，射程 3，6 点 EMP 基础伤害 |
| 01002 | 绝空 | 15 费，单体，射程 3，6 点普通伤害 |
| 01005 | 见切 | 0 费，自身，消耗；选择/自动选一张手牌标记逆构 |
| 01009 | 回避 | 15 费，自身，沿路径移动至多 3 格 |
| 01014 | 纳刀架势 | 20 费，自身，生成 3 张 01015 居合 |
| 01015 | 居合 | 0 费，单体，射程 1，4 点普通伤害，消耗 |
| 01028 | 看破 | 30 费，自身，生成 2 张 01005 见切 |

其余 22 张目前是**仅展示/目录数据**，没有战斗用 `ActionDefinition`；调用 `GetDefinition` 会抛 `KeyNotFoundException`，可先用 `IsSupported(id)` / `SupportedIds` 过滤。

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

生成牌仍共享同一份定义：`ActionCatalog.GetDefinition("01014")` 生成的 01015、`ActionCatalog.GetDefinition("01028")` 生成的 01005，都引用目录里同一个 `ActionDefinition` 实例。

## 数据生成

全量展示数据由脚本从 `卡牌库/test.db` 生成，不要手改：

```powershell
python 卡牌库/tools/generate_runtime_catalog.py
python 卡牌库/tools/generate_runtime_catalog.py --check
```

输出：`Runtime/Content/GeneratedCardMetadata.g.cs`，类 `GeneratedCardMetadata`（生成 29 个 `RuntimeActionInfo`）。战斗用 `ActionDefinition` 的 7 个效果实现在 `Runtime/ActionCatalog.cs` 中手写；修改这 7 个牌的数值/效果时需要同步该文件。

## 尚未包含

- 其余 22 张牌的战斗 `ActionDefinition`（例如 01013 的目标触发、01016 的单牌费用改写、01019 的动态射程、01025 的打出限制，需要战斗包补能力或在内容层继续实现的，尚未接入）。
- UI 会话提出的 C2 每牌有序操作序列（`select_hand_cards` / `move_path` 等输入步骤）尚未建模；当前目录提供基础字段与 `Description`。
- 运行时读取 SQLite；本包只使用生成后的 C# 数据。

## 测试

```powershell
dotnet run --project Tools/CardCatalog.Tests/CardCatalog.Tests.csproj -c Release
```

8 项通过：全量元数据、目录查找、不支持牌、7 个战斗定义的结构、生成牌共享定义、打击/绝空/回避/生成牌/见切标记的实际战斗验证。
