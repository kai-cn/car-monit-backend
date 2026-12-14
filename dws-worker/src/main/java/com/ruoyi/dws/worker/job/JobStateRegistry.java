package com.ruoyi.dws.worker.job;

import org.springframework.stereotype.Component;

import java.util.LinkedHashMap;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicLong;

/**
 * 每个作业的最近一次结果与累计计数。
 *
 * <p>为什么要内存态而不是写库：这是**可观测性**，不是业务数据。写库会把
 * "观测"变成"又一条要维护的写入路径"，而且状态表本身也可能写失败。
 * 进程重启后状态归零是可接受的——真正的持久化事实在 DWS 表里。</p>
 */
@Component
public class JobStateRegistry {

    private final Map<String, JobResult> lastResults = new ConcurrentHashMap<>();
    private final Map<String, Long> lastSuccessMillis = new ConcurrentHashMap<>();
    private final Map<String, AtomicLong> runs = new ConcurrentHashMap<>();
    private final Map<String, AtomicLong> failures = new ConcurrentHashMap<>();

    public void record(JobResult result) {
        lastResults.put(result.getJob(), result);
        runs.computeIfAbsent(result.getJob(), k -> new AtomicLong()).incrementAndGet();
        if (result.isOk()) {
            lastSuccessMillis.put(result.getJob(), result.getFinishedAtMillis());
        } else {
            failures.computeIfAbsent(result.getJob(), k -> new AtomicLong()).incrementAndGet();
        }
    }

    public Map<String, Object> snapshot() {
        Map<String, Object> out = new LinkedHashMap<>();
        for (Map.Entry<String, JobResult> entry : lastResults.entrySet()) {
            Map<String, Object> item = new LinkedHashMap<>(entry.getValue().toMap());
            item.put("runs", runs.getOrDefault(entry.getKey(), new AtomicLong()).get());
            item.put("failures", failures.getOrDefault(entry.getKey(), new AtomicLong()).get());
            item.put("lastSuccessAt", lastSuccessMillis.get(entry.getKey()));
            out.put(entry.getKey(), item);
        }
        return out;
    }

    public Long lastSuccessMillis(String job) {
        return lastSuccessMillis.get(job);
    }

    public boolean hasFailures() {
        for (AtomicLong value : failures.values()) {
            if (value.get() > 0) {
                return true;
            }
        }
        return false;
    }

    public String lastError(String job) {
        JobResult result = lastResults.get(job);
        return result == null ? null : result.getError();
    }
}
