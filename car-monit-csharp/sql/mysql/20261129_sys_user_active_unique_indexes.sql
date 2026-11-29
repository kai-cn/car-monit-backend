/*
 * @description 为 RuoYi sys_user 增加仅对未删除用户生效的账号、手机号和邮箱唯一索引。
 * @author GPT-6
 * @date 2026-11-29 20:55:00
 * @usage 先执行下方三条重复数据预检并人工处理结果；确认无重复后，再执行末尾 ALTER TABLE。此脚本不会自动修复或删除用户数据。
 *
 * 并行迁移原因：
 * Java SysUserService 与 C# SysUserService 都执行“先查再写”唯一性校验；
 * 基线 schema 仅为 sys_user.user_id 建立主键，没有业务唯一键，无法阻止并发请求竞态。
 *
 * 兼容语义：
 * del_flag='0' 的有效用户必须唯一；已删除用户可保留历史重复值。
 * 空手机号和空邮箱不参与唯一性约束，与 Java Controller 仅检查非空值一致。
 */

-- 1. 预检：以下查询必须返回空结果；有结果时应先评估并人工修复，不要直接执行 ALTER。
SELECT user_name, COUNT(*) AS duplicate_count
FROM sys_user
WHERE del_flag = '0'
GROUP BY user_name
HAVING COUNT(*) > 1;

SELECT phonenumber, COUNT(*) AS duplicate_count
FROM sys_user
WHERE del_flag = '0'
  AND phonenumber IS NOT NULL
  AND phonenumber <> ''
GROUP BY phonenumber
HAVING COUNT(*) > 1;

SELECT email, COUNT(*) AS duplicate_count
FROM sys_user
WHERE del_flag = '0'
  AND email IS NOT NULL
  AND email <> ''
GROUP BY email
HAVING COUNT(*) > 1;

-- 2. 仅在预检无重复、维护窗口批准后执行。
--    MySQL UNIQUE 索引允许多个 NULL，因此逻辑删除行与空手机号/邮箱不冲突。
ALTER TABLE sys_user
    ADD COLUMN active_user_name VARCHAR(50)
        CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci
        GENERATED ALWAYS AS (
            CASE WHEN del_flag = '0' THEN user_name ELSE NULL END
        ) STORED,
    ADD COLUMN active_phonenumber VARCHAR(50)
        CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci
        GENERATED ALWAYS AS (
            CASE
                WHEN del_flag = '0' AND phonenumber IS NOT NULL AND phonenumber <> ''
                THEN phonenumber ELSE NULL
            END
        ) STORED,
    ADD COLUMN active_email VARCHAR(50)
        CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci
        GENERATED ALWAYS AS (
            CASE
                WHEN del_flag = '0' AND email IS NOT NULL AND email <> ''
                THEN email ELSE NULL
            END
        ) STORED,
    ADD UNIQUE KEY uk_sys_user_active_user_name (active_user_name),
    ADD UNIQUE KEY uk_sys_user_active_phonenumber (active_phonenumber),
    ADD UNIQUE KEY uk_sys_user_active_email (active_email);
