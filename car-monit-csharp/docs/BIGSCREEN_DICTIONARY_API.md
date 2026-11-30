# BigScreen 字典与设备列表 API 迁移

## backend 路由
- GET /manager/bigScreen/sectionList：路线/路段列表，首项为 all。
- GET /manager/bigScreen/tollGantryFwqList?type=1|2|3&sectionCodeList=...：收费站、门架、服务区。
- GET /manager/bigScreen/orgList：当前用户组织范围；非全局管理员必须有服务端签发的 ruoyi:org_code claim。
- GET /manager/bigScreen/carVoList：从 Java Redis car_list 读取当前 status=1 重点车辆快照。

## API 路由配置要求
这些维表路径通过 BigScreenDictionaryApi 配置，不在 C# 中硬编码猜测 URL：
- SectionListPath
- TollListPath
- GantryListPath
- ServiceAreaListPath
- OrganizationListPath

配置必须逐项对照 car-monit-api 实际 Controller 的 @RequestMapping/@GetMapping 和 DTO 参数名后注入。当前 appsettings 默认保持空路径；契约测试使用隔离 fake URL，不代表生产路由已经确认。任何路径空缺时，该维表请求返回 503，不返回伪造的空数组。服务间使用 X-Internal-Token / X-Trace-Id。

## Java 兼容规则
- Section List 先追加 roadCode=all、sectionCode=all、名称“全部”。
- tollGantryFwqList type=1/2/3 分别访问收费站、门架、服务区维表；sectionCodeList 含 section_all/all 时不传路段约束。
- 小型维表缓存 10 分钟，缓存不可用时回源 API；不缓存事实流水和轨迹数据。
- carVoList 读取 Redis car_list Fastjson JSON，筛选 status=1。
- orgList 非全局管理员必须按当前登录会话组织范围过滤，不能接受用户自行扩大范围。

## 生产验收
当前代码编译与契约测试覆盖 VO 字段、全量选项、设备类别与路段过滤归一；尚未与实际 API 路由联调，因为 API endpoint 路径须以目标分支 Controller 注解核对后填入配置。


## 当前身份范围限制
orgList 使用登录会话中的 ruoyi:org_code 作为服务端已验证的查询范围；非全局管理员缺少该 claim 时返回 403。carVoList 读取 Redis 重点车辆快照并仅返回 status=1。API 路由配置没有填入未经核实的 URL，生产部署必须先从对应 car-monit-api Controller 注解核对准确 path 和 query parameter 名。
