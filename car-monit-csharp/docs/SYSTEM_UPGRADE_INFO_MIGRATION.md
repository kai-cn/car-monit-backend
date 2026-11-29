# SysUpgradeInfo 系统升级记录迁移说明

## Java 基线

- Controller：ruoyi-admin/.../system/SysUpgradeInfoController.java
- Service：ruoyi-system/.../impl/SysUpgradeInfoServiceImpl.java
- Mapper：ruoyi-system/.../mapper/system/SysUpgradeInfoMapper.xml
- Entity：ruoyi-system/.../domain/SysUpgradeInfo.java，继承 BaseUuidEntity，主键为 UUID 字符串。

## 已迁移接口

| Java 路由 | C# 路由 | 行为 |
|---|---|---|
| GET /system/upgradeInfo/list | 同路径 | 当前租户有效记录分页 |
| GET /system/upgradeInfo/newest | 同路径 | 最新标记版本，按 update_time DESC |
| GET /system/upgradeInfo/export | 同路径 | 当前租户 XLSX |
| GET /system/upgradeInfo/{id} | 同路径 | 当前租户记录详情 |
| POST /system/upgradeInfo | 同路径 | 新增，服务端生成 UUID/审计/租户字段 |
| PUT /system/upgradeInfo | 同路径 | 更新本租户已有记录 |
| DELETE /system/upgradeInfo/{ids} | 同路径 | 当前租户范围内软删除，del_flag=1 |

## 兼容/安全规则

- 列表条件 id/ver/info/backCol1/epsId/tenantId/createBy 均保持 Java Mapper 精确相等条件，并固定 del_flag='0'、按 create_time DESC,id 排序。
- Controller 对列表的 tenantId 使用当前会话覆盖；新增记录的 userId、epsId、tenantId 由 JWT/Redis LoginUser claim 注入。
- 修改不允许更新租户/创建审计/删除标记列；只更新版本、说明、back_col1，并将 update_by/time 设为当前操作者/数据库时间。
- 详情与删除使用 id + 当前 tenantId，防止跨租户访问或删除 UUID 记录。
- Java newest Mapper 明确没有 tenant 过滤，并以 back_col1=1、del_flag='0'、update_time DESC LIMIT 1 选择全局最新标记版本；C# 保留此行为。

## 待验收

- 需对照目标 MySQL 的 sys_upgrade_info DDL 确认 info/back_col1 列类型和容量。
- Java ExcelUtil 对该实体没有显式 @Excel 列声明；C# XLSX 使用明确定义的核心字段，需与前端实际导出样本比对。
- newest 的全局标记行为可能跨租户；若未来需要改成按租户最新，需单独 ADR/业务批准，不隐式更改。
- 真实 MySQL UUID、tenant claim、XLSX 和跨租户拒绝用例仍待隔离环境验收。
