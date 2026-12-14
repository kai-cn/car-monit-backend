package com.ruoyi.dws.worker.core;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.support.SchemaGuard;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;

import java.lang.management.ManagementFactory;
import java.net.InetAddress;
import java.util.UUID;

/**
 * 单写入者 fencing：数据库行锁，不是 JVM 锁、不是"我以为是单副本"。
 *
 * <p>为什么必须有它：M5-B 的验收是"单写入者"。副本数 ≥2 是常态（滚动发布、HPA），
 * 而 {@code DELETE + INSERT} 同一 {@code stat_date} 并发执行会互相删掉对方刚写的数据——
 * 结果不是报错，是**静默少数据**。API 进程时代靠 {@code @LeaderOnly} 选主，
 * 迁到独立进程后选主组件不再可用，所以把 fencing 下沉到目标库：谁能更新锁行，谁才能写。</p>
 *
 * <p><b>时间基准用数据库的 {@code now()}，不用本机时钟。</b>多副本的时钟漂移是常态
 * （容器节点 NTP 不同步），用本机时间算 TTL 会让"锁已过期"这件事在不同实例上
 * 得出不同结论——那等于没有锁。</p>
 *
 * <p>锁表按 {@code lock_key} 分行，所以三个作业可以并行，但同一个作业全局串行。</p>
 */
@Component
public class SingleWriterLock {

    private static final Logger log = LoggerFactory.getLogger(SingleWriterLock.class);

    private static final String TABLE = "dws_worker_lock";

    private final JdbcTemplate targetJdbc;
    private final DwsWorkerProperties properties;
    private final String schema;
    private final String owner;
    private volatile boolean tableReady = false;

    public SingleWriterLock(@Qualifier("targetJdbc") JdbcTemplate targetJdbc,
                            DwsWorkerProperties properties) {
        this.targetJdbc = targetJdbc;
        this.properties = properties;
        this.schema = SchemaGuard.require(properties.getWorker().getSchema());
        this.owner = buildOwner();
    }

    private static String buildOwner() {
        String host;
        try {
            host = InetAddress.getLocalHost().getHostName();
        } catch (Exception e) {
            host = "unknown-host";
        }
        String pid = ManagementFactory.getRuntimeMXBean().getName();
        return host + "/" + pid + "/" + UUID.randomUUID().toString().substring(0, 8);
    }

    public String owner() {
        return owner;
    }

    /**
     * 尝试获取锁。返回 false 表示别的实例正在执行——调用方必须**放弃本次执行**，
     * 不能"等一会儿再试"（定时任务下一轮自然会试）。
     */
    public boolean tryAcquire(String jobKey) {
        if (!properties.getWorker().getLock().isEnabled()) {
            // 显式关闭时只允许单副本部署；健康检查会把这个状态报出来。
            return true;
        }
        ensureTable();
        int ttl = Math.max(30, properties.getWorker().getLock().getTtlSeconds());
        int updated = targetJdbc.update(
                "UPDATE " + schema + "." + TABLE
                        + " SET owner = ?, acquired_at = now(),"
                        + "     expires_at = now() + cast(? as integer) * interval '1 second'"
                        + " WHERE lock_key = ? AND (expires_at <= now() OR owner = ?)",
                owner, ttl, jobKey, owner);
        if (updated == 1) {
            log.debug("[dws-lock] 已获取 {} owner={}", jobKey, owner);
            return true;
        }
        try {
            targetJdbc.update(
                    "INSERT INTO " + schema + "." + TABLE
                            + " (lock_key, owner, acquired_at, expires_at)"
                            + " VALUES (?, ?, now(), now() + cast(? as integer) * interval '1 second')",
                    jobKey, owner, ttl);
            log.debug("[dws-lock] 首次插入并持有 {} owner={}", jobKey, owner);
            return true;
        } catch (DuplicateKeyException e) {
            String holder = currentOwner(jobKey);
            log.info("[dws-lock] {} 被 {} 持有，本次跳过", jobKey, holder);
            return false;
        }
    }

    public void release(String jobKey) {
        if (!properties.getWorker().getLock().isEnabled()) {
            return;
        }
        try {
            targetJdbc.update("DELETE FROM " + schema + "." + TABLE
                    + " WHERE lock_key = ? AND owner = ?", jobKey, owner);
        } catch (Exception e) {
            // 释放失败不能吞掉：锁会在 TTL 后自然过期，但必须留痕。
            log.warn("[dws-lock] 释放 {} 失败（{}），将在 {} s 后自动过期",
                    jobKey, e.getMessage(), properties.getWorker().getLock().getTtlSeconds());
        }
    }

    public String currentOwner(String jobKey) {
        try {
            return targetJdbc.queryForObject("SELECT owner FROM " + schema + "." + TABLE
                    + " WHERE lock_key = ?", String.class, jobKey);
        } catch (Exception e) {
            return "unknown";
        }
    }

    private void ensureTable() {
        if (tableReady) {
            return;
        }
        synchronized (this) {
            if (tableReady) {
                return;
            }
            targetJdbc.execute("CREATE TABLE IF NOT EXISTS " + schema + "." + TABLE + " ("
                    + " lock_key varchar(64) NOT NULL PRIMARY KEY,"
                    + " owner varchar(128) NOT NULL,"
                    + " acquired_at timestamptz NOT NULL,"
                    + " expires_at timestamptz NOT NULL)");
            tableReady = true;
        }
    }
}
