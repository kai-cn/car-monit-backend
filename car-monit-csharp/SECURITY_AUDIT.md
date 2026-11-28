# 安全审计（开发阶段）

## 已实现的初步控制
- 本次未将 Java YAML 中的凭据、密钥或生产连接串复制到 C# 工程。
- ADO.NET provider/connection string 从配置注入。
- Trace ID 限制为长度不超过 128 的字母数字/点/下划线/连字符。
- Health endpoint 不返回连接串或 exception detail。
- CI 含 NuGet vulnerability audit（当前流水线尚有 solution test project restore 缺陷，待修复）。

## 关键未完成项（生产阻塞）
- Spring Security/JJWT 到 ASP.NET Core Authentication/Authorization 未迁移。
- JWT signing algorithm、issuer/audience、claims、过期/刷新/注销、密码 hash 未采集。
- 数据权限、角色权限、匿名路由、验证码、密码重试/锁定、IP 黑名单尚未迁移。
- XSS、CSRF、重复提交、上传文件校验、审计日志尚未迁移。
- 未执行 SAST/DAST、秘密扫描、漏洞复核、渗透测试。

结论：当前 host 没有业务 API 权限控制，禁止生产部署或接受业务流量。
