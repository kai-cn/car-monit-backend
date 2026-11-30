# 大屏导出任务编排迁移

## 已迁移路由

- POST /manager/bigScreen/export/display：通过 car-monit-api 创建 ES PIT 展示字段导出任务。
- POST /manager/bigScreen/export/full：保留路由但默认拒绝；完整审批、数据范围冻结和权限重验尚未迁移。
- GET /manager/bigScreen/export/status/{taskId}：用户任务归属检查后代理 API 状态。
- POST /manager/bigScreen/export/{taskId}/retry：仅 failed/canceled/paused；重提任务会获得新 taskId。
- POST /manager/bigScreen/export/{taskId}/resume：API 不支持字节级续传，语义是按原条件重新提交。
- POST /manager/bigScreen/export/{taskId}/download-url：任务完成后签发 15 分钟 HMAC。
- GET /manager/bigScreen/export/download/{taskId}：必须通过 X-Export-Download-Token 请求头发送票据，后台校验签名/任务/用户，流式代理 API 文件。
- GET /manager/bigScreen/export/approvals、POST approve/reject：显式返回 503，审批工作流未迁移，绝不返回伪造的空审批列表或误报成功。

## 安全控制

- Redis 元数据键：cm:{env}:export:task_{taskId}，只保存小型元数据，不放导出文件、导出行或大响应体。
- 任务元数据保留 7 天，所有任务状态/重试/下载先校验 Redis owner；管理员可按授权 claim 访问他人任务。
- 非管理员提交必须带有与当前会话 ruoyi:org_code 完全匹配的 orgcode；当前登录会话没有该 claim 时 fail-closed。不能由用户提交任意 orgcode 来扩大范围。
- 导出提交每用户每小时 10 次，重试每小时 10 次，下载 URL/下载每分钟 6 次；Redis Lua 固定窗口，多实例共享计数。
- 下载令牌密钥由 EXPORT_DOWNLOAD_SECRET 提供，至少 32 UTF-8 字节；令牌只放请求头，不放 query string，默认 15 分钟。
- display 任务在 API 创建后必须先持久化任务 owner 元数据；若元数据持久化失败，返回错误并记录 critical，任务不会被 backend 开放下载，需要管理员核查上游孤儿任务。
- 重试必须重新校验当前用户组织/部门/租户；full 一律重新审批，不允许沿用历史审批。
- API 文件用 Response.RegisterForDispose 保持未缓冲 HTTP 响应生命周期，不整文件加载到内存。

## 明确未完成项

- full export approval list/approve/reject 尚未实现；路由返回 503，FullExportApprovalPolicy 仍为 DenyUnapprovedFullExportPolicy。
- 非管理员 orgCode 需要由实际 Java 登录会话/数据范围刷新器签发 ruoyi:org_code；当前没有 claim 时会拒绝提交。
- 尚未与真实 car-monit-api V3 导出任务、生产 Redis ACL/限流、浏览器下载和大文件断点/断连恢复做联调。
