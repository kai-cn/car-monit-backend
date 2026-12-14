package com.ruoyi.dws.worker.web;

import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.LinkedHashMap;
import java.util.Map;

/**
 * 轻量探针：{@code GET /healthz}。
 *
 * <p>为什么不只用 /actuator/health：k8s 探针不应该依赖 actuator 的端点暴露配置，
 * 也不应该因为某个 HealthIndicator 变 DEGRADED 就被重启。这里只回答
 * "进程活着、目标库连得上"，其余细节留给 /actuator/health。</p>
 */
@RestController
public class HealthController {

    private final JdbcTemplate targetJdbc;

    public HealthController(@Qualifier("targetJdbc") JdbcTemplate targetJdbc) {
        this.targetJdbc = targetJdbc;
    }

    @GetMapping("/healthz")
    public Map<String, Object> healthz() {
        Map<String, Object> body = new LinkedHashMap<>();
        try {
            targetJdbc.queryForObject("SELECT 1", Integer.class);
            body.put("status", "UP");
        } catch (Exception e) {
            body.put("status", "DOWN");
            body.put("error", e.getMessage());
        }
        return body;
    }
}
