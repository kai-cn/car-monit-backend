# 可疑车辆内部同步 HMAC 接收端配置

## 接口与身份

`POST /manager/suspicious/syncSuspiciousCarTask` 接收来自 `car-monit-api` 的内部可疑车辆轨迹推送。调用方身份由共享 HMAC 密钥证明，不能从请求参数中的 `signatureKey` 推断身份。

## 配置

部署环境必须注入与 API 完全一致的高熵密钥：

```bash
openssl rand -hex 32
```

```text
SUSPICIOUS_SYNC_SECRET=<same-64-hex-secret-on-api-and-backend>
SUSPICIOUS_SYNC_ALLOWED_CLOCK_SKEW_MS=300000
```

密钥最少 32 个字符，推荐 64 位随机十六进制字符；不得写入仓库、application.yml、请求或日志。密钥为空或长度不足时端点拒绝所有请求。默认时钟偏差窗口为 5 分钟，可配置范围 1ms 至 1 小时。

## 校验流程

1. 检查 timestamp、UUID requestId、payload 和 signature 格式。
2. 检查时间戳是否在允许时钟偏差窗口内。
3. 使用共享密钥验证 `HMAC-SHA256(timestamp + "\\n" + requestId + "\\n" + payload原文)`，并以常量时间字节比较签名。
4. 使用 Redis `SET NX` 登记 `security:suspicious-sync:nonce:<requestId>`，TTL 为时钟窗口的两倍，阻止重放。
5. 只有全部校验通过后才将 payload 解析为轨迹列表并调用业务 Service。

`signatureKey` 和旧的 `trailInfoList` DTO 字段仅为旧 JSON 反序列化兼容保留，不参与认证或业务执行。没有新 payload/requestId 的旧 SHA1 请求一律拒绝。

## 联动部署

API 和 Backend 必须使用同一密钥，且必须协调部署新协议。不要保留旧 SHA1 验证作为回退方案。Redis nonce 存储失败时请求按失败处理，不执行同步；生产环境需确保 Backend 集群实例共享可用的 Redis。
