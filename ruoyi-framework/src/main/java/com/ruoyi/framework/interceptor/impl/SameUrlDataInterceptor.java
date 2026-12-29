package com.ruoyi.framework.interceptor.impl;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.Map;
import java.util.TreeMap;
import java.util.concurrent.TimeUnit;
import jakarta.servlet.http.HttpServletRequest;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import com.alibaba.fastjson2.JSON;
import com.ruoyi.common.annotation.RepeatSubmit;
import com.ruoyi.common.constant.CacheConstants;
import com.ruoyi.common.core.redis.RedisCache;
import com.ruoyi.common.core.domain.model.LoginUser;
import com.ruoyi.common.filter.RepeatedlyRequestWrapper;
import com.ruoyi.common.utils.SecurityUtils;
import com.ruoyi.common.utils.StringUtils;
import com.ruoyi.common.utils.http.HttpHelper;
import com.ruoyi.framework.interceptor.RepeatSubmitInterceptor;

/**
 * 使用 Redis 原子 SET NX + TTL 判断同一身份、URI 和请求内容是否在间隔内重复提交。
 *
 * <p>去重键只保存 SHA-256 摘要，不包含原始 token 或请求参数；未提供 token 时使用登录用户、
 * Session 或客户端地址作为身份隔离。并发相同请求只有一个能够成功预留。</p>
 *
 * @author ruoyi
 */
@Component
public class SameUrlDataInterceptor extends RepeatSubmitInterceptor
{
    // 令牌自定义标识
    @Value("${token.header}")
    private String header;

    @Autowired
    private RedisCache redisCache;

    /**
     * 使用 Redis 的原子 setIfAbsent 对相同身份、URI 和请求内容进行去重。
     *
     * @param request 当前请求
     * @param annotation 当前方法的重复提交配置
     * @return Redis 键已存在时返回 true
     */
    @Override
    public boolean isRepeatSubmit(HttpServletRequest request, RepeatSubmit annotation)
    {
        String requestContent = "";
        if (request instanceof RepeatedlyRequestWrapper)
        {
            requestContent = HttpHelper.getBodyString((RepeatedlyRequestWrapper) request);
        }

        // body 为空时使用排序后的参数 Map，避免参数 Map 遍历顺序影响摘要。
        if (StringUtils.isEmpty(requestContent))
        {
            Map<String, String[]> sortedParameters = new TreeMap<String, String[]>();
            sortedParameters.putAll(request.getParameterMap());
            requestContent = JSON.toJSONString(sortedParameters);
        }

        String requestUri = StringUtils.trimToEmpty(request.getRequestURI());
        String identity = resolveRequestIdentity(request);
        String keyMaterial = requestUri + "\n" + identity + "\n" + requestContent;
        String cacheRepeatKey = CacheConstants.REPEAT_SUBMIT_KEY + sha256(keyMaterial);

        long interval = Math.max(1L, annotation.interval());
        Boolean reserved = redisCache.setCacheObjectIfAbsent(
                cacheRepeatKey, "1", interval, TimeUnit.MILLISECONDS);
        return !Boolean.TRUE.equals(reserved);
    }

    /**
     * 解析请求隔离身份。优先使用令牌，其次使用登录用户、Session，最后回退到客户端地址。
     */
    private String resolveRequestIdentity(HttpServletRequest request)
    {
        String token = StringUtils.trimToEmpty(request.getHeader(header));
        if (StringUtils.isNotEmpty(token))
        {
            return "token:" + token;
        }

        LoginUser loginUser = null;
        try
        {
            loginUser = SecurityUtils.getLoginUser();
        }
        catch (Exception ignored)
        {
            // 重复提交拦截器也会运行在匿名请求上；无登录主体时继续使用 Session/IP 隔离。
        }
        if (loginUser != null)
        {
            if (loginUser.getUser() != null && loginUser.getUser().getUserId() != null)
            {
                return "user:" + loginUser.getUser().getUserId();
            }
            return "login:" + StringUtils.trimToEmpty(loginUser.getUsername());
        }

        if (request.getSession(false) != null)
        {
            return "session:" + request.getSession(false).getId();
        }
        return "ip:" + StringUtils.trimToEmpty(request.getRemoteAddr());
    }

    /**
     * 生成固定长度摘要，避免 Redis 键暴露 token 和请求内容。
     */
    private String sha256(String value)
    {
        try
        {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(value.getBytes(StandardCharsets.UTF_8));
            char[] hex = new char[digest.length * 2];
            final char[] alphabet = "0123456789abcdef".toCharArray();
            for (int i = 0; i < digest.length; i++)
            {
                int current = digest[i] & 0xff;
                hex[i * 2] = alphabet[current >>> 4];
                hex[i * 2 + 1] = alphabet[current & 0x0f];
            }
            return new String(hex);
        }
        catch (NoSuchAlgorithmException e)
        {
            throw new IllegalStateException("SHA-256 is unavailable", e);
        }
    }
}
