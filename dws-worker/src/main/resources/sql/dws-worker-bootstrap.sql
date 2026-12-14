-- =============================================================================
-- dws-worker 目标库对象（幂等）
--
-- 用法：
--   sed 's/__SCHEMA__/jl_data01/g' dws-worker-bootstrap.sql | psql -v ON_ERROR_STOP=1
--
-- 为什么用 __SCHEMA__ 占位而不是 psql 变量：
--   `CREATE TABLE :schema.x` 在 psql 里不会替换标识符（要写 :"schema"），
--   而 `:"schema"` 在 heredoc/管道里极易被 shell 吃掉引号。显式 sed 替换
--   只有一个失败模式——忘了替换——而它会在第一行报 "syntax error at __SCHEMA__"。
--
-- 生产环境这些表多数已存在（004/007 脚本建过），本文件只补 worker 自己需要的
-- 两张表（锁表、字典表），其余用 IF NOT EXISTS 保证可重复执行。
-- =============================================================================

CREATE SCHEMA IF NOT EXISTS __SCHEMA__;

-- -----------------------------------------------------------------------------
-- 1. 单写入者锁：每个作业一行，靠 UPDATE 的受影响行数决出唯一执行者
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS __SCHEMA__.dws_worker_lock (
    lock_key    varchar(64)  NOT NULL PRIMARY KEY,
    owner       varchar(128) NOT NULL,
    -- 必须是 timestamptz：这两列要和 now()（timestamptz）比较。
    -- 用 timestamp 时比较会按**会话时区**解释列值——pgjdbc 默认把会话时区设成
    -- JVM 默认时区（+08），于是 UTC 写入的 expires_at 会被读成"8 小时前已过期"，
    -- 别人的锁形同虚设（e2e 静态锁用例抓到）。
    acquired_at timestamptz  NOT NULL,
    expires_at  timestamptz  NOT NULL
);

COMMENT ON TABLE __SCHEMA__.dws_worker_lock IS
    'dws-worker 单写入者 fencing：owner 持有期间其他副本不得写同一作业';

-- -----------------------------------------------------------------------------
-- 2. 车牌颜色字典（由 dws-worker 从 MySQL 同步，API 只读）
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS __SCHEMA__.dim_plate_color (
    code       integer     NOT NULL PRIMARY KEY,
    name       varchar(64) NOT NULL,
    sort       integer,
    dict_type  varchar(64) NOT NULL,
    synced_at  timestamp   NOT NULL
);

COMMENT ON TABLE __SCHEMA__.dim_plate_color IS
    '车牌颜色字典快照：单一事实源仍是 MySQL sys_dict_*，本表是给 API 读的只读副本';

-- -----------------------------------------------------------------------------
-- 3. DWS 三张汇总表（与 007_dws_tables.sql 一致，便于 e2e 独立起库）
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS __SCHEMA__.dws_escape_daily (
    stat_date    date          NOT NULL,
    org_id       varchar(32)   NOT NULL,
    escaped_type varchar(32)   NOT NULL,
    cnt          bigint        NOT NULL DEFAULT 0,
    amount       numeric(18,2) NOT NULL DEFAULT 0,
    car_cnt      bigint        NOT NULL DEFAULT 0,
    PRIMARY KEY (stat_date, org_id, escaped_type)
);

CREATE TABLE IF NOT EXISTS __SCHEMA__.dws_income_daily (
    stat_date   date          NOT NULL,
    org_id      varchar(32)   NOT NULL,
    org_name    varchar(100),
    query_type  varchar(8)    NOT NULL,
    amount      numeric(18,2) NOT NULL DEFAULT 0,
    car_cnt     bigint        NOT NULL DEFAULT 0,
    PRIMARY KEY (stat_date, org_id, query_type)
);

CREATE TABLE IF NOT EXISTS __SCHEMA__.dws_warning_section_daily (
    stat_date    date        NOT NULL,
    road_code    varchar(32) NOT NULL,
    section_code varchar(32) NOT NULL,
    warning_cnt  bigint      NOT NULL DEFAULT 0,
    PRIMARY KEY (stat_date, road_code, section_code)
);

-- -----------------------------------------------------------------------------
-- 4. Outbox / 位点（与 004_sync_tables.sql 一致）
-- -----------------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS __SCHEMA__.search_sync_outbox (
    id             bigserial    PRIMARY KEY,
    event_id       varchar(64)  NOT NULL,
    table_name     varchar(64)  NOT NULL,
    pk             varchar(100) NOT NULL,
    op             varchar(8)   NOT NULL,
    event_time     timestamp(6) NOT NULL,
    payload        text,
    schema_version int          NOT NULL DEFAULT 1,
    status         varchar(16)  NOT NULL DEFAULT 'PENDING',
    retry_count    int          NOT NULL DEFAULT 0,
    last_error     varchar(500),
    created_at     timestamp(6) NOT NULL DEFAULT now(),
    sent_at        timestamp(6)
);

CREATE TABLE IF NOT EXISTS __SCHEMA__.search_sync_checkpoint (
    table_name      varchar(64) PRIMARY KEY,
    last_event_id   varchar(64),
    last_event_time timestamp(6),
    updated_at      timestamp(6) NOT NULL DEFAULT now()
);
