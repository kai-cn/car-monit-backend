# API 兼容性登记

兼容级别：C0 完全兼容；C1 语义兼容；C2 经批准差异；C3 未兼容/未验证。所有尚无差分证据的 API 均按 C3 管理。

## CarInfo

| HTTP | 路径 | Java 权限线索 | C# |
|---|---|---|---|
| GET | /manager/carinfo/list | manager:carinfo:list | C3 未实现 |
| GET | /manager/carinfo/listAll | 需核查全局 Security | C3 未实现 |
| GET | /manager/carinfo/export | manager:carinfo:export | C3 未实现 |
| GET | /manager/carinfo/{id} | 需核查全局 Security | C3 未实现 |
| POST | /manager/carinfo | 需核查全局 Security | C3 未实现 |
| PUT | /manager/carinfo | manager:carinfo:edit | C3 未实现 |
| DELETE | /manager/carinfo/{ids} | manager:carinfo:remove | C3 未实现 |
| POST | /manager/carinfo/import | 文件与权限规则待采样 | C3 未实现 |

## 其他已抽样 Controller

- `/manager/suspicious`：list/listCarNo/listFileCarNo/listAll/listHistory、详情、导出、check、syncSuspiciousCarTask 等。
- `/manager/cartrackinfo`：list/listByCarId/listByCarByTime/changeTrailInfo/carSnapShot/export/详情与 CRUD。
- `/manager/carwarning`：list/export/详情与 CRUD。

上述 endpoint 仅为路由扫描摘录，不是全部 OpenAPI 路由。请求参数、校验、状态码、响应头、错误结构、分页边界、幂等、鉴权和副作用没有运行时证据。

响应 contract 初始目标：AjaxResult 为 code/msg，data 非 null 时才出现；TableDataInfo 为 total/rows/code/msg。必须对照真实 Jackson/Fastjson/Spring MVC 样本验证 camelCase、null、日期、decimal、枚举和分页行为。
