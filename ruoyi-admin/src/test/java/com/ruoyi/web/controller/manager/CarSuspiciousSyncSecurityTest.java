package com.ruoyi.web.controller.manager;

import com.alibaba.fastjson2.JSON;
import com.ruoyi.base.domain.SuspiciousCarVO;
import com.ruoyi.base.domain.TrailInfo;
import com.ruoyi.common.core.domain.AjaxResult;
import com.ruoyi.common.core.redis.RedisCache;
import com.ruoyi.common.constant.HttpStatus;
import com.ruoyi.common.utils.SuspiciousSyncSignatureUtils;
import com.ruoyi.manager.service.ICarSuspiciousService;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

import java.lang.reflect.Field;
import java.lang.reflect.Proxy;
import java.util.Collections;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * Verifies HMAC authentication, timestamp window, and one-time nonce protection
 * for the internal suspicious-car synchronization endpoint.
 */
class CarSuspiciousSyncSecurityTest
{
    private static final String SECRET = "0123456789abcdef0123456789abcdef";
    private static final long CLOCK_SKEW_MS = 300000L;

    private CarSuspiciousController controller;
    private TestRedisCache redisCache;
    private AtomicInteger syncCalls;
    private AtomicReference<List<TrailInfo>> receivedTrails;

    @BeforeEach
    void setUp() throws Exception
    {
        controller = new CarSuspiciousController();
        redisCache = new TestRedisCache();
        syncCalls = new AtomicInteger();
        receivedTrails = new AtomicReference<List<TrailInfo>>();

        ICarSuspiciousService suspiciousService = (ICarSuspiciousService) Proxy.newProxyInstance(
                ICarSuspiciousService.class.getClassLoader(),
                new Class<?>[] { ICarSuspiciousService.class },
                (proxy, method, args) -> {
                    if ("syncSuspiciousCar".equals(method.getName()))
                    {
                        syncCalls.incrementAndGet();
                        receivedTrails.set((List<TrailInfo>) args[1]);
                        return AjaxResult.success();
                    }
                    throw new UnsupportedOperationException("Unexpected service method: " + method.getName());
                });

        setField("carSuspiciousService", suspiciousService);
        setField("redisCache", redisCache);
        setField("suspiciousSyncSecret", SECRET);
        setField("suspiciousSyncAllowedClockSkewMs", CLOCK_SKEW_MS);
    }

    @Test
    void validSignedPayloadIsAcceptedOnce() throws Exception
    {
        String payload = payload();
        SuspiciousCarVO request = signedRequest(System.currentTimeMillis(), UUID.randomUUID().toString(), payload);

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.SUCCESS, result.getCode());
        assertEquals(1, syncCalls.get());
        assertEquals(1, receivedTrails.get().size());
        assertEquals("trail-1", receivedTrails.get().get(0).getTrailUuid());
        assertEquals("security:suspicious-sync:nonce:" + request.getRequestId(), redisCache.lastKey);
        assertEquals(CLOCK_SKEW_MS * 2, redisCache.lastTtl);
        assertEquals(TimeUnit.MILLISECONDS, redisCache.lastUnit);
    }

    @Test
    void payloadTamperingIsRejectedBeforeNonceConsumption() throws Exception
    {
        String payload = payload();
        SuspiciousCarVO request = signedRequest(System.currentTimeMillis(), UUID.randomUUID().toString(), payload);
        request.setPayload(payload + " ");

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.ERROR, result.getCode());
        assertEquals(0, redisCache.calls);
        assertEquals(0, syncCalls.get());
    }

    @Test
    void expiredTimestampIsRejectedBeforeNonceConsumption() throws Exception
    {
        long expiredTimestamp = System.currentTimeMillis() - CLOCK_SKEW_MS - 1L;
        SuspiciousCarVO request = signedRequest(expiredTimestamp, UUID.randomUUID().toString(), payload());

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.ERROR, result.getCode());
        assertEquals(0, redisCache.calls);
        assertEquals(0, syncCalls.get());
    }

    @Test
    void replayedNonceIsRejected() throws Exception
    {
        redisCache.nextResult = Boolean.FALSE;
        SuspiciousCarVO request = signedRequest(System.currentTimeMillis(), UUID.randomUUID().toString(), payload());

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.ERROR, result.getCode());
        assertEquals(1, redisCache.calls);
        assertEquals(0, syncCalls.get());
    }

    @Test
    void requestWithoutConfiguredSecretFailsClosed() throws Exception
    {
        setField("suspiciousSyncSecret", "");
        SuspiciousCarVO request = signedRequest(System.currentTimeMillis(), UUID.randomUUID().toString(), payload());

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.ERROR, result.getCode());
        assertEquals(0, redisCache.calls);
        assertEquals(0, syncCalls.get());
    }

    @Test
    void legacyRequestSuppliedSigningKeyIsNotAccepted() throws Exception
    {
        SuspiciousCarVO request = new SuspiciousCarVO();
        request.setTimeStamp(System.currentTimeMillis());
        request.setSignatureKey("car_monit_pt");
        request.setSignature("legacy-sha1");

        AjaxResult result = controller.syncSuspiciousCarTask(request);

        assertEquals(HttpStatus.ERROR, result.getCode());
        assertEquals(0, redisCache.calls);
        assertEquals(0, syncCalls.get());
    }

    private SuspiciousCarVO signedRequest(long timestamp, String requestId, String payload) throws Exception
    {
        SuspiciousCarVO request = new SuspiciousCarVO();
        request.setTimeStamp(timestamp);
        request.setRequestId(requestId);
        request.setPayload(payload);
        request.setSignature(SuspiciousSyncSignatureUtils.sign(SECRET, timestamp, requestId, payload));
        return request;
    }

    private String payload()
    {
        TrailInfo trailInfo = new TrailInfo();
        trailInfo.setTrailUuid("trail-1");
        return JSON.toJSONString(Collections.singletonList(trailInfo));
    }

    private void setField(String name, Object value) throws Exception
    {
        Field field = CarSuspiciousController.class.getDeclaredField(name);
        field.setAccessible(true);
        field.set(controller, value);
    }

    private static final class TestRedisCache extends RedisCache
    {
        private Boolean nextResult = Boolean.TRUE;
        private int calls;
        private String lastKey;
        private long lastTtl;
        private TimeUnit lastUnit;

        @Override
        public <T> Boolean setCacheObjectIfAbsent(String key, T value, long timeout, TimeUnit timeUnit)
        {
            calls++;
            lastKey = key;
            lastTtl = timeout;
            lastUnit = timeUnit;
            return nextResult;
        }
    }
}
