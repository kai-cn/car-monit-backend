# SysPost 岗位管理迁移说明

## Java 基线

来源：
- Controller：\`ruoyi-admin/.../system/SysPostController.java\`
- Service：\`ruoyi-system/.../impl/SysPostServiceImpl.java\`
- Mapper：\`ruoyi-system/.../mapper/system/SysPostMapper.xml\`
- Entity：\`ruoyi-system/.../domain/SysPost.java\`

兼容行为：
- 路由根为 \`/system/post\`，保留 list、export、详情、POST、PUT、批量 DELETE 和 optionselect。
- 列表中 \`post_code\` / \`post_name\` 为包含匹配，\`status\` 为精确匹配。
- 名称和编码唯一性检查覆盖整个 \`sys_post\`，与 Java 的精确相等查询一致。
- 插入字段与更新时间使用数据库 \`sysdate()\`；不擅自将数据库时钟替换为应用服务器时钟。
- 删除前检查 \`sys_user_post\`；岗位仍被分配时拒绝删除。
- Excel 列严格按 Java \`@Excel\` 注解定义的五个字段输出：岗位序号、岗位编码、岗位名称、岗位排序、状态。

## C# 实现

- Domain：\`SysPost\`。
- Application：\`SysPostQuery\`、\`ISysPostRepository\`、\`ISysPostService\`。
- Infrastructure：参数化 \`SysPostSqlBuilder\`、ADO.NET \`SysPostRepository\`、\`SysPostService\`。
- API：\`SysPostController\`，保留 Java \`system:post:* \`权限标识。
- 批量删除在一个事务内锁定目标岗位、检查用户关联并一次性删除，任一岗位仍被引用时回滚整个批次。

## 自动化验证

\`SysPostMigrationTests\` 验证包含/精确筛选语义、SQL 参数化和空查询行为。

## 待完成的生产验收

- 在隔离 MySQL 上运行列表、唯一性并发、岗位分配与批量删除事务测试。
- 用 Java 实际 XLSX 样本与 C# 输出比较列顺序、单元格类型、状态转换和文件名。
- 验证真实 \`sys_user_post\` 索引/外键及并发用户岗位分配；当前锁保护需要以实际 schema 和隔离级别进行集成确认。
- 将岗位服务接入后续 SysUser 用户维护切片，完成用户新增/编辑时的岗位关联替换。
