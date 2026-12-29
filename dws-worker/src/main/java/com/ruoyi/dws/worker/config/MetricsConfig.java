package com.ruoyi.dws.worker.config;

import com.ruoyi.dws.worker.job.JobStateRegistry;
import io.micrometer.core.instrument.Gauge;
import io.micrometer.core.instrument.MeterRegistry;
import org.springframework.context.annotation.Configuration;

import jakarta.annotation.PostConstruct;
import java.util.Arrays;
import java.util.List;

/**
 * 指标：每次运行计数（在 {@code JobExecutor} 里打点）+ 每个作业"最后一次成功"的时间戳。
 *
 * <p>{@code dws_job_last_success_timestamp_seconds} 是最有用的一个：
 * 进程活着、health 也 UP，但作业连续失败时，只有"上次成功是多久以前"能报警。
 * 用 0 表示从未成功——0 是 1970 年，任何"超过 1 小时未成功"的规则都会立刻命中。</p>
 */
@Configuration
public class MetricsConfig {

    private static final List<String> JOBS = Arrays.asList("aggregate", "car-warning", "plate-color");

    private final MeterRegistry meterRegistry;
    private final JobStateRegistry registry;

    public MetricsConfig(MeterRegistry meterRegistry, JobStateRegistry registry) {
        this.meterRegistry = meterRegistry;
        this.registry = registry;
    }

    @PostConstruct
    public void registerGauges() {
        for (final String job : JOBS) {
            Gauge.builder("dws_job_last_success_timestamp_seconds", registry,
                            r -> {
                                Long millis = r.lastSuccessMillis(job);
                                return millis == null ? 0.0 : millis / 1000.0;
                            })
                    .tag("job", job)
                    .description("最后一次成功完成的 Unix 时间戳（秒），0 表示从未成功")
                    .register(meterRegistry);
        }
    }
}
