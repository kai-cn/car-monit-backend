package com.ruoyi.dws.worker.job;

import com.ruoyi.dws.worker.core.SingleWriterLock;
import io.micrometer.core.instrument.MeterRegistry;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Service;

import java.util.Map;
import java.util.function.Supplier;

/**
 * 作业执行外壳：锁 → 执行 → 记录 → 指标 → 释放。
 *
 * <p>三个作业共用同一套外壳，是为了让"单写入者"这件事只有一处实现。
 * 如果每个作业各写一遍 try/finally，迟早有一个漏掉 release。</p>
 */
@Service
public class JobExecutor {

    private static final Logger log = LoggerFactory.getLogger(JobExecutor.class);

    private final SingleWriterLock lock;
    private final JobStateRegistry registry;
    private final MeterRegistry meterRegistry;

    public JobExecutor(SingleWriterLock lock, JobStateRegistry registry, MeterRegistry meterRegistry) {
        this.lock = lock;
        this.registry = registry;
        this.meterRegistry = meterRegistry;
    }

    public JobResult run(String jobKey, Supplier<Map<String, Object>> body) {
        long started = System.currentTimeMillis();
        if (!lock.tryAcquire(jobKey)) {
            throw new JobBusyException(jobKey, lock.currentOwner(jobKey));
        }
        try {
            Map<String, Object> detail = body.get();
            JobResult result = JobResult.ok(jobKey, started, detail);
            registry.record(result);
            count(jobKey, "success");
            log.info("[dws-job] {} 完成 {} ms: {}", jobKey, result.getFinishedAtMillis() - started, detail);
            return result;
        } catch (RuntimeException e) {
            registry.record(JobResult.failed(jobKey, started, e));
            count(jobKey, "failure");
            log.error("[dws-job] {} 失败: {}", jobKey, e.getMessage(), e);
            throw e;
        } finally {
            lock.release(jobKey);
        }
    }

    private void count(String jobKey, String outcome) {
        meterRegistry.counter("dws_job_runs_total", "job", jobKey, "outcome", outcome).increment();
    }
}
