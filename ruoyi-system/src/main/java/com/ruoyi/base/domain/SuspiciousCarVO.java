package com.ruoyi.base.domain;

import lombok.Data;

import java.util.ArrayList;
import java.util.List;

@Data
public class SuspiciousCarVO {

    /** 时间戳（毫秒）。 */
    private Long timeStamp;

    /** 每次同步请求唯一的 UUID，接收端用于防止重放。 */
    private String requestId;

    /** 发送端序列化后的轨迹 JSON，HMAC 签名覆盖该字段原文。 */
    private String payload;

    /** HMAC-SHA256 十六进制签名。 */
    private String signature;

    /**
     * Legacy fields retained only for JSON compatibility with pre-HMAC clients.
     * The controller never trusts these values and rejects requests without payload/requestId.
     */
    @Deprecated
    private String signatureKey;

    @Deprecated
    private List<TrailInfo> trailInfoList = new ArrayList<>();


}
