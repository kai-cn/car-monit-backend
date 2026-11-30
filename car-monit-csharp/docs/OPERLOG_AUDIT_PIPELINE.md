# sys_oper_log 操作审计写入链路

## Java 契约
- Java @Log 只在显式注解的 action 上记录，不对所有业务请求无差别记录。
- BusinessType ordinal：OTHER=0、INSERT=1、UPDATE=2、DELETE=3、GRANT=4、EXPORT=5、IMPORT=6、FORCE=7、GENCODE=8、CLEAN=9。
- OperatorType ordinal：OTHER=0、MANAGE=1、MOBILE=2。
- 正常返回 status=0；未处理异常 status=1 并记录 error_msg。
- oper_param/json_result 最多 2000 字符。password/oldPassword/newPassword/confirmPassword 必须排除。

## C# 实现
- [OperLog] 为显式 action opt-in 属性；全局 MVC filter 只对有标记的 action 采集记录。
- 请求和响应快照递归剔除密码、验证码、UUID、JWT、Authorization、Cookie、Secret；支持 action 自定义排除字段。
- 单个字段最多 512 字符、数组最多 50 项、JSON 快照最多 2000 字符。
- 4096 容量 bounded Channel，由单消费者后台服务写入 MySQL sys_oper_log。
- 落库失败最多重试 3 次；满队列返回告警且不阻塞当前业务请求。
- Host 停机时关闭队列并尽力排空待写记录。

## 重要限制
该实现由业务 action 显式标注 [OperLog] 才会记录。迁移 Java 控制器时应逐一补对应标题和 BusinessType；未加标注的 C# action 不会自动生成审计记录。
