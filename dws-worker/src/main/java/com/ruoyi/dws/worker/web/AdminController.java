package com.ruoyi.dws.worker.web;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.job.CarWarningSyncJob;
import com.ruoyi.dws.worker.job.DwsAggregateJob;
import com.ruoyi.dws.worker.job.JobBusyException;
import com.ruoyi.dws.worker.job.JobExecutor;
import com.ruoyi.dws.worker.job.JobResult;
import com.ruoyi.dws.worker.job.JobStateRegistry;
import com.ruoyi.dws.worker.job.PlateColorDictJob;
import com.ruoyi.dws.worker.support.TimeUtils;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.util.LinkedHashMap;
import java.util.Map;

/**
 * 运维端点：查状态、手工触发作业。
 *
 * <p>鉴权是**默认拒绝**：没配 {@code dws.worker.admin.token} 且没显式
 * {@code allow-anonymous=true} 时，一律 403。理由很直接——这个接口能触发全量回填，
 * "忘了配"不应该等价于"对外开放"。</p>
 *
 * <p>作业名用路径参数而不是三个端点：新增作业时不用再改路由表，
 * 未知作业名返回 404 并列出可用作业。</p>
 */
@RestController
@RequestMapping("/admin")
public class AdminController {

    private final DwsWorkerProperties properties;
    private final JobExecutor executor;
    private final JobStateRegistry registry;
    private final DwsAggregateJob aggregateJob;
    private final CarWarningSyncJob carWarningSyncJob;
    private final PlateColorDictJob plateColorDictJob;

    public AdminController(DwsWorkerProperties properties, JobExecutor executor,
                           JobStateRegistry registry, DwsAggregateJob aggregateJob,
                           CarWarningSyncJob carWarningSyncJob, PlateColorDictJob plateColorDictJob) {
        this.properties = properties;
        this.executor = executor;
        this.registry = registry;
        this.aggregateJob = aggregateJob;
        this.carWarningSyncJob = carWarningSyncJob;
        this.plateColorDictJob = plateColorDictJob;
    }

    @GetMapping("/state")
    public Map<String, Object> state(
            @RequestHeader(value = "X-Admin-Token", required = false) String token) {
        requireToken(token);
        Map<String, Object> out = new LinkedHashMap<>();
        out.put("schema", properties.getWorker().getSchema());
        out.put("jobs", registry.snapshot());
        out.put("lockEnabled", properties.getWorker().getLock().isEnabled());
        return out;
    }

    @PostMapping("/jobs/{job}")
    public ResponseEntity<Map<String, Object>> run(
            @PathVariable("job") String job,
            @RequestParam(value = "start", required = false) String start,
            @RequestParam(value = "end", required = false) String end,
            @RequestHeader(value = "X-Admin-Token", required = false) String token) {
        requireToken(token);
        JobResult result;
        if ("aggregate".equals(job)) {
            long[] window = resolveWindow(start, end,
                    properties.getWorker().getJobs().getAggregate().getLookbackDays());
            result = executor.run("aggregate", () -> aggregateJob.run(window[0], window[1]));
        } else if ("car-warning".equals(job)) {
            Long from = start == null || start.trim().isEmpty() ? null : TimeUtils.parse(start, false);
            Long to = end == null || end.trim().isEmpty() ? null : TimeUtils.parse(end, true);
            result = executor.run("car-warning", () -> carWarningSyncJob.run(from, to));
        } else if ("plate-color".equals(job)) {
            result = executor.run("plate-color", plateColorDictJob::run);
        } else {
            Map<String, Object> body = new LinkedHashMap<>();
            body.put("error", "未知作业: " + job);
            body.put("available", new String[]{"aggregate", "car-warning", "plate-color"});
            return ResponseEntity.status(HttpStatus.NOT_FOUND).body(body);
        }
        return ResponseEntity.ok(result.toMap());
    }

    private long[] resolveWindow(String start, String end, int lookbackDays) {
        if ((start == null || start.trim().isEmpty()) && (end == null || end.trim().isEmpty())) {
            return aggregateJob.defaultWindow(lookbackDays);
        }
        long to = end == null || end.trim().isEmpty()
                ? System.currentTimeMillis() : TimeUtils.parse(end, true);
        long from = start == null || start.trim().isEmpty()
                ? to - java.util.concurrent.TimeUnit.DAYS.toMillis(Math.max(1, lookbackDays))
                : TimeUtils.parse(start, false);
        return new long[]{from, to};
    }

    private void requireToken(String token) {
        String expected = properties.getWorker().getAdmin().getToken();
        if (expected != null && !expected.trim().isEmpty()) {
            if (token == null || !expected.equals(token)) {
                throw new ForbiddenException("X-Admin-Token 缺失或不匹配");
            }
            return;
        }
        if (!properties.getWorker().getAdmin().isAllowAnonymous()) {
            throw new ForbiddenException(
                    "管理端点未配置令牌（dws.worker.admin.token），且未显式允许匿名访问");
        }
    }

    @ExceptionHandler(ForbiddenException.class)
    public ResponseEntity<Map<String, Object>> forbidden(ForbiddenException e) {
        Map<String, Object> body = new LinkedHashMap<>();
        body.put("error", e.getMessage());
        return ResponseEntity.status(HttpStatus.FORBIDDEN).body(body);
    }

    @ExceptionHandler(JobBusyException.class)
    public ResponseEntity<Map<String, Object>> busy(JobBusyException e) {
        Map<String, Object> body = new LinkedHashMap<>();
        body.put("error", e.getMessage());
        body.put("job", e.getJob());
        body.put("owner", e.getOwner());
        return ResponseEntity.status(HttpStatus.CONFLICT).body(body);
    }

    @ExceptionHandler(IllegalArgumentException.class)
    public ResponseEntity<Map<String, Object>> badRequest(IllegalArgumentException e) {
        Map<String, Object> body = new LinkedHashMap<>();
        body.put("error", e.getMessage());
        return ResponseEntity.status(HttpStatus.BAD_REQUEST).body(body);
    }

    static class ForbiddenException extends RuntimeException {
        ForbiddenException(String message) {
            super(message);
        }
    }
}
