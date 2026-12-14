-- =============================================================================
-- T-11 e2e：MySQL 源库种子数据（carmonitdb）
--
-- 设计原则：**期望值可以手算**。每一行都对应 dws_* 里的一个确定结果，
-- 断言写在 run-e2e.sh 里，不靠"看起来差不多"。
--
-- 时间一律按 Asia/Shanghai 写死（容器已设 TZ=Asia/Shanghai、time_zone=+08:00），
-- 避免"日期差一天"这种最容易被忽略的错。
-- =============================================================================

SET NAMES utf8mb4;
SET SESSION cte_max_recursion_depth = 1000000;

DROP TABLE IF EXISTS car_except_record;
DROP TABLE IF EXISTS car_confim_free;
DROP TABLE IF EXISTS car_aduit_free;
DROP TABLE IF EXISTS car_warning_info;
DROP TABLE IF EXISTS car_info;
DROP TABLE IF EXISTS sys_dict_type;
DROP TABLE IF EXISTS sys_dict_data;

-- -----------------------------------------------------------------------------
-- 逃费记录
-- -----------------------------------------------------------------------------
CREATE TABLE car_except_record (
    id           bigint       NOT NULL AUTO_INCREMENT PRIMARY KEY,
    create_time  datetime     NOT NULL,
    eps_id       bigint,
    escaped_type varchar(32),
    dif_amount   decimal(18, 2),
    car_no       varchar(32),
    del_flag     char(1)      NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO car_except_record (create_time, eps_id, escaped_type, dif_amount, car_no, del_flag) VALUES
  ('2026-12-12 09:00:00', 1001, 'A', 10.00, '京A00001', '0'),
  ('2026-12-12 10:00:00', 1001, 'A', 10.00, '京A00002', '0'),
  ('2026-12-12 11:00:00', 1001, 'A', 10.00, '京A00001', '0'),  -- 同一辆车，car_cnt 去重后仍是 2
  ('2026-12-12 12:00:00', 1001, 'B',  5.00, '京A00003', '0'),
  ('2026-12-13 09:00:00', 1002, 'A',  7.50, '京B00001', '0'),
  ('2026-12-13 10:00:00', 1002, 'A',  7.50, '京B00002', '0'),
  ('2026-12-13 11:00:00', 1002, 'A', 99.00, '京B00009', '1'); -- 已删除，必须不计入

-- 批量行：只为把聚合作业拖到"能被并发撞上"的时长（约 1 s），
-- 单独一个 org（9999），不影响上面手算得出的断言。
INSERT INTO car_except_record (create_time, eps_id, escaped_type, dif_amount, car_no, del_flag)
WITH RECURSIVE seq(n) AS (
    SELECT 1 UNION ALL SELECT n + 1 FROM seq WHERE n < 200000
)
SELECT TIMESTAMP('2026-12-12 00:00:00') + INTERVAL (n % 172800) SECOND,
       9999, 'BULK', 1.00, CONCAT('BULK', n), '0'
FROM seq;

-- -----------------------------------------------------------------------------
-- 堵漏增收（确认 + 审核两张表 UNION ALL）
-- -----------------------------------------------------------------------------
CREATE TABLE car_confim_free (
    id            bigint         NOT NULL AUTO_INCREMENT PRIMARY KEY,
    create_time   datetime       NOT NULL,
    org_id        varchar(32),
    org_name      varchar(100),
    amount        decimal(18, 2),
    aduit_amount  decimal(18, 2),
    car_no        varchar(32),
    status        char(1)        NOT NULL DEFAULT '0',
    del_flag      char(1)        NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO car_confim_free (create_time, org_id, org_name, amount, aduit_amount, car_no, status, del_flag) VALUES
  ('2026-12-12 09:00:00', '1001', 'Org1001', 100.00, 20.00, '京P00001', '0', '0'), -- 计 120
  ('2026-12-12 10:00:00', '1001', 'Org1001',  50.00,  0.00, '京P00002', '0', '0'), -- 计 50
  ('2026-12-12 11:00:00', '1001', 'Org1001', 999.00,  0.00, '京P00009', '1', '0'), -- 未确认，排除
  ('2026-12-13 09:00:00', '1002', 'Org1002',  40.00,  0.00, '京Q00001', '0', '0');

CREATE TABLE car_aduit_free (
    id           bigint         NOT NULL AUTO_INCREMENT PRIMARY KEY,
    create_time  datetime       NOT NULL,
    org_id       varchar(32),
    org_name     varchar(100),
    amount       decimal(18, 2),
    car_no       varchar(32),
    status       char(1)        NOT NULL DEFAULT '0',
    del_flag     char(1)        NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO car_aduit_free (create_time, org_id, org_name, amount, car_no, status, del_flag) VALUES
  ('2026-12-12 12:00:00', '1001', 'Org1001', 30.00, '京P00003', '0', '0'); -- 计 30

-- -----------------------------------------------------------------------------
-- 路段预警（日聚合 + CDC 两个作业共用）
-- -----------------------------------------------------------------------------
CREATE TABLE car_warning_info (
    id          bigint   NOT NULL AUTO_INCREMENT PRIMARY KEY,
    update_time datetime   NOT NULL,
    gantry_time datetime,
    car_id      bigint,
    road_code   varchar(32),
    section_code varchar(32),
    del_flag    char(1)  NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO car_warning_info (id, update_time, gantry_time, car_id, road_code, section_code, del_flag) VALUES
  (1, '2026-12-12 08:05:00', '2026-12-12 08:00:00', 1, 'R1', 'S1', '0'),
  (2, '2026-12-12 09:05:00', '2026-12-12 09:00:00', 1, 'R1', 'S1', '0'),
  (3, '2026-12-12 10:05:00', '2026-12-12 10:00:00', 2, 'R1', 'S2', '0'),
  (4, '2026-12-13 08:05:00', '2026-12-13 08:00:00', 1, 'R2', 'S3', '0'),
  (5, '2026-12-13 09:05:00', '2026-12-13 09:00:00', 2, 'R2', 'S3', '0'),
  (6, '2026-12-13 10:05:00', '2026-12-13 10:00:00', 1, 'R2', 'S3', '0'),
  (7, '2026-12-13 11:05:00', '2026-12-13 11:00:00', 1, 'R2', 'S4', '1'),
  -- CDC 用：update_time 集中在"当前"附近，便于用 lookback 窗口覆盖
  (101, '2026-12-14 18:00:00', '2026-12-14 17:59:00', 1, 'R9', 'S9', '0'),
  (102, '2026-12-14 18:01:00', '2026-12-14 18:00:00', 2, 'R9', 'S9', '1'),  -- 删除事件
  (103, '2026-12-14 18:02:00', '2026-12-14 18:01:00', 1, 'R9', 'S9', '0');

CREATE TABLE car_info (
    id             bigint        NOT NULL AUTO_INCREMENT PRIMARY KEY,
    plate_color    smallint,
    escaped_type   varchar(32),
    escaped_amount decimal(18, 2),
    del_flag       char(1)       NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO car_info (id, plate_color, escaped_type, escaped_amount, del_flag) VALUES
  (1, 0, 'A', 10.00, '0'),
  (2, 1, 'B',  5.00, '0');

-- -----------------------------------------------------------------------------
-- 字典（单一事实源）
-- -----------------------------------------------------------------------------
CREATE TABLE sys_dict_type (
    dict_type varchar(64) NOT NULL PRIMARY KEY,
    status    char(1)     NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO sys_dict_type (dict_type, status) VALUES ('plate_color', '0');

CREATE TABLE sys_dict_data (
    dict_code  bigint      NOT NULL AUTO_INCREMENT PRIMARY KEY,
    dict_value varchar(64) NOT NULL,
    dict_label varchar(64) NOT NULL,
    dict_sort  int         NOT NULL DEFAULT 0,
    dict_type  varchar(64) NOT NULL,
    status     char(1)     NOT NULL DEFAULT '0'
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4;

INSERT INTO sys_dict_data (dict_value, dict_label, dict_sort, dict_type, status) VALUES
  ('0', '蓝色',        1, 'plate_color', '0'),
  ('1', '黄色',        2, 'plate_color', '0'),
  ('5', '绿色',        3, 'plate_color', '0'),
  ('6', '白色',        4, 'plate_color', '0'),
  ('9', '其他',        5, 'plate_color', '0'),
  ('7', '临时',        6, 'plate_color', '1');  -- status=1，必须被过滤
