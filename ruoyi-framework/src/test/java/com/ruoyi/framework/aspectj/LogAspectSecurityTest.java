package com.ruoyi.framework.aspectj;

import com.alibaba.fastjson2.JSON;
import com.ruoyi.common.annotation.Log;
import com.ruoyi.system.domain.SysOperLog;
import org.junit.jupiter.api.Test;

import java.util.HashMap;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 操作日志请求/响应敏感字段脱敏回归测试。
 */
class LogAspectSecurityTest
{
    @Log(title = "security-test", isSaveRequestData = false, isSaveResponseData = true, excludeParamNames = { "businessSecret" })
    public void responseEndpoint()
    {
    }

    @Test
    void requestSerializationExcludesCredentialsAndPersonalData()
    {
        Map<String, Object> payload = sensitivePayload();
        String json = JSON.toJSONString(payload, new LogAspect().excludePropertyPreFilter(null));

        assertFalse(json.contains("password-secret"));
        assertFalse(json.contains("access-token-secret"));
        assertFalse(json.contains("refresh-token-secret"));
        assertFalse(json.contains("authorization-secret"));
        assertFalse(json.contains("phone-secret"));
        assertFalse(json.contains("email-secret"));
        assertTrue(json.contains("business-secret"));
        String customFiltered = JSON.toJSONString(payload,
                new LogAspect().excludePropertyPreFilter(new String[] { "businessSecret" }));
        assertFalse(customFiltered.contains("business-secret"));
        assertTrue(json.contains("safeValue"));
    }

    @Test
    void responseSerializationUsesTheSameSensitiveFieldFilter() throws Exception
    {
        Log annotation = LogAspectSecurityTest.class
                .getMethod("responseEndpoint")
                .getAnnotation(Log.class);
        SysOperLog operLog = new SysOperLog();

        new LogAspect().getControllerMethodDescription(null, annotation, operLog, sensitivePayload());

        String json = operLog.getJsonResult();
        assertFalse(json.contains("password-secret"));
        assertFalse(json.contains("access-token-secret"));
        assertFalse(json.contains("authorization-secret"));
        assertFalse(json.contains("phone-secret"));
        assertTrue(json.contains("safeValue"));
    }

    private static Map<String, Object> sensitivePayload()
    {
        Map<String, Object> payload = new HashMap<>();
        payload.put("password", "password-secret");
        payload.put("accessToken", "access-token-secret");
        payload.put("refreshToken", "refresh-token-secret");
        payload.put("authorization", "authorization-secret");
        payload.put("phone", "phone-secret");
        payload.put("email", "email-secret");
        payload.put("businessSecret", "business-secret");
        payload.put("safeField", "safeValue");
        return payload;
    }
}
