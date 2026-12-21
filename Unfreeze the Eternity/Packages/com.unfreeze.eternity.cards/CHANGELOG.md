# Changelog
## 0.4.0 — 2026-12-21

- `ActionCatalog` 覆盖全部 29 张行动：新增 `01003`、`01006`、`01008`、`01010`、`01012`、`01019`、`01025` 的战斗定义。
- 接入 X 费与费用修正（`01003`/`01006`/`01012`）、动态射程 `ActionRangeFormula`（`01019`）、`PlayRestriction`（`01025`）。
- 接入 `SummonUnitParameters(new Decoy())`（`01008`）、`ExhaustSelectedHandCardsParameters` + `TeleportParameters.ToTargetCell()`（`01019`）、移动→伤害→移动（`01010`）。
- `CreateBaseDefinition` 现在读取 `RangeFormula` 与 `PlayRestriction`；`ActionCatalog` 不再有 metadata-only 行动。
- `CardCatalog.Tests` 扩展到 20 项，新增 X 费、费用改写、诱饵、移动→伤害→移动、选牌传送与抽牌限制的实际战斗验证。

## 0.3.0 — 2026-12-21

- 已支持战斗定义从 7 张扩展到 22 张：新增 `01004`、`01007`、`01011`、`01013`、`01016`、`01017`、`01018`、`01020`、`01021`、`01022`、`01023`、`01024`、`01026`、`01027`、`01029`，全部由共享基元 + 本牌参数组合。
- 接入范围模板几何：`disk_r1_attack`、`disk_r2 attack`、`disk r6 attack`，并把 `ActionDefinition.Area` 接到范围行动上。
- 同步当前数据库：重新生成 29 张卡的运行时展示元数据；`01001`/`01002` 射程、`01009` 的 2 格移动、稀有度等展示字段随数据库更新；`01009` 的代码效果改为 2 格。
- 新支持牌使用步骤变量（`01017`、`01026` 的弃牌数量，`01021`、`01022` 的居合消耗数量）以及 `move_with_damage` 等新基元。
- 接入触发与高阶控制流：`01013` 使用 `CardTargeted` + 条件触发，`01016` 使用击杀/未击杀条件分支，`01018`/`01024` 使用装备触发，`01027` 使用 `repeat.effect` + `played_cards_before`。
- 运行时元数据生成器开始读取 `action_effects` 的 `timing`/`trigger_event`/`condition`/`duration`/`repeat` 字段，生成 `EffectSchedules`；新增 `ActionEffectSchedules` 把这些数据转为 `EffectMetadata`、条件与重复次数表达式。
- `CardCatalog.Tests` 扩展到 18 项；`CardDatabase.Tests` 的 01001 射程断言同步到当前数据库。

## 0.2.0 — 2026-12-20

- 7 个 test 牌组战斗定义改为共享效果基元引用 + 本牌参数组合；移除了 01005 的每牌 `DelegateInstruction`。
- 新增 `ActionCatalog.EffectRegistry`（通用基元 + 逆构基元）与 `ActionCatalogDefinitionResolver`。
- 生成牌改为按行动 ID 解析；UI 不再依赖具体 instruction 类型读取攻击/移动/生成牌效果。
- 新增 `ActionEffectTypeMap`：把 test.db v0.2 的 21 种 `effect_type` 固定映射到基元 ID；当前 21 种均已对应到已实现基元。
- 7 张已支持牌改为从固定映射 + `ActionCatalog.EffectRegistry` 组合，不再直接在目录代码里引用具体基元属性。
- 数值/数量参数采用战斗包的 `ValueExpression` 契约（当前 7 张牌仍使用常量）。
- `CardCatalog.Tests` 扩展到 14 项。

## 0.1.0

- 从卡牌库 `test.db` schema v0.2 生成 29 张牌的全量运行时展示元数据。
- 提供 7 个 test 牌组战斗定义（01001、01002、01005、01009、01014、01015、01028）。
- 支持按行动 ID 查询展示数据和战斗 `ActionDefinition`；未接入战斗实现的牌显式标记为 metadata-only。
