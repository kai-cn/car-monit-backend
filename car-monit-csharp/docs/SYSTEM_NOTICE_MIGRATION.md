# SysNotice 通知公告迁移说明

## Java 基线

- Controller：`ruoyi-admin/.../system/SysNoticeController.java`
- Service：`ruoyi-system/.../impl/SysNoticeServiceImpl.java`
- Mapper：`ruoyi-system/.../mapper/system/SysNoticeMapper.xml`
- Entity：`ruoyi-system/.../domain/SysNotice.java`

## 已迁移接口和鉴权

| Java 路由 | C# 路由 | 鉴权 |
|---|---|---|
| GET /system/notice/list | GET /system/notice/list | 登录 |
| GET /system/notice/listquery | GET /system/notice/listquery | 登录 |
| GET /system/notice/{noticeId} | GET /system/notice/{noticeId} | 登录 |
| GET /system/notice/view/{noticeId} | GET /system/notice/view/{noticeId} | 匿名白名单 |
| POST /system/notice | POST /system/notice | system:notice:add |
| PUT /system/notice | PUT /system/notice | system:notice:edit |
| DELETE /system/notice/{noticeIds} | DELETE /system/notice/{noticeIds} | system:notice:remove |

## Java 语义保留

- `listquery` 强制 `status=0`；管理列表原本无方法级权限注解，仍要求认证但不额外要求 menu permission。
- 只有 `/view/{noticeId}` 使用 AllowAnonymous；与 Java SecurityConfig 显式匿名白名单一致。
- 新增时后端强制 `notice_type=1`、`create_by=current userId`、`tenant_id=current session tenantId`；不接收请求体伪造上述字段。
- 租户过滤按 Mapper 行为同时匹配 `tenant_id=@tenantId` 和公共租户 `tenant_id=100`。
- title/bussName 使用 LIKE 包含查找；type/createBy/status/bussId/content 使用精确查找。
- `AddDeliveryTimeAbnormalAsync` 保留内容匹配去重路径，不新建 Java 中不存在的 HTTP 路由。
- 删除是物理删除，与原 MyBatis `DELETE FROM sys_notice` 一致。

## 待生产验收

- 在隔离 MySQL 验证 notice_content 长文本/富文本 CAST 的读写和字符集。
- 验证租户普通公告与公共租户 100 公告在真实数据中的可见性。
- 与前端确认匿名 view 路由在反向代理和缓存层没有被扩大为匿名通配路由。
- 对 AddDeliveryTimeAbnormal 并发重复插入评估是否需要已批准的唯一约束；当前保持 Java 查询后插入语义，不声称具备并发幂等。
