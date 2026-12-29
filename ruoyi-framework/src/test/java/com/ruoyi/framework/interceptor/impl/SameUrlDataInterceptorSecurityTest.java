package com.ruoyi.framework.interceptor.impl;

import com.ruoyi.common.annotation.RepeatSubmit;
import com.ruoyi.common.constant.CacheConstants;
import com.ruoyi.common.core.redis.RedisCache;
import org.junit.jupiter.api.Test;

import jakarta.servlet.http.HttpServletRequest;
import java.lang.reflect.Field;
import java.lang.reflect.Proxy;
import java.util.Collections;
import java.util.HashMap;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Redis 原子去重、身份隔离和摘要键回归测试。
 */
class SameUrlDataInterceptorSecurityTest
{
    @RepeatSubmit(interval = 5000)
    public void endpoint()
    {
    }

    @Test
    void identicalRequestIsRejectedAfterFirstAtomicReservation() throws Exception
    {
        InMemoryRedisCache cache = new InMemoryRedisCache();
        SameUrlDataInterceptor interceptor = interceptor(cache);

        assertFalse(interceptor.isRepeatSubmit(request("token-a", "same"), annotation()));
        assertTrue(interceptor.isRepeatSubmit(request("token-a", "same"), annotation()));
        assertEquals(1, cache.values.size());
        assertEquals(5000L, cache.lastTimeout);
        assertEquals(TimeUnit.MILLISECONDS, cache.lastTimeUnit);
    }

    @Test
    void differentPayloadsAndDifferentIdentitiesDoNotCollide() throws Exception
    {
        InMemoryRedisCache cache = new InMemoryRedisCache();
        SameUrlDataInterceptor interceptor = interceptor(cache);

        assertFalse(interceptor.isRepeatSubmit(request("token-a", "payload-a"), annotation()));
        assertFalse(interceptor.isRepeatSubmit(request("token-a", "payload-b"), annotation()));
        assertFalse(interceptor.isRepeatSubmit(request("token-b", "payload-a"), annotation()));
        assertEquals(3, cache.values.size());
    }

    @Test
    void anonymousRequestFallsBackToClientAddress() throws Exception
    {
        InMemoryRedisCache cache = new InMemoryRedisCache();
        SameUrlDataInterceptor interceptor = interceptor(cache);

        assertFalse(interceptor.isRepeatSubmit(request(null, "same"), annotation()));
        assertTrue(interceptor.isRepeatSubmit(request(null, "same"), annotation()));
        assertEquals(1, cache.values.size());
    }

    @Test
    void redisKeysDoNotContainRawTokenOrRequestBody() throws Exception
    {
        InMemoryRedisCache cache = new InMemoryRedisCache();
        SameUrlDataInterceptor interceptor = interceptor(cache);

        interceptor.isRepeatSubmit(request("raw-token-value", "private-body-value"), annotation());

        for (String key : cache.values.keySet())
        {
            assertFalse(key.contains("raw-token-value"));
            assertFalse(key.contains("private-body-value"));
            assertTrue(key.startsWith(CacheConstants.REPEAT_SUBMIT_KEY));
        }
    }

    @Test
    void concurrentIdenticalRequestsAllowOnlyOneWinner() throws Exception
    {
        InMemoryRedisCache cache = new InMemoryRedisCache();
        SameUrlDataInterceptor interceptor = interceptor(cache);
        int workers = 16;
        ExecutorService executor = Executors.newFixedThreadPool(workers);
        CountDownLatch ready = new CountDownLatch(workers);
        CountDownLatch start = new CountDownLatch(1);
        AtomicInteger allowed = new AtomicInteger();
        try
        {
            Future<?>[] futures = new Future<?>[workers];
            for (int i = 0; i < workers; i++)
            {
                futures[i] = executor.submit(() -> {
                    ready.countDown();
                    start.await();
                    if (!interceptor.isRepeatSubmit(request("token-concurrent", "same-body"), annotation()))
                    {
                        allowed.incrementAndGet();
                    }
                    return null;
                });
            }
            assertTrue(ready.await(5, TimeUnit.SECONDS));
            start.countDown();
            for (Future<?> future : futures)
            {
                future.get(5, TimeUnit.SECONDS);
            }
        }
        finally
        {
            executor.shutdownNow();
        }
        assertEquals(1, allowed.get());
    }

    private static RepeatSubmit annotation() throws Exception
    {
        return SameUrlDataInterceptorSecurityTest.class.getMethod("endpoint").getAnnotation(RepeatSubmit.class);
    }

    private static SameUrlDataInterceptor interceptor(InMemoryRedisCache cache) throws Exception
    {
        SameUrlDataInterceptor interceptor = new SameUrlDataInterceptor();
        setField(interceptor, "header", "Authorization");
        setField(interceptor, "redisCache", cache);
        return interceptor;
    }

    private static void setField(Object target, String name, Object value) throws Exception
    {
        Field field = target.getClass().getDeclaredField(name);
        field.setAccessible(true);
        field.set(target, value);
    }

    private static HttpServletRequest request(String token, String value)
    {
        Map<String, String[]> parameters = new HashMap<>();
        parameters.put("payload", new String[] { value });
        return (HttpServletRequest) Proxy.newProxyInstance(
                HttpServletRequest.class.getClassLoader(),
                new Class<?>[] { HttpServletRequest.class },
                (proxy, method, args) -> {
                    switch (method.getName())
                    {
                        case "getHeader":
                            return "Authorization".equals(args[0]) ? token : null;
                        case "getRequestURI":
                            return "/api/repeat-submit";
                        case "getParameterMap":
                            return parameters;
                        case "getRemoteAddr":
                            return "127.0.0.1";
                        case "getSession":
                            return null;
                        case "getMethod":
                            return "POST";
                        case "toString":
                            return "RepeatSubmit test request";
                        default:
                            return null;
                    }
                });
    }

    private static class InMemoryRedisCache extends RedisCache
    {
        private final Map<String, Object> values = new ConcurrentHashMap<>();
        private volatile long lastTimeout;
        private volatile TimeUnit lastTimeUnit;

        @Override
        public <T> Boolean setCacheObjectIfAbsent(String key, T value, long timeout, TimeUnit timeUnit)
        {
            lastTimeout = timeout;
            lastTimeUnit = timeUnit;
            return values.putIfAbsent(key, value) == null;
        }
    }
}
