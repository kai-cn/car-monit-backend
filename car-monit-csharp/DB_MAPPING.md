# 数据库映射（初稿）

## 平台冲突

迁移规范声明 openGauss 6.0；仓库 application-druid.yml 主数据源默认 JDBC URL 为 MySQL（127.0.0.1:3307/carmonitdb），driver 为 P6Spy wrapper；slave 默认禁用。CarInfo Mapper 还含 STR_TO_DATE、DATE_ADD。仓库配置可能只是旧开发环境，不代表真实生产拓扑。

## 已观察关系

| 表 | 查询用途 | C# |
|---|---|---|
| car_info | 车辆主档 | 待映射 |
| car_except_record | 车辆排除统计 | 待映射 |
| sys_user | 创建人名称关联 | 待映射 |
| sys_dept | 创建单位关联 | 待映射 |
| zdata_trail_tracks | 轨迹存在性过滤 | 待映射 |

CarInfo 查询包含 del_flag=0、排除记录统计、动态筛选条件、时间区间和 create_time desc/id 排序。尚未读取完整 DDL、索引、约束、字段精度和分区定义，故不生成臆测数据库 Entity/DDL。

不执行任何 schema/DML 操作。Provider 与 dialect 决策见 ADR-0002。
