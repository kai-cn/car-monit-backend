package com.ruoyi.dws.worker.job;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/**
 * 三个作业的定时入口。
 *
 * <p>只用 {@code @Scheduled(fixedDelay)}，不引 XXL-Job/Quartz：worker 是**无状态副本**，
 * 调度器再引一套选主只会和数据库锁打架。多副本时每个副本都会到点触发，
 * 由 {@link JobExecutor} 的数据库锁决出唯一执行者——被挡下的副本什么都不做，
 * 这是"多副本安全"而不是"调度失败"。</p>
 */
@Component
public class JobScheduler {

    private static final Logger log = LoggerFactory.getLogger(JobScheduler.class);

    private final DwsWorkerProperties properties;
    private final JobExecutor executor;
    private final DwsAggregateJob aggregateJob;
    private final CarWarningSyncJob carWarningSyncJob;
    private final PlateColorDictJob plateColorDictJob;

    public JobScheduler(DwsWorkerProperties properties, JobExecutor executor,
                        DwsAggregateJob aggregateJob, CarWarningSyncJob carWarningSyncJob,
                        PlateColorDictJob plateColorDictJob) {
        this.properties = properties;
        this.executor = executor;
        this.aggregateJob = aggregateJob;
        this.carWarningSyncJob = carWarningSyncJob;
        this.plateColorDictJob = plateColorDictJob;
    }

    @Scheduled(initialDelayString = "${dws.worker.jobs.aggregate.initial-delay-ms:15000}",
            fixedDelayString = "${dws.worker.jobs.aggregate.interval-ms:600000}")
    public void aggregate() {
        DwsWorkerProperties.Aggregate config = properties.getWorker().getJobs().getAggregate();
        if (!config.isEnabled()) {
            return;
        }
        long[] window = aggregateJob.defaultWindow(config.getLookbackDays());
        try {
            executor.run("aggregate", () -> aggregateJob.run(window[0], window[1]));
        } catch (JobBusyException e) {
            log.info("[dws-job] aggregate 本轮跳过：{}", e.getMessage());
        } catch (Exception e) {
            log.error("[dws-job] aggregate 失败: {}", e.getMessage());
        }
    }

    @Scheduled(initialDelayString = "${dws.worker.jobs.car-warning.initial-delay-ms:30000}",
            fixedDelayString = "${dws.worker.jobs.car-warning.interval-ms:30000}")
    public void carWarning() {
        if (!properties.getWorker().getJobs().getCarWarning().isEnabled()) {
            return;
        }
        try {
            executor.run("car-warning", () -> carWarningSyncJob.run(null, null));
        } catch (JobBusyException e) {
            log.info("[dws-job] car-warning 本轮跳过：{}", e.getMessage());
        } catch (Exception e) {
            log.error("[dws-job] car-warning 失败: {}", e.getMessage());
        }
    }

    @Scheduled(initialDelayString = "${dws.worker.jobs.plate-color.initial-delay-ms:5000}",
            fixedDelayString = "${dws.worker.jobs.plate-color.interval-ms:300000}")
    public void plateColor() {
        if (!properties.getWorker().getJobs().getPlateColor().isEnabled()) {
            return;
        }
        try {
            executor.run("plate-color", plateColorDictJob::run);
        } catch (JobBusyException e) {
            log.info("[dws-job] plate-color 本轮跳过：{}", e.getMessage());
        } catch (Exception e) {
            log.error("[dws-job] plate-color 失败: {}", e.getMessage());
        }
    }
}
