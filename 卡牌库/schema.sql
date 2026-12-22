-- ============================================================
-- Unfreeze the Eternity — 行动（卡牌）库结构 v0.2
-- 日期：2026-12-18
-- 引擎侧基准：Packages/com.unfreeze.eternity.battle/Runtime/Core/ActionDefinition.cs
-- 规则基准：AI交流区 主控_决策记录.md / 00_项目基本设定总览_v0.2.md /
--           战斗会话_规则口径确认_v0.1_20261218.md（均为最新版）
-- 说明：
--   * 本结构可在 SQLite 3 中执行，用于创建空库或复用为其他测试库。
--   * 枚举取值统一见 lookup_values 表。
--   * source 字段取值：card_text=卡面原文；rule=规则/实现口径；inferred=推补；pending=待补。
--   * 行动与效果分离：actions 存一张行动的静态定义，action_effects 按 seq 存有序效果。
--   * v0.2：action_id 为 5 位数字文本（CC=角色/牌库号，NNN=牌序号）；name 拆为
--           name_zh/name_en；新增 rarity。
-- ============================================================

PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS schema_meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

-- 复用的六边形范围模板（对应地图包 RegionDefinition 的轻量描述；实际资产可由 area_template_id 引用）
CREATE TABLE IF NOT EXISTS area_templates (
    template_id     TEXT PRIMARY KEY,
    name            TEXT NOT NULL,
    shape           TEXT NOT NULL DEFAULT 'disk'
                    CHECK (shape IN ('disk', 'custom')),
    radius          INTEGER NULL,
    obstacle_filter TEXT NOT NULL DEFAULT 'attack_range'
                    CHECK (obstacle_filter IN ('none', 'attack_range', 'line_of_sight')),
    description     TEXT NOT NULL,
    source          TEXT NOT NULL
                    CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes           TEXT NULL
);

-- 一张行动的主表（与 ActionDefinition 对齐，并增加内容管理所需字段）
CREATE TABLE IF NOT EXISTS actions (
    -- 5-digit text ID: first 2 digits = character/library number (01), last 3 = card number.
    action_id       TEXT PRIMARY KEY
                    CHECK (length(action_id) = 5 AND action_id GLOB '[0-9][0-9][0-9][0-9][0-9]'),
    name_zh         TEXT NOT NULL UNIQUE,
    name_en         TEXT NOT NULL UNIQUE,
    rarity          TEXT NOT NULL DEFAULT 'common',
    source_line     INTEGER NULL,
    category        TEXT NOT NULL
                    CHECK (category IN ('attack', 'insight', 'equipment', 'status', 'quest', 'story', 'special', 'assist')),
    category_source TEXT NOT NULL
                    CHECK (category_source IN ('card_text', 'rule', 'inferred', 'pending')),
    cost_kind       TEXT NOT NULL
                    CHECK (cost_kind IN ('fixed', 'x')),
    base_cost       REAL NULL,
    target_mode     TEXT NOT NULL
                    CHECK (target_mode IN ('self', 'single_enemy', 'cell')),
    target_mode_source TEXT NOT NULL
                    CHECK (target_mode_source IN ('card_text', 'rule', 'inferred', 'pending')),
    range           INTEGER NULL,
    range_formula   TEXT NULL,
    range_source    TEXT NOT NULL
                    CHECK (range_source IN ('card_text', 'rule', 'inferred', 'pending')),
    area_template_id TEXT NULL REFERENCES area_templates(template_id),
    area_center     TEXT NULL
                    CHECK (area_center IS NULL OR area_center IN ('target_cell', 'target_unit', 'actor', 'triggering_enemy')),
    area_source     TEXT NOT NULL
                    CHECK (area_source IN ('card_text', 'rule', 'inferred', 'pending')),
    exhaust         INTEGER NOT NULL DEFAULT 0 CHECK (exhaust IN (0, 1)),
    movement_traits TEXT NOT NULL DEFAULT '',
    play_restriction TEXT NULL,
    play_restriction_source TEXT NULL
                    CHECK (play_restriction_source IS NULL OR play_restriction_source IN ('card_text', 'rule', 'inferred', 'pending')),
    description     TEXT NOT NULL,
    source_text     TEXT NOT NULL,
    review_status   TEXT NOT NULL
                    CHECK (review_status IN ('complete', 'inferred', 'pending')),
    review_note     TEXT NULL,
    library_scope   TEXT NOT NULL DEFAULT 'unassigned'
                    CHECK (library_scope IN ('exclusive', 'shared', 'unassigned')),
    owner_hero      TEXT NULL,
    notes           TEXT NULL,
    CHECK ((cost_kind = 'fixed' AND base_cost IS NOT NULL) OR (cost_kind = 'x' AND base_cost IS NULL)),
    CHECK (range IS NOT NULL OR range_formula IS NOT NULL)
);

CREATE TABLE IF NOT EXISTS keywords (
    keyword_id   TEXT PRIMARY KEY,
    name_zh      TEXT NOT NULL,
    keyword_type TEXT NOT NULL
                 CHECK (keyword_type IN ('keyword', 'token', 'archetype', 'effect', 'movement')),
    description  TEXT NOT NULL,
    source       TEXT NOT NULL
                 CHECK (source IN ('card_text', 'rule', 'inferred', 'pending'))
);

CREATE TABLE IF NOT EXISTS action_keywords (
    action_id  TEXT NOT NULL REFERENCES actions(action_id) ON DELETE CASCADE,
    keyword_id TEXT NOT NULL REFERENCES keywords(keyword_id),
    PRIMARY KEY (action_id, keyword_id)
);

CREATE TABLE IF NOT EXISTS status_definitions (
    status_id            TEXT PRIMARY KEY,
    name                 TEXT NOT NULL,
    kind                 TEXT NOT NULL
                         CHECK (kind IN ('debuff', 'buff', 'mark', 'marker', 'control')),
    default_duration_rounds INTEGER NULL,
    stackable            INTEGER NOT NULL DEFAULT 0 CHECK (stackable IN (0, 1)),
    description          TEXT NOT NULL,
    rules_json           TEXT NULL,
    source_action_id     TEXT NULL REFERENCES actions(action_id),
    source               TEXT NOT NULL
                         CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes                TEXT NULL
);

-- 行动的有序效果列表；复杂效果用 params_json 扩展
CREATE TABLE IF NOT EXISTS action_effects (
    effect_id           INTEGER PRIMARY KEY AUTOINCREMENT,
    action_id           TEXT NOT NULL REFERENCES actions(action_id) ON DELETE CASCADE,
    seq                 INTEGER NOT NULL,
    timing              TEXT NOT NULL DEFAULT 'resolve'
                        CHECK (timing IN ('resolve', 'trigger', 'on_kill', 'on_no_kill')),
    trigger_event       TEXT NULL,
    effect_type         TEXT NOT NULL,
    target              TEXT NULL,
    damage_type         TEXT NULL
                        CHECK (damage_type IS NULL OR damage_type IN ('normal', 'emp')),
    amount_formula      TEXT NULL,
    duration_kind       TEXT NULL
                        CHECK (duration_kind IS NULL OR duration_kind IN ('instant', 'turn', 'rounds', 'battle', 'permanent')),
    duration_rounds     INTEGER NULL,
    status_id           TEXT NULL REFERENCES status_definitions(status_id),
    generated_action_id TEXT NULL REFERENCES actions(action_id),
    condition           TEXT NULL,
    params_json         TEXT NULL,
    source              TEXT NOT NULL
                        CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes               TEXT NULL,
    UNIQUE (action_id, seq)
);

-- 逆构派生等变体的记录（如 裁风·逆构）
CREATE TABLE IF NOT EXISTS action_variants (
    variant_id       TEXT PRIMARY KEY,
    base_action_id   TEXT NOT NULL REFERENCES actions(action_id),
    name             TEXT NOT NULL,
    suffix_tag       TEXT NOT NULL,
    cost_kind        TEXT NOT NULL CHECK (cost_kind IN ('fixed', 'x')),
    base_cost        REAL NULL,
    target_mode      TEXT NOT NULL CHECK (target_mode IN ('self', 'single_enemy', 'cell')),
    range_formula    TEXT NULL,
    area_template_id TEXT NULL REFERENCES area_templates(template_id),
    area_center      TEXT NULL,
    effect_summary   TEXT NOT NULL,
    source_text      TEXT NOT NULL,
    source_line      INTEGER NULL,
    source           TEXT NOT NULL
                     CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes            TEXT NULL
);

-- 全局数值/常量（从卡牌文本与规则中抽取）
CREATE TABLE IF NOT EXISTS battle_constants (
    constant_id TEXT PRIMARY KEY,
    name        TEXT NOT NULL,
    value       TEXT NOT NULL,
    unit        TEXT NULL,
    source      TEXT NOT NULL
                CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes       TEXT NULL
);

-- 与行动数据相关的规则口径说明
CREATE TABLE IF NOT EXISTS mechanics (
    mechanic_id TEXT PRIMARY KEY,
    name        TEXT NOT NULL,
    summary     TEXT NOT NULL,
    details     TEXT NOT NULL,
    source      TEXT NOT NULL
                CHECK (source IN ('card_text', 'rule', 'inferred', 'pending')),
    notes       TEXT NULL
);

-- 需要主创/设计确认或补齐的事项，连同补齐方法
CREATE TABLE IF NOT EXISTS open_items (
    item_id       INTEGER PRIMARY KEY AUTOINCREMENT,
    target_type   TEXT NOT NULL
                  CHECK (target_type IN ('action', 'status', 'variant', 'global', 'area_template')),
    target_id     TEXT NULL,
    field_name    TEXT NULL,
    issue         TEXT NOT NULL,
    current_value TEXT NULL,
    how_to_fill   TEXT NOT NULL,
    priority      TEXT NOT NULL CHECK (priority IN ('high', 'medium', 'low')),
    status        TEXT NOT NULL DEFAULT 'open' CHECK (status IN ('open', 'resolved'))
);

CREATE TABLE IF NOT EXISTS lookup_values (
    domain      TEXT NOT NULL,
    code        TEXT NOT NULL,
    label_zh    TEXT NOT NULL,
    description TEXT NULL,
    PRIMARY KEY (domain, code)
);

-- ---------- 视图 ----------

CREATE VIEW IF NOT EXISTS v_actions_overview AS
SELECT
    a.action_id,
    a.name_zh,
    a.name_en,
    a.rarity,
    (SELECT label_zh FROM lookup_values WHERE domain = 'rarity' AND code = a.rarity) AS rarity_zh,
    a.source_line,
    a.category,
    (SELECT label_zh FROM lookup_values WHERE domain = 'action_category' AND code = a.category) AS category_zh,
    a.cost_kind,
    CASE
        WHEN a.cost_kind = 'x' THEN 'X'
        ELSE printf('%.15g', a.base_cost)
    END AS cost_display,
    a.base_cost,
    a.target_mode,
    (SELECT label_zh FROM lookup_values WHERE domain = 'target_mode' AND code = a.target_mode) AS target_mode_zh,
    a.range,
    a.range_formula,
    a.range_source,
    a.area_template_id,
    t.name AS area_template_name,
    t.radius AS area_radius,
    t.obstacle_filter,
    a.area_center,
    a.area_source,
    a.exhaust,
    a.movement_traits,
    a.play_restriction,
    a.review_status,
    a.review_note,
    a.library_scope,
    a.owner_hero,
    a.description,
    a.notes
FROM actions a
LEFT JOIN area_templates t ON t.template_id = a.area_template_id;

CREATE VIEW IF NOT EXISTS v_action_effects AS
SELECT
    e.action_id,
    a.name_zh AS action_name_zh,
    a.name_en AS action_name_en,
    e.seq,
    e.timing,
    e.trigger_event,
    e.effect_type,
    e.target,
    e.damage_type,
    e.amount_formula,
    e.duration_kind,
    e.duration_rounds,
    e.status_id,
    s.name AS status_name,
    e.generated_action_id,
    g.name_zh AS generated_action_name_zh,
    g.name_en AS generated_action_name_en,
    e.condition,
    e.params_json,
    e.source,
    e.notes
FROM action_effects e
JOIN actions a ON a.action_id = e.action_id
LEFT JOIN status_definitions s ON s.status_id = e.status_id
LEFT JOIN actions g ON g.action_id = e.generated_action_id
ORDER BY e.action_id, e.seq;

CREATE VIEW IF NOT EXISTS v_action_keywords AS
SELECT
    ak.action_id,
    a.name_zh AS action_name_zh,
    a.name_en AS action_name_en,
    ak.keyword_id,
    k.name_zh AS keyword_name_zh,
    k.keyword_type
FROM action_keywords ak
JOIN actions a ON a.action_id = ak.action_id
JOIN keywords k ON k.keyword_id = ak.keyword_id
ORDER BY ak.action_id, ak.keyword_id;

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

CREATE INDEX IF NOT EXISTS idx_actions_category ON actions(category);
CREATE INDEX IF NOT EXISTS idx_actions_rarity ON actions(rarity);
CREATE INDEX IF NOT EXISTS idx_actions_review ON actions(review_status);
CREATE INDEX IF NOT EXISTS idx_action_effects_action ON action_effects(action_id, seq);
CREATE INDEX IF NOT EXISTS idx_action_keywords_keyword ON action_keywords(keyword_id);
CREATE INDEX IF NOT EXISTS idx_open_items_status ON open_items(status, priority);
