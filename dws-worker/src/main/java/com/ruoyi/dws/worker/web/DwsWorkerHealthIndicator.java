package com.ruoyi.dws.worker.web;

import com.ruoyi.dws.worker.job.JobStateRegistry;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.boot.health.contributor.Health;
import org.springframework.boot.health.contributor.HealthIndicator;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;

/**
 * /actuator/health：目标库可达 + 各作业最近一次结果。
 *
 * <p>目标库不可达直接 DOWN（worker 的唯一职责就是写它，写不了等于没工作）；
 * 单个作业最近一次失败报 DEGRADED 而不是 DOWN——作业失败通常是源库/数据问题，
 * 让 k8s 重启进程既解决不了问题，还会把"上一轮成功的时间"这个线索弄丢。</p>
 */
@Component
public class DwsWorkerHealthIndicator implements HealthIndicator {

    private final JdbcTemplate targetJdbc;
    private final JobStateRegistry registry;

    public DwsWorkerHealthIndicator(@Qualifier("targetJdbc") JdbcTemplate targetJdbc,
                                    JobStateRegistry registry) {
        this.targetJdbc = targetJdbc;
        this.registry = registry;
    }

    @Override
    public Health health() {
        Health.Builder builder;
        try {
            targetJdbc.queryForObject("SELECT 1", Integer.class);
            builder = Health.up();
        } catch (Exception e) {
            return Health.down()
                    .withDetail("target", "unreachable")
                    .withDetail("error", e.getMessage())
                    .build();
        }
        builder.withDetail("jobs", registry.snapshot());
        if (registry.hasFailures()) {
            return builder.status(new org.springframework.boot.health.contributor.Status("DEGRADED")).build();
        }
        return builder.build();
    }
}
