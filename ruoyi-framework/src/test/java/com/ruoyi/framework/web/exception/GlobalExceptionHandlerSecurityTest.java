package com.ruoyi.framework.web.exception;

import com.ruoyi.common.core.domain.AjaxResult;
import org.junit.jupiter.api.Test;

import jakarta.servlet.http.HttpServletRequest;
import java.lang.reflect.Proxy;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;

/**
 * 未预期异常响应不得泄露内部异常消息。
 */
class GlobalExceptionHandlerSecurityTest
{
    private final GlobalExceptionHandler handler = new GlobalExceptionHandler();

    @Test
    void runtimeExceptionReturnsGenericMessage()
    {
        AjaxResult result = handler.handleRuntimeException(
                new IllegalStateException("jdbc password=do-not-leak /srv/private/config.yml"),
                request());

        assertEquals("系统异常，请联系管理员", result.get(AjaxResult.MSG_TAG));
        assertFalse(result.get(AjaxResult.MSG_TAG).toString().contains("password"));
        assertFalse(result.get(AjaxResult.MSG_TAG).toString().contains("/srv"));
    }

    @Test
    void checkedExceptionReturnsGenericMessage()
    {
        AjaxResult result = handler.handleException(
                new Exception("SQL SELECT * FROM private_customer WHERE token=secret"),
                request());

        assertEquals("系统异常，请联系管理员", result.get(AjaxResult.MSG_TAG));
        assertFalse(result.get(AjaxResult.MSG_TAG).toString().contains("SELECT"));
    }

    private static HttpServletRequest request()
    {
        return (HttpServletRequest) Proxy.newProxyInstance(
                HttpServletRequest.class.getClassLoader(),
                new Class<?>[] { HttpServletRequest.class },
                (proxy, method, args) -> {
                    if ("getRequestURI".equals(method.getName()))
                    {
                        return "/api/security-test";
                    }
                    return null;
                });
    }
}
