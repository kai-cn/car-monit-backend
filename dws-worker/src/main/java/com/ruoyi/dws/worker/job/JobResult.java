package com.ruoyi.dws.worker.job;

import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.Map;

/** 一次作业执行的结果。既用于管理端点返回，也用于 /actuator/health 的明细。 */
public class JobResult {

    private final String job;
    private final boolean ok;
    private final long startedAtMillis;
    private final long finishedAtMillis;
    private final Map<String, Object> detail;
    private final String error;

    private JobResult(String job, boolean ok, long startedAtMillis, long finishedAtMillis,
                      Map<String, Object> detail, String error) {
        this.job = job;
        this.ok = ok;
        this.startedAtMillis = startedAtMillis;
        this.finishedAtMillis = finishedAtMillis;
        this.detail = detail == null ? Collections.<String, Object>emptyMap() : detail;
        this.error = error;
    }

    public static JobResult ok(String job, long startedAtMillis, Map<String, Object> detail) {
        return new JobResult(job, true, startedAtMillis, System.currentTimeMillis(), detail, null);
    }

    public static JobResult failed(String job, long startedAtMillis, Throwable error) {
        return new JobResult(job, false, startedAtMillis, System.currentTimeMillis(),
                null, error == null ? "unknown" : error.getMessage());
    }

    public String getJob() {
        return job;
    }

    public boolean isOk() {
        return ok;
    }

    public long getStartedAtMillis() {
        return startedAtMillis;
    }

    public long getFinishedAtMillis() {
        return finishedAtMillis;
    }

    public Map<String, Object> getDetail() {
        return detail;
    }

    public String getError() {
        return error;
    }

    public Map<String, Object> toMap() {
        Map<String, Object> map = new LinkedHashMap<>();
        map.put("job", job);
        map.put("ok", ok);
        map.put("startedAt", startedAtMillis);
        map.put("finishedAt", finishedAtMillis);
        map.put("durationMs", finishedAtMillis - startedAtMillis);
        if (!detail.isEmpty()) {
            map.put("detail", detail);
        }
        if (error != null) {
            map.put("error", error);
        }
        return map;
    }
}
