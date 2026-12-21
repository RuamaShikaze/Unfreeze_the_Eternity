-- ============================================================
-- Unfreeze the Eternity — 敌人库结构 v0.2
-- 日期：2026-12-18
-- 引擎侧基准：
--   Packages/com.unfreeze.eternity.battle/Runtime/Core/BattleUnit.cs
--   Packages/com.unfreeze.eternity.battle/Runtime/Core/EnemyIntent.cs
--   Packages/com.unfreeze.eternity.battle/Runtime/Core/BattleEngine.cs
--   Packages/com.unfreeze.eternity.battle/Runtime/Core/EnemyPhaseExecutor.cs
--   Packages/com.unfreeze.eternity.map/Runtime/Core/Regions/*
-- 规则基准：
--   AI交流区/主控_决策记录.md（2026-12-18 最新）
--   AI交流区/00_项目基本设定总览_v0.2.md
--   AI交流区/战斗会话_规则口径确认_v0.1_20261218.md
--   AI交流区/地图会话_区域系统交付_v0.3_20261218.md
-- 说明：
--   * 本库可在 SQLite 3 中执行，用于创建空库或复用为其他测试库。
--   * 枚举取值统一见 lookup_values 表；code 与 CHECK 列表保持一致。
--   * source 取值：card_text=卡面/原稿原文；rule=规则/实现口径；
--     inferred=推补；pending=待补。
--   * 主创确认：敌人本体不含初始护盾，护盾只能由意图步骤赋予/刷新。
--   * 主创确认：首期敌人行为为移动与攻击，另保留自身增益/护盾刷新；
--     施加减益/状态、召唤等不在本轮范围内。
--   * 每个敌人一回合锁定一个 EnemyIntent；意图按 seq 顺序执行步骤。
--   * 2026-12-18 追加（主创确认）：
--     - 敌人在仇恨距离（aggro_distance，按与主角的六边形距离判定）外完全待机；
--     - 攻击模板增加“射程”（range：敌人到攻击中心的最大距离）与
--       “攻击中心”（attack_center：模板内中心格，通常为 (0,0)）；
--     - AI 在射程内枚举攻击中心格，并将模板旋转 6 个朝向；
--     - 移动与移动+攻击的步骤由 enemyai 规划器生成，意图数据不手写 move 步骤。
--   * 2026-12-18 晚追加确认（不改表结构）：
--     - 默认每回合刷新护盾；刷新值由意图赋予累计，属于 enemyai 运行时状态；
--     - 攻击区域遮挡起点=攻击中心；
--     - move_budget 按路径费用；
--     - 多攻击步骤要求每个攻击步骤都可覆盖；
--     - 嘲讽范围写在卡牌里，敌人库不新增嘲讽半径字段。
--   * 2026-12-22 主创确认（不改表结构）：
--     - enemy_id 为 4 位数字：前 2 位表示阶段（01=第一阶段），
--       后 2 位表示编号（从 01 开始）；当前测试敌人为 0101–0105。
-- ============================================================

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS schema_meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

-- 所有枚举/字典值的统一来源
CREATE TABLE IF NOT EXISTS lookup_values (
    domain      TEXT NOT NULL,
    code        TEXT NOT NULL,
    label_zh    TEXT NOT NULL,
    description TEXT NULL,
    PRIMARY KEY (domain, code)
);

-- 敌人攻击范围模板：对应地图包 RegionDefinition。
-- cells_json 为区域相对坐标数组，例如
-- [{"q":0,"r":0,"values":[5]},{"q":1,"r":0,"values":[5]}]
-- values 是有序数值列表；战斗内核把每个值当作一个独立伤害段。
CREATE TABLE IF NOT EXISTS enemy_attack_templates (
    template_id     TEXT PRIMARY KEY,
    name            TEXT NOT NULL,
    shape           TEXT NOT NULL
                    CHECK (shape IN ('disk', 'ring', 'line', 'custom')),
    radius          INTEGER NULL CHECK (radius IS NULL OR radius >= 0),
    range           INTEGER NOT NULL CHECK (range >= 0),
    attack_center   TEXT NOT NULL
                    CHECK (json_valid(attack_center)
                           AND json_type(attack_center) = 'object'
                           AND typeof(json_extract(attack_center, '$.q')) = 'integer'
                           AND typeof(json_extract(attack_center, '$.r')) = 'integer'),
    cells_json      TEXT NOT NULL
                    CHECK (json_valid(cells_json) AND json_type(cells_json) = 'array'),
    anchor          TEXT NOT NULL DEFAULT 'actor'
                    CHECK (anchor IN ('actor', 'target', 'trigger', 'fixed')),
    obstacle_filter TEXT NOT NULL DEFAULT 'attack_range'
                    CHECK (obstacle_filter IN ('none', 'attack_range', 'line_of_sight')),
    content_version INTEGER NOT NULL DEFAULT 1 CHECK (content_version >= 1),
    description     TEXT NOT NULL,
    source          TEXT NOT NULL
                    CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    review_status   TEXT NOT NULL
                    CHECK (review_status IN ('complete', 'inferred', 'pending')),
    notes           TEXT NULL,
    CHECK (shape = 'custom' OR radius IS NOT NULL)
);

-- 敌人本体（静态定义）；不包含初始护盾列。
CREATE TABLE IF NOT EXISTS enemies (
    enemy_id                  TEXT PRIMARY KEY,
    name                      TEXT NOT NULL UNIQUE,
    tier                      TEXT NOT NULL DEFAULT 'normal'
                              CHECK (tier IN ('normal', 'elite', 'boss', 'summon', 'test')),
    max_hp                    INTEGER NOT NULL CHECK (max_hp > 0),
    speed                     INTEGER NOT NULL,
    aggro_distance            INTEGER NOT NULL DEFAULT 0 CHECK (aggro_distance >= 0),
    move_budget               INTEGER NOT NULL DEFAULT 0 CHECK (move_budget >= 0),
    movement_traits           TEXT NOT NULL DEFAULT '',
    ai_mode                   TEXT NOT NULL DEFAULT 'weighted_random'
                              CHECK (ai_mode IN ('weighted_random', 'priority', 'sequence')),
    ai_avoid_immediate_repeat INTEGER NOT NULL DEFAULT 0
                              CHECK (ai_avoid_immediate_repeat IN (0, 1)),
    targeting_rule            TEXT NOT NULL DEFAULT 'nearest_hostile'
                              CHECK (targeting_rule IN
                                     ('nearest_hostile', 'taunt_first_then_nearest',
                                      'lowest_hp', 'player_only')),
    description               TEXT NOT NULL,
    source                    TEXT NOT NULL
                              CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    review_status             TEXT NOT NULL
                              CHECK (review_status IN ('complete', 'inferred', 'pending')),
    review_note               TEXT NULL,
    notes                     TEXT NULL
);

-- 意图库；意图只描述“敌人将要做什么”，不叫行动。
-- icon 供“敌人头顶小图标”使用，可为空。
CREATE TABLE IF NOT EXISTS enemy_intents (
    intent_id     TEXT PRIMARY KEY,
    name          TEXT NOT NULL,
    icon          TEXT NULL,
    description   TEXT NOT NULL,
    source        TEXT NOT NULL
                  CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    review_status TEXT NOT NULL
                  CHECK (review_status IN ('complete', 'inferred', 'pending')),
    review_note   TEXT NULL,
    notes         TEXT NULL
);

-- 意图的有序步骤。
-- 原生支持：move、attack。
-- 本库另记录：gain_shield、self_buff（需要战斗内核扩展非伤害意图步骤）。
CREATE TABLE IF NOT EXISTS enemy_intent_steps (
    step_id          INTEGER PRIMARY KEY AUTOINCREMENT,
    intent_id        TEXT NOT NULL REFERENCES enemy_intents(intent_id) ON DELETE CASCADE,
    seq              INTEGER NOT NULL CHECK (seq >= 1),
    step_type        TEXT NOT NULL
                     CHECK (step_type IN ('move', 'attack', 'gain_shield', 'self_buff')),
    area_template_id TEXT NULL REFERENCES enemy_attack_templates(template_id),
    damage_type      TEXT NULL
                     CHECK (damage_type IS NULL OR damage_type IN ('normal', 'emp')),
    move_rule        TEXT NULL
                     CHECK (move_rule IS NULL OR move_rule IN
                            ('approach_attack', 'approach', 'kite', 'retreat', 'stay', 'fixed_cell')),
    amount_formula   TEXT NULL,
    duration_kind    TEXT NULL
                     CHECK (duration_kind IS NULL OR duration_kind IN
                            ('instant', 'turn', 'rounds', 'battle', 'permanent')),
    duration_rounds  INTEGER NULL CHECK (duration_rounds IS NULL OR duration_rounds >= 1),
    buff_type        TEXT NULL
                     CHECK (buff_type IS NULL OR buff_type IN
                            ('attack_damage_bonus', 'speed_bonus')),
    params_json      TEXT NULL
                     CHECK (params_json IS NULL
                            OR (json_valid(params_json) AND json_type(params_json) = 'object')),
    source           TEXT NOT NULL
                     CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes            TEXT NULL,
    UNIQUE (intent_id, seq),
    CHECK (
        (step_type = 'attack'
            AND area_template_id IS NOT NULL
            AND damage_type IS NOT NULL
            AND move_rule IS NULL
            AND amount_formula IS NULL
            AND buff_type IS NULL
            AND duration_kind IS NULL
            AND duration_rounds IS NULL)
        OR
        (step_type = 'move'
            AND move_rule IS NOT NULL
            AND area_template_id IS NULL
            AND damage_type IS NULL
            AND amount_formula IS NULL
            AND buff_type IS NULL
            AND duration_kind IS NULL
            AND duration_rounds IS NULL)
        OR
        (step_type = 'gain_shield'
            AND amount_formula IS NOT NULL
            AND area_template_id IS NULL
            AND damage_type IS NULL
            AND move_rule IS NULL
            AND buff_type IS NULL
            AND duration_kind IS NOT NULL
            AND (duration_kind <> 'rounds' OR duration_rounds IS NOT NULL)
            AND (duration_kind = 'rounds' OR duration_rounds IS NULL))
        OR
        (step_type = 'self_buff'
            AND buff_type IS NOT NULL
            AND amount_formula IS NOT NULL
            AND area_template_id IS NULL
            AND damage_type IS NULL
            AND move_rule IS NULL
            AND duration_kind IS NOT NULL
            AND (duration_kind <> 'rounds' OR duration_rounds IS NOT NULL)
            AND (duration_kind = 'rounds' OR duration_rounds IS NULL))
    )
);

-- 敌人 AI 选择规则：某个敌人可以使用哪些意图，以及在什么条件下以什么权重/优先级选用。
-- 选择算法、冷却与阶段的准确口径见 README 与 mechanics 表。
CREATE TABLE IF NOT EXISTS enemy_ai_rules (
    rule_id            INTEGER PRIMARY KEY AUTOINCREMENT,
    enemy_id           TEXT NOT NULL REFERENCES enemies(enemy_id) ON DELETE CASCADE,
    intent_id          TEXT NOT NULL REFERENCES enemy_intents(intent_id),
    priority           INTEGER NOT NULL DEFAULT 0,
    weight             REAL NOT NULL DEFAULT 1 CHECK (weight > 0),
    condition          TEXT NOT NULL DEFAULT 'always'
                       CHECK (condition IN
                              ('always', 'target_in_attack_region',
                               'target_outside_attack_region',
                               'self_shield_at_most', 'self_shield_at_least',
                               'target_has_status', 'round_at_least')),
    condition_params_json TEXT NULL
                       CHECK (condition_params_json IS NULL
                              OR (json_valid(condition_params_json)
                                  AND json_type(condition_params_json) = 'object')),
    min_hp_pct         REAL NULL
                       CHECK (min_hp_pct IS NULL OR (min_hp_pct >= 0 AND min_hp_pct <= 100)),
    max_hp_pct         REAL NULL
                       CHECK (max_hp_pct IS NULL OR (max_hp_pct >= 0 AND max_hp_pct <= 100)),
    cooldown_rounds    INTEGER NOT NULL DEFAULT 0 CHECK (cooldown_rounds >= 0),
    max_uses_per_battle INTEGER NULL
                       CHECK (max_uses_per_battle IS NULL OR max_uses_per_battle > 0),
    enabled            INTEGER NOT NULL DEFAULT 1 CHECK (enabled IN (0, 1)),
    source             TEXT NOT NULL
                       CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes              TEXT NULL,
    CHECK (min_hp_pct IS NULL OR max_hp_pct IS NULL OR min_hp_pct <= max_hp_pct)
);

-- 与敌人数据相关的规则口径说明
CREATE TABLE IF NOT EXISTS mechanics (
    mechanic_id TEXT PRIMARY KEY,
    name        TEXT NOT NULL,
    summary     TEXT NOT NULL,
    details     TEXT NOT NULL,
    source      TEXT NOT NULL
                CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes       TEXT NULL
);

-- 需要主创/设计确认或补齐的事项，连同补齐方法。
CREATE TABLE IF NOT EXISTS open_items (
    item_id       INTEGER PRIMARY KEY AUTOINCREMENT,
    target_type   TEXT NOT NULL
                  CHECK (target_type IN
                         ('enemy', 'intent', 'intent_step', 'ai_rule',
                          'attack_template', 'global', 'engine_gap', 'mechanics')),
    target_id     TEXT NULL,
    field_name    TEXT NULL,
    issue         TEXT NOT NULL,
    current_value TEXT NULL,
    how_to_fill   TEXT NOT NULL,
    priority      TEXT NOT NULL CHECK (priority IN ('high', 'medium', 'low')),
    status        TEXT NOT NULL DEFAULT 'open' CHECK (status IN ('open', 'resolved'))
);

-- ---------- 视图 ----------

CREATE VIEW IF NOT EXISTS v_enemies_overview AS
SELECT
    e.enemy_id,
    e.name,
    e.tier,
    (SELECT label_zh FROM lookup_values WHERE domain = 'tier' AND code = e.tier) AS tier_zh,
    e.max_hp,
    e.speed,
    e.aggro_distance,
    e.move_budget,
    e.movement_traits,
    e.ai_mode,
    (SELECT label_zh FROM lookup_values WHERE domain = 'ai_mode' AND code = e.ai_mode) AS ai_mode_zh,
    e.ai_avoid_immediate_repeat,
    e.targeting_rule,
    (SELECT label_zh FROM lookup_values WHERE domain = 'targeting_rule'
        AND code = e.targeting_rule) AS targeting_rule_zh,
    (SELECT COUNT(*) FROM enemy_ai_rules r
        WHERE r.enemy_id = e.enemy_id AND r.enabled = 1) AS enabled_rule_count,
    (SELECT COUNT(DISTINCT r.intent_id) FROM enemy_ai_rules r
        WHERE r.enemy_id = e.enemy_id) AS intent_count,
    e.description,
    e.source,
    e.review_status,
    e.review_note,
    e.notes
FROM enemies e;

CREATE VIEW IF NOT EXISTS v_enemy_intents AS
SELECT
    i.intent_id,
    i.name,
    i.icon,
    i.description,
    (SELECT COUNT(*) FROM enemy_intent_steps s WHERE s.intent_id = i.intent_id) AS step_count,
    (SELECT COUNT(*) FROM enemy_intent_steps s
        WHERE s.intent_id = i.intent_id AND s.step_type = 'attack') AS attack_step_count,
    i.source,
    i.review_status,
    i.review_note,
    i.notes
FROM enemy_intents i;

CREATE VIEW IF NOT EXISTS v_enemy_intent_steps AS
SELECT
    s.intent_id,
    i.name AS intent_name,
    s.seq,
    s.step_type,
    (SELECT label_zh FROM lookup_values WHERE domain = 'step_type'
        AND code = s.step_type) AS step_type_zh,
    CASE s.step_type
        WHEN 'attack' THEN '攻击：' || s.area_template_id || ' / ' || s.damage_type
        WHEN 'move' THEN '移动：' || s.move_rule
        WHEN 'gain_shield' THEN '获得护盾：' || s.amount_formula
        WHEN 'self_buff' THEN '自身增益：' || s.buff_type || ' +' || s.amount_formula
    END AS step_summary,
    s.area_template_id,
    t.name AS attack_template_name,
    s.damage_type,
    s.move_rule,
    s.amount_formula,
    s.duration_kind,
    s.duration_rounds,
    s.buff_type,
    s.params_json,
    s.source,
    s.notes
FROM enemy_intent_steps s
JOIN enemy_intents i ON i.intent_id = s.intent_id
LEFT JOIN enemy_attack_templates t ON t.template_id = s.area_template_id
ORDER BY s.intent_id, s.seq;

CREATE VIEW IF NOT EXISTS v_enemy_ai_rules AS
SELECT
    r.rule_id,
    r.enemy_id,
    e.name AS enemy_name,
    r.intent_id,
    i.name AS intent_name,
    r.priority,
    r.weight,
    r.condition,
    (SELECT label_zh FROM lookup_values WHERE domain = 'ai_condition'
        AND code = r.condition) AS condition_zh,
    r.condition_params_json,
    r.min_hp_pct,
    r.max_hp_pct,
    r.cooldown_rounds,
    r.max_uses_per_battle,
    r.enabled,
    r.source,
    r.notes
FROM enemy_ai_rules r
JOIN enemies e ON e.enemy_id = r.enemy_id
JOIN enemy_intents i ON i.intent_id = r.intent_id
ORDER BY r.enemy_id, r.priority DESC, r.rule_id;

CREATE VIEW IF NOT EXISTS v_attack_templates AS
SELECT
    t.template_id,
    t.name,
    t.shape,
    (SELECT label_zh FROM lookup_values WHERE domain = 'area_shape'
        AND code = t.shape) AS shape_zh,
    t.radius,
    t.range,
    t.attack_center,
    json_array_length(t.cells_json) AS cell_count,
    t.anchor,
    (SELECT label_zh FROM lookup_values WHERE domain = 'region_anchor'
        AND code = t.anchor) AS anchor_zh,
    t.obstacle_filter,
    (SELECT label_zh FROM lookup_values WHERE domain = 'obstacle_filter'
        AND code = t.obstacle_filter) AS obstacle_filter_zh,
    t.content_version,
    t.description,
    t.source,
    t.review_status,
    t.notes
FROM enemy_attack_templates t;

CREATE VIEW IF NOT EXISTS v_open_items AS
SELECT
    item_id,
    target_type,
    target_id,
    field_name,
    issue,
    current_value,
    how_to_fill,
    priority,
    status
FROM open_items
WHERE status = 'open'
ORDER BY
    CASE priority WHEN 'high' THEN 1 WHEN 'medium' THEN 2 ELSE 3 END,
    item_id;

CREATE INDEX IF NOT EXISTS idx_ai_rules_enemy ON enemy_ai_rules(enemy_id, enabled);
CREATE INDEX IF NOT EXISTS idx_ai_rules_intent ON enemy_ai_rules(intent_id);
CREATE INDEX IF NOT EXISTS idx_intent_steps_intent ON enemy_intent_steps(intent_id, seq);
CREATE INDEX IF NOT EXISTS idx_open_items_status ON open_items(status, priority);
