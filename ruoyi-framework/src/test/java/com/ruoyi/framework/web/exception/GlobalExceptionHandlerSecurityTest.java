package com.ruoyi.framework.web.exception;

import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.exception.base.BaseException;
import com.ruoyi.common.exception.user.CaptchaException;
import com.ruoyi.common.exception.user.CaptchaExpireException;
import com.ruoyi.common.exception.user.UserPasswordNotMatchException;
import org.junit.jupiter.api.Test;

import jakarta.servlet.http.HttpServletRequest;
import java.lang.reflect.Proxy;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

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

    @Test
    void baseExceptionReturnsItsOwnFriendlyMessage()
    {
        AjaxResult result = handler.handleBaseException(
                new BaseException("验证码已失效"),
                request());

        assertEquals("验证码已失效", result.get(AjaxResult.MSG_TAG));
    }

    @Test
    void loginUserExceptionsAreHandledAsBaseException()
    {
        // 登录失败业务异常（验证码错误/失效、密码错误）都是 BaseException 子类，
        // 必须走专属处理器回显可读文案，不能落到 RuntimeException 通用文案
        assertTrue(BaseException.class.isAssignableFrom(CaptchaException.class));
        assertTrue(BaseException.class.isAssignableFrom(CaptchaExpireException.class));
        assertTrue(BaseException.class.isAssignableFrom(UserPasswordNotMatchException.class));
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
