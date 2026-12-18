# Unfreeze the Eternity — 六边形地图核心包

包名：`com.unfreeze.eternity.map`  
版本：`0.4.0`  
目标：Unity 2022.3；Core 与 Queries 为纯 C#、不依赖 `UnityEngine`

本包提供地图数据层、查询工具、地图文档存读、Unity 资产封装与地图编辑器，供《Unfreeze the Eternity》的六边形战术地图与敌方攻击范围共用。运行时数据格式始终由 Core 定义；Unity 适配层与编辑器只读写该格式。

## 1. 当前交付范围

已实现：

- 六边形几何：轴坐标 `HexCoord`、邻接方向、距离、圆盘、环、直线。
- 共用区域数据 `HexCellSet<T>`：任意有限六边形集合 + 每格数据 + 集合运算。
- 地图数据：单元、平面、稳定 ID、属性包、特殊连接、命名槽位、地图元数据。
- 统一区域模板：`RegionDefinition`/`RegionCellData`、`RegionAsset`/`RegionJson`、区域解析查询与 Region Editor，覆盖敌方攻击、行动、移动/传送与自定义区域。
- 独立查询模块：结构拓扑、寻路、可达范围、半径/原始区域解析、直线遮挡、数据校验。
- 地图文档持久化：版本化 DTO（`formatVersion = 1`）与 `HexMap` 双向映射。
- Unity 运行时适配：`MapAsset`（ScriptableObject）与 `MapJson`（JsonUtility）。
- Unity 地图编辑器窗口：画布、工具、单元属性、连接、槽位、校验、撤销重做、JSON 导入导出。
- 槽位/出生点显式编辑：从选中格添加角色/怪物/道具出生点，选择并修改已有槽位的名称、类型、单元列表与属性，画布显示出生点标记并高亮选中槽位。
- 固定布局的首张调试地图资产：`Assets/GameData/Maps/DebugArena.asset`（290 格，含双层、楼梯、阻挡、泥地、出生点）。
- 离线单元测试 51 项 + 独立副本 Unity 批处理验证。

本轮未包含（后续处理）：

- 固定种子的程序化地图生成。
- 运行时地块渲染、点击拾取、镜头与战斗规则。
- 地图/连接属性包的编辑器界面（数据已保存，目前只能通过代码或 JSON 修改这些属性；槽位属性已支持编辑）。
- 多选、复制、镜像、矩形/线段等更多画布形体工具。

## 2. 目录与程序集边界

```text
Packages/com.unfreeze.eternity.map/
  package.json
  README.md
  CHANGELOG.md
  Runtime/
    Core/       Unfreeze.Eternity.Map.Core      —— 地图与区域数据结构、文档映射；无 UnityEngine 依赖
    Queries/    Unfreeze.Eternity.Map.Queries   —— 查询、校验；引用 Core，无 UnityEngine 依赖
    Unity/      Unfreeze.Eternity.Map.Unity     —— MapAsset/MapJson、RegionAsset/RegionJson；引用 Core 与 UnityEngine
  Editor/       Unfreeze.Eternity.Map.Editor    —— 地图编辑器与区域编辑器窗口；引用 Core/Queries/Unity，仅 Editor 平台
```

- `Core` 只保存数据以及纯几何/集合/文档映射逻辑，不包含寻路或战斗判断。
- `Queries` 依赖 Core，可替换或扩展，不反向污染地图数据。
- `Core`、`Queries` 的 `.asmdef` 均设置 `noEngineReferences: true` 与 `autoReferenced: true`。
- `Unity`、`Editor` 程序集打开引擎引用；`Editor` 仅启用 Editor 平台。
- 本包放在 Unity 工程 `Packages/` 下，属于 embedded package，Unity 打开工程后会自动识别。

离线验证工程在 Unity 工程之外：

```text
Tools/
  MapPackage.Core/      以 netstandard2.1 编译 Core，检查 Unity 兼容 API
  MapPackage.Queries/   以 netstandard2.1 编译 Queries
  MapCore.Tests/        控制台测试运行器（net7.0），直接编译包源码
```

## 3. 核心数据设计

### 3.1 六边形坐标

- 使用轴向坐标 `Q, R`，立方坐标 `S = -Q - R`。
- 邻接方向顺序固定为：East、SouthEast、SouthWest、West、NorthWest、NorthEast。
- 屏幕朝向/投影由表现层决定；编辑器使用尖顶朝上（pointy-top）的 IMGUI 画布，但运行时不依赖该朝向。
- 普通邻接只在同一 `Plane` 内由坐标推导。

### 3.2 稳定单元 ID、平面与特殊路径

每个单元同时拥有：

- `Id`：稳定正整数，用于引用、槽位、连接、存读档。
- `Plane` + `HexCoord`：空间位置。不同平面可以放置相同坐标的单元，因此支持投影重叠的多层结构。
- `Properties`：可扩展属性包。

普通六边形邻接由坐标计算；楼梯、梯子、传送、单向跌落等一律表示为 `MapLink` 显式边：

- `Kind`：任意非空字符串，提供 `MapLinkKinds.Stairs / Ladder / Teleport / Drop / Climb` 常量。
- `IsBidirectional`：双向或单向 `From -> To`。
- `Cost`：完整过边费用。
- `Properties`：扩展属性包。

多层的可达性与高低差路线由“平面内普通邻接 + 跨层/特殊连接”完整表达；`cell.elevation` 只是保存的标签，不自动产生移动规则。

### 3.3 共用区域数据：`HexCellSet<T>`

`HexCellSet<T>` 是地图和敌方攻击范围共用的“六边形地格集合 + 每格数据”容器：

- 稀疏、有限、可为任意形状。
- 每格携带任意类型 `T`。
- 有序遍历：按 Q、R 排序，便于复现与序列化。
- 支持添加、覆盖、删除、`Map`、`Where`、`Union`（带冲突值合并函数）、`Intersect`、`Except`、`Translate`、`FromDisk`、`FromCoords`、条目导出。
- `HexCellEntry<T>` 是序列化/外部数据交换的中性结构。

后续敌方攻击范围可以直接使用 `HexCellSet<敌方逐格数据>`；本包不限定攻击数据的字段。

### 3.4 可扩展属性

- `PropertyKey`：稳定字符串标识，可在不修改包的情况下定义新键。
- `PropertyValue`：标签值，当前支持 `Boolean / Integer / Number / Text` 四种；类型不匹配时读取会抛出 `InvalidOperationException`。
- `PropertyBag`：有序、可克隆的属性字典；可通过类型化读取方法访问。

标准单元键（`CellPropertyKeys`）：

| 键 | 类型 | 默认值 | 当前由谁解释 |
|---|---|---|---|
| `cell.terrain` | Text | 空字符串 | 仅存储；可作地形语义标识 |
| `cell.playable` | Boolean | `true` | 默认遍历规则、半径查询、校验 |
| `cell.passable` | Boolean | `true` | 默认遍历规则、严格连通性校验 |
| `cell.move_cost` | Integer | `1` | 默认遍历规则；负数会被校验器报告 |
| `cell.blocks_line_of_sight` | Boolean | `false` | 视线查询预设 |
| `cell.blocks_attack_range` | Boolean | `false` | 攻击范围遮挡查询预设 |
| `cell.elevation` | Integer | `0` | 仅存储；不自动参与移动判定 |
| `cell.cover` | Integer | `0` | 仅存储 |

非标准属性（危险地形、增益地形、元素附着、事件标记等）直接使用新的 `PropertyKey` 保存，不需要修改 Core。是否被规则解释由使用方决定。

`cell.playable = false` 用于纯展示外围格：默认不进入寻路、默认半径查询会排除它，校验连通性时不把它视为战斗格子。**是否可通行（passable）与是否可被攻击范围覆盖是两件事**：不可通行格仍可出现在攻击范围原始形状中，默认半径查询也不会因 passable=false 而删除它。

### 3.5 命名槽位与地图元数据

`MapSlot` 表示出生点、区域或目标位置：`Name` 唯一、`Kind` 为任意字符串、`CellIds` 按插入顺序去重、`Properties` 可扩展。槽位与稳定单元 ID 绑定，因此移动单元不会破坏引用。

约定类型见 `MapSlotKinds`：`spawn.player`、`spawn.enemy`、`spawn.item` 分别为角色、怪物、道具出生点；`zone`、`objective`、`point_of_interest` 及其他任意非空字符串也可使用。出生点通常是单格槽位。

`HexMap` 提供：

- `Id`（只读、稳定）、`DisplayName`、`Version`、`Metadata`。
- 单元：自动/显式 ID 添加、按 ID/位置查询、移动、删除。
- 连接：添加/删除/查询入射与出边。
- 槽位：添加/删除/改名、替换单元列表、按类型查询。

关键约束：

- 单元 ID、连接 ID 稳定且唯一；显式 ID 会推进后续自动 ID，避免碰撞。
- 同一平面同一坐标只能有一个单元；不同平面可共享坐标。
- 连接不能自连；费用必须非负；两端必须存在。
- 删除单元前必须先删除引用它的连接和槽位引用，否则抛出 `InvalidOperationException`。
- 传入的属性包会被克隆，后续修改原对象不会影响地图数据。
- 当前实现不是线程安全的；并发读取需要调用方自行同步。

### 3.6 文档存读：`MapDocumentMapper`

`Unfreeze.Eternity.Map.Serialization` 中的 DTO 是地图的保存/读取中性格式：

- `MapDocumentDto.formatVersion` 当前为 `1`。读取不认识的版本会抛 `NotSupportedException`。
- `MapDocumentDto.map` 包含 ID、显示名、内容版本、元数据、单元、连接、槽位。
- `MapCellDto` 保存 ID、平面、Q/R 与属性；`MapLinkDto`、`MapSlotDto` 同样保存稳定 ID/引用与属性。
- 每个属性保存 key、kind 与四个类型槽（boolean/integer/number/text），与 Unity 的 `JsonUtility`/资产序列化兼容。
- `MapDocumentMapper.FromMap(HexMap)` / `ToMap(MapDocumentDto)` 完成双向映射；空列表兼容、缺失 map、重复属性键、非法属性类型/版本会给出明确异常。

DTO 本身不运行地图规则，也不替代 `MapValidator` 的数据校验。Unity 侧已验证 `double` 属性值在 `JsonUtility` 与资产重新加载后保持为 `1.25`、`0.5`。

### 3.7 Unity 运行时适配

- `MapAsset`（`Assets/...` 资源）：`[SerializeField] MapDocumentDto document`，通过 `ToHexMap()` 按需生成新的 `HexMap`，通过 `SetFromHexMap(HexMap)` 写回序列化数据。它不持有战斗占用或临时状态。
- `MapJson`：`JsonUtility` 适配，提供 `Serialize`、`Deserialize`、`TryDeserialize` 与 `FromDocument`/`ParseDocument`。格式与数据错误校验仍由 Core 的 `MapDocumentMapper` 完成。

资产路径约定：`Assets/GameData/Maps/<MapId>.asset`（首张调试地图为 `DebugArena.asset`）。

### 3.8 区域模板系统

- `RegionDefinition`：稳定区域 ID、显示名、内容版本、`Kind`、`Anchor`、`ObstacleFilter`、元数据属性包与有限地格集合。
- `RegionCellData`：每格有序数值列表（可用于敌方同格多段时序数值、行动权重等）与扩展属性包。
- `RegionKinds` 提供 `enemy_attack / action_range / movement_range / teleport_range / zone / generic`；`RegionAnchors` 提供 `actor / target / trigger / fixed`，均为可扩展字符串约定。
- `RegionObstacleFilter`：`None / AttackRange / LineOfSight`，分别对应不裁剪、读取 `cell.blocks_attack_range` 或读取 `cell.blocks_line_of_sight`。
- `RegionDocumentDto` 与 `RegionDocumentMapper` 完成区域文档（格式版本 1）与 `RegionDefinition` 的双向映射。
- `RegionPlacementQuery.Resolve` 把区域相对坐标平移到锚点单元所在平面，只保留地图中存在的格，并按遮挡过滤；可另传 `filterOriginCellId` 指定独立过滤起点。
- Unity 侧使用 `RegionAsset` 与 `RegionJson` 存读区域模板。示例资产位于 `Assets/GameData/Regions/`：`ActionRange_Demo` 与 `EnemyAttack_Demo`。

## 4. 查询模块

### 4.1 结构拓扑

`MapTopologyQuery` 不应用任何通行规则：

- `GetNeighborCells`：同平面普通邻接单元。
- `GetOutgoingEdges`：普通邻接边在前（按方向顺序），有效特殊连接边在后（按连接 ID）。
- `GetAdjacentCellIds`：去重、排序后的相邻单元 ID。

### 4.2 动态状态边界与 `ITraversalRules`

地图数据**不保存**角色占位、临时阻挡、诱饵占位等动态状态。战斗模块实现 `ITraversalRules` 并传给查询：

- `CanEnterCell`：是否允许进入（中间格或目标格）。
- `CanStopOnCell`：是否允许作为路径/范围结果终点。
- `GetEnterCost`：普通进入费用（非负）。
- `CanUseLink` / `GetLinkCost`：连接是否可用及过边费用（非负）。

默认规则 `DefaultTraversalRules`：

- 可进入/可停留 = `playable && passable`。
- 普通移动费用 = `max(0, cell.move_cost)`。
- 所有连接可用；连接费用 = `max(0, link.Cost)`。
- 通过连接时**不额外叠加**目标格的 `move_cost`；连接费用就是该步总费用。需要叠加时可在自定义规则中实现。

### 4.3 寻路与可达

- `PathfindingQuery.FindPath(map, start, target, rules = null)`：确定性 Dijkstra，代价相同优先较小单元 ID；返回 `Found / TotalCost / CellIds / Steps`。目标必须满足 `CanStopOnCell`；起点等于终点时返回代价 0 的平凡路径。
- `ReachabilityQuery.GetReachable(map, start, budget, rules = null)`：返回预算内可作为停留点的单元及最低费用；起点始终包含；可穿过但不能停留的单元不会被列出，但可继续穿越它到达后方单元。

### 4.4 半径与原始区域

`RangeQuery` 将调用方提供的半径或原始坐标解析为现有地图单元：

- `GetCellsInRadius`、`GetCellsInRing`：默认只包含 `playable` 单元，不因 `passable=false` 排除；按距离/Q/R 或 Q/R 稳定排序。
- `GetCellsInRegion`：解析任意坐标集合，去重、跳过不存在的单元，默认同样只保留 playable。
- 三个方法都提供 `includeNonPlayable` 参数。半径值和“行动能覆盖哪些格”的原始数据由行动/意图等调用方提供，地图模块不推断。

### 4.5 直线遮挡与攻击范围

`LineOfSightQuery`：

- 沿 `HexMath.GetLine` 的直线六边形格检查中间格是否满足阻挡谓词。
- 预设：`HexLineQueryOptions.LineOfSight` 读取 `cell.blocks_line_of_sight`；`AttackRange` 读取 `cell.blocks_attack_range`；也可传入任意谓词或 `FromProperty(key)` 读取自定义布尔属性。
- 默认不把目标格自身当作阻挡；`includeTargetAsBlocker=true` 可改变。
- 跨平面直线无定义，返回 `false` 或在过滤时排除。
- 直线中间没有地图单元的坐标不构成阻挡。
- `FilterVisible` / `FilterAttackRange` 接收**外部提供的原始范围**，保持输入顺序、去重、只做遮挡过滤；不检查 passable 或 playable。
- 当前实现是六边形格图中的直线近似，不是连续几何的精确 3D 遮挡。

### 4.6 校验

`MapValidator.Validate(map, options = null)` 返回结构化 `MapValidationReport`：

- 报告地图、单元、标准属性类型/数值、连接、槽位、必需槽位、连通性问题。
- `MapConnectivityMode.Structural`（默认）：按 `playable` 单元的结构拓扑（同平面邻接 + 有向连接）检查是否都能从根到达，忽略 passable 与费用。
- `MapConnectivityMode.Traversable`：只把 `playable && passable` 单元作为节点，再检查结构连接；这是静态的严格移动检查，不含动态占位。
- 未指定根时取最小 ID 的可检查单元；可用 `StartCellId` 指定；单向连接按方向生效。
- `RequiredSlotNames` 可要求特定命名槽位存在。
- `RequirePlayableCellsConnected=false` 可关闭连通性检查。
- 校验不会因标准属性类型错误直接抛异常。

## 5. Unity 地图编辑器

打开方式：

- 菜单 `Tools/Unfreeze the Eternity/Hex Map Editor`；
- 或在 Project 视图双击一个 `MapAsset`。

### 5.1 画布

- 画布显示当前平面的单元，颜色区分：蓝=可通行；棕=阻挡移动；紫=阻挡攻击或视线；灰=展示格。
- 单格槽位在上方显示标记：`P` 角色出生点、`E` 怪物出生点、`I` 道具点、`Z` 区域、`O` 目标、`S` 其他；选中的槽位以青色轮廓标出它在当前平面的所有单元。
- 左键=当前工具；中键拖动平移；滚轮缩放；`平面` 输入框切换平面；`适应视图` 重新框选当前平面。
- 连接以黄线显示（两个端点都在当前平面时），单元 ID 在缩放足够时显示在格内。
- 工具：选择、绘格、擦除、阻挡移动、展示格、阻挡攻击、阻挡视线。
- 绘格会新增不存在的单元；切换类工具作用于已有单元；拖拽连续操作合并为一次撤销。

### 5.2 顶部与右侧页签

- 资产：从工程选择 `MapAsset`；`新建` 生成新的 `.asset`；`保存` / `另存为` 写入资产。
- JSON：`导出 JSON` 导出当前工作地图；`导入 JSON` 经 `JsonUtility` 与 Core 校验后成为内存工作地图（未保存为资产，保存需再执行保存/另存为）。
- 撤销/重做：最多 50 步，快照使用 `MapDocumentDto`；修改属性、画格、填写批量区域、增删连接/槽位/单元都进入历史。
- 页签：
  - **地图**：ID、显示名、内容版本、单元/连接/槽位计数、当前平面、资产路径；从中心 `(Q,R)` 按半径**仅新增**填充（半径 9 = 271 格）。地图元数据可在 JSON/API 中读取，当前页签未提供编辑控件。
  - **单元**：标准属性开关/数值编辑（保留未显式设置的默认值语义）；自定义属性增删改（布尔/整数/浮点/文本）；删除选中单元（被连接或槽位引用时会报错）。
  - **连接**：列出/删除连接；输入起点/终点 ID、类型、费用、双向标记后新增。可用“用选中”填入当前单元 ID。
  - **出生点/槽位**：列出/选择/删除槽位；选中后编辑名称、类型、单元 ID 列表并“应用修改/还原”；可从选中格快速添加角色/怪物/道具出生点或替换/追加单元；可编辑槽位属性。支持通用新增槽位（名称、类型、单元列表）。
  - **校验**：选择 Structural/Traversable、是否检查连通性、可选起点；显示结构化诊断。

### 5.3 首张调试地图

`Assets/GameData/Maps/DebugArena.asset`（map id `debug_arena`）：

- 平面 0：半径 9 主战场 271 格；其中 10 格不可通行墙体（同时阻挡视线/攻击范围，高程 2）、4 格泥地（移动费用 2）、3 格掩体值 2。
- 平面 1：半径 2 上层平台 19 格。
- 两条双向楼梯连接主平面与上层平台。
- 5 个命名槽位：`player_start`、`enemy_1`、`enemy_2`、`upper_platform`、`upper_stairs`。
- 地图元数据包含文本/布尔/整数/浮点（`difficulty = 1.25`）；玩家起点携带自定义浮点属性 `light.level = 0.5`。
- Structural 与 Traversable 校验均通过；从玩家起点到 `enemy_1` 费用 12，到上层平台中心费用 8。

这是一张固定布局、加载后可继续在编辑器里手改的调试地图，不是程序化生成算法。

## 6. 用法示例

```csharp
using UnityEngine;
using Unfreeze.Eternity.Map;
using Unfreeze.Eternity.Map.Queries;
using Unfreeze.Eternity.Map.Unity;

var map = new HexMap("debug_arena", "Debug Arena", 1);
HexCell start = map.AddCell(new HexCoord(0, 0));
HexCell enemySpot = map.AddCell(new HexCoord(2, 0));

HexCell wall = map.AddCell(new HexCoord(3, 0));
wall.Properties.SetBoolean(CellPropertyKeys.Passable, false);
wall.Properties.SetBoolean(CellPropertyKeys.BlocksAttackRange, true);
wall.Properties.SetBoolean(CellPropertyKeys.BlocksLineOfSight, true);

HexCell upper = map.AddCell(new HexCoord(0, 0), 1);
MapLink stairs = map.AddLink(start.Id, upper.Id, MapLinkKinds.Stairs, bidirectional: true, cost: 1);
map.AddSlot("player_start", MapSlotKinds.PlayerSpawn, start.Id);
map.AddSlot("enemy_1", MapSlotKinds.EnemySpawn, enemySpot.Id);

string json = MapJson.Serialize(map, true);
HexMap imported = MapJson.Deserialize(json);

MapAsset asset = ScriptableObject.CreateInstance<MapAsset>();
asset.SetFromHexMap(map);              // 编辑器里随后 AssetDatabase.CreateAsset / SaveAssets
HexMap runtimeMap = asset.ToHexMap();   // 运行时按需生成一份独立的 HexMap
```

自定义占位规则示例（在战斗模块内）：

```csharp
public sealed class BattleTraversalRules : ITraversalRules
{
    private readonly HashSet<int> _occupied;
    public BattleTraversalRules(IEnumerable<int> occupied) { _occupied = new HashSet<int>(occupied); }

    public bool CanEnterCell(HexMap map, HexCell cell) => cell.IsPlayable && cell.IsPassable;
    public bool CanStopOnCell(HexMap map, HexCell cell) => CanEnterCell(map, cell) && !_occupied.Contains(cell.Id);
    public int GetEnterCost(HexMap map, HexCell cell) => cell.MoveCost;
    public bool CanUseLink(HexMap map, MapLink link, int fromCellId) => true;
    public int GetLinkCost(HexMap map, MapLink link, int fromCellId) => link.Cost;
}
```

## 7. 验证

### 7.1 离线

```powershell
dotnet build Tools/MapPackage.Core/MapPackage.Core.csproj -c Release
dotnet build Tools/MapPackage.Queries/MapPackage.Queries.csproj -c Release
dotnet run --project Tools/MapCore.Tests/MapCore.Tests.csproj -c Release
```

- Core 与 Queries 以 `netstandard2.1` 各编译通过；测试工程以 `net7.0` 编译并运行。
- 51 项测试全部通过，覆盖几何、区域集合、属性、地图约束、地图/区域文档往返、区域解析与遮挡、跨平面/连接、寻路、可达、半径、遮挡、槽位改名/校验及 271 格规模。
- 测试运行器支持过滤：`dotnet run --project Tools/MapCore.Tests/MapCore.Tests.csproj -c Release -- Pathfinding`。

### 7.2 Unity 2022.3.0f1c1

在独立工程副本中以批处理方式完成：

- 四个程序集（Core / Queries / Unity / Editor）全部编译成功。
- 使用 `MapJson` 读取调试地图 JSON（地图元数据浮点 `1.25`、单元自定义浮点 `0.5` 均保持）。
- 经 `MapValidator` 的 Structural 与 Traversable 校验，寻路到 `enemy_1` 费用 12。
- 通过 `MapAsset` 创建 `DebugArena.asset`，再启动第二个 Unity 进程从磁盘重新加载并校验单元/连接/槽位/属性/浮点值。
- 编辑器窗口类型 `Unfreeze.Eternity.Map.Editor.MapEditorWindow` 已载入 `Unfreeze.Eternity.Map.Editor` 程序集。
- 区域系统在独立副本中验证：区域 JSON 经 `JsonUtility` 往返、`RegionAsset` 创建并在第二个 Unity 进程中从磁盘重载；在 `DebugArena` 上解析 `ActionRange_Demo` 为 19 个有效格、`EnemyAttack_Demo` 为 7 个有效格。
- 当前工程中的 Unity Editor 已编译导入当前版本的四个程序集并导入 `DebugArena.asset`。

## 8. 默认口径（待主创确认）

以下是为推进实现先采用的默认口径；如与主创设计不同，可在不改结构的前提下调整：

1. 攻击范围遮挡采用“从来源格到目标格的直线中间格阻挡”近似；障碍格自身默认仍可作为目标。
2. 连接费用是整步费用，不自动加目标格进入费用；所有连接类型默认可用，具体限制由 `ITraversalRules` 或扩展属性实现。
3. 半径查询默认排除 `playable=false` 的展示格，但保留 `passable=false` 的格子。
4. 静态连通性默认采用 Structural 模式；需要严格检查静态可通行单元时显式选择 Traversable。
5. 属性值类型目前为布尔/整数/浮点/文本；标签、效果等以新键或文本键表达。
6. 编辑器修改不改变运行时数据格式；`MapAsset` 只保存文档 DTO，地图元数据/连接的自定义属性目前通过代码或 JSON 修改，槽位属性可在编辑器中修改。

## 9. 下一阶段

1. 在编辑器中继续手改地图资产，并按实际需要补充地图/连接的属性包编辑（槽位属性已支持）。
2. 增加多选、复制、镜像、矩形等更多画布形体工具。
3. 持久化完善：保存时机、版本迁移、构建时的地图资源加载路径（Resources/Addressables 等）。
4. 固定种子生成模块：在 Core 之外提供确定性生成，再产出同样的 `HexMap`。
5. 战斗与表现接入：实现 `ITraversalRules` 处理占位/临时阻挡；表现层读取 `HexMap`、`MapAsset`、`RegionAsset` 与 `RegionPlacementQuery`。
