package com.ruoyi.dws.worker.job;

import com.ruoyi.dws.worker.core.SingleWriterLock;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

import java.util.LinkedHashMap;
import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.anyString;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.when;

/**
 * 执行外壳的三条不变量：拿到锁才执行、失败也要释放、被挡下不算失败。
 *
 * <p>这些是**单写入者**的核心；没有它们，锁只是一个装饰。</p>
 */
class JobExecutorTest {

    private SingleWriterLock lock;
    private JobStateRegistry registry;
    private SimpleMeterRegistry meters;
    private JobExecutor executor;

    @BeforeEach
    void setUp() {
        lock = mock(SingleWriterLock.class);
        registry = new JobStateRegistry();
        meters = new SimpleMeterRegistry();
        executor = new JobExecutor(lock, registry, meters);
    }

    @Test
    void runsAndReleasesWhenLockAcquired() {
        when(lock.tryAcquire("aggregate")).thenReturn(true);
        Map<String, Object> detail = new LinkedHashMap<>();
        detail.put("escapeRows", 3);

        JobResult result = executor.run("aggregate", () -> detail);

        assertTrue(result.isOk());
        assertEquals(3, result.getDetail().get("escapeRows"));
        verify(lock).release("aggregate");
        assertNotNull(registry.lastSuccessMillis("aggregate"));
        assertEquals(1.0, meters.counter("dws_job_runs_total", "job", "aggregate",
                "outcome", "success").count(), 0.0001);
    }

    @Test
    void refusesToRunWhenAnotherInstanceHoldsLock() {
        when(lock.tryAcquire("aggregate")).thenReturn(false);
        when(lock.currentOwner("aggregate")).thenReturn("other-host/123/abcd");

        JobBusyException error = assertThrows(JobBusyException.class,
                () -> executor.run("aggregate", () -> new LinkedHashMap<String, Object>()));

        assertTrue(error.getMessage().contains("other-host"));
        // 关键：没拿到锁就绝不能 release——那会把别人的锁删掉
        verify(lock, never()).release(anyString());
        assertTrue(registry.snapshot().isEmpty());
    }

    @Test
    void releasesAndRecordsFailureWhenBodyThrows() {
        when(lock.tryAcquire("aggregate")).thenReturn(true);

        assertThrows(IllegalStateException.class, () -> executor.run("aggregate", () -> {
            throw new IllegalStateException("源库连接超时");
        }));

        verify(lock).release("aggregate");
        assertFalse(registry.snapshot().isEmpty());
        assertEquals("源库连接超时", registry.lastError("aggregate"));
        assertEquals(1.0, meters.counter("dws_job_runs_total", "job", "aggregate",
                "outcome", "failure").count(), 0.0001);
    }
}
