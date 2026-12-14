package com.ruoyi.dws.worker.config;

import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.stereotype.Component;

/**
 * dws-worker 全部配置。前缀 {@code dws}。
 *
 * <p>刻意不用 {@code traffic.bigscreen.etl.*}：那套配置属于 API 进程，
 * 迁写后 API 侧要整段删掉。共用配置键会让"API 还有没有 MySQL 连接"这件事
 * 变得靠人肉记忆——键还在，就总有人再把它接回去。</p>
 */
@Component
@ConfigurationProperties(prefix = "dws")
public class DwsWorkerProperties {

    private Worker worker = new Worker();
    private Endpoint source = new Endpoint();
    private Endpoint target = new Endpoint();

    public Worker getWorker() {
        return worker;
    }

    public void setWorker(Worker worker) {
        this.worker = worker;
    }

    public Endpoint getSource() {
        return source;
    }

    public void setSource(Endpoint source) {
        this.source = source;
    }

    public Endpoint getTarget() {
        return target;
    }

    public void setTarget(Endpoint target) {
        this.target = target;
    }

    public static class Worker {
        private String schema = "jl_data01";
        private Lock lock = new Lock();
        private Admin admin = new Admin();
        private Jobs jobs = new Jobs();

        public String getSchema() {
            return schema;
        }

        public void setSchema(String schema) {
            this.schema = schema;
        }

        public Lock getLock() {
            return lock;
        }

        public void setLock(Lock lock) {
            this.lock = lock;
        }

        public Admin getAdmin() {
            return admin;
        }

        public void setAdmin(Admin admin) {
            this.admin = admin;
        }

        public Jobs getJobs() {
            return jobs;
        }

        public void setJobs(Jobs jobs) {
            this.jobs = jobs;
        }
    }

    public static class Lock {
        private boolean enabled = true;
        private int ttlSeconds = 900;

        public boolean isEnabled() {
            return enabled;
        }

        public void setEnabled(boolean enabled) {
            this.enabled = enabled;
        }

        public int getTtlSeconds() {
            return ttlSeconds;
        }

        public void setTtlSeconds(int ttlSeconds) {
            this.ttlSeconds = ttlSeconds;
        }
    }

    public static class Admin {
        private String token = "";
        private boolean allowAnonymous = false;

        public String getToken() {
            return token;
        }

        public void setToken(String token) {
            this.token = token;
        }

        public boolean isAllowAnonymous() {
            return allowAnonymous;
        }

        public void setAllowAnonymous(boolean allowAnonymous) {
            this.allowAnonymous = allowAnonymous;
        }
    }

    public static class Jobs {
        private Aggregate aggregate = new Aggregate();
        private CarWarning carWarning = new CarWarning();
        private PlateColor plateColor = new PlateColor();

        public Aggregate getAggregate() {
            return aggregate;
        }

        public void setAggregate(Aggregate aggregate) {
            this.aggregate = aggregate;
        }

        public CarWarning getCarWarning() {
            return carWarning;
        }

        public void setCarWarning(CarWarning carWarning) {
            this.carWarning = carWarning;
        }

        public PlateColor getPlateColor() {
            return plateColor;
        }

        public void setPlateColor(PlateColor plateColor) {
            this.plateColor = plateColor;
        }
    }

    public static class Aggregate {
        private boolean enabled = true;
        private long intervalMs = 600000L;
        private int lookbackDays = 2;

        public boolean isEnabled() {
            return enabled;
        }

        public void setEnabled(boolean enabled) {
            this.enabled = enabled;
        }

        public long getIntervalMs() {
            return intervalMs;
        }

        public void setIntervalMs(long intervalMs) {
            this.intervalMs = intervalMs;
        }

        public int getLookbackDays() {
            return lookbackDays;
        }

        public void setLookbackDays(int lookbackDays) {
            this.lookbackDays = lookbackDays;
        }
    }

    public static class CarWarning {
        private boolean enabled = false;
        private long intervalMs = 30000L;
        private int lookbackDays = 7;
        private int batchSize = 500;

        public boolean isEnabled() {
            return enabled;
        }

        public void setEnabled(boolean enabled) {
            this.enabled = enabled;
        }

        public long getIntervalMs() {
            return intervalMs;
        }

        public void setIntervalMs(long intervalMs) {
            this.intervalMs = intervalMs;
        }

        public int getLookbackDays() {
            return lookbackDays;
        }

        public void setLookbackDays(int lookbackDays) {
            this.lookbackDays = lookbackDays;
        }

        public int getBatchSize() {
            return batchSize;
        }

        public void setBatchSize(int batchSize) {
            this.batchSize = batchSize;
        }
    }

    public static class PlateColor {
        private boolean enabled = true;
        private long intervalMs = 300000L;
        private String dictType = "plate_color";

        public boolean isEnabled() {
            return enabled;
        }

        public void setEnabled(boolean enabled) {
            this.enabled = enabled;
        }

        public long getIntervalMs() {
            return intervalMs;
        }

        public void setIntervalMs(long intervalMs) {
            this.intervalMs = intervalMs;
        }

        public String getDictType() {
            return dictType;
        }

        public void setDictType(String dictType) {
            this.dictType = dictType;
        }
    }

    public static class Endpoint {
        private String url;
        private String username;
        private String password;
        private int maximumPoolSize = 4;

        public String getUrl() {
            return url;
        }

        public void setUrl(String url) {
            this.url = url;
        }

        public String getUsername() {
            return username;
        }

        public void setUsername(String username) {
            this.username = username;
        }

        public String getPassword() {
            return password;
        }

        public void setPassword(String password) {
            this.password = password;
        }

        public int getMaximumPoolSize() {
            return maximumPoolSize;
        }

        public void setMaximumPoolSize(int maximumPoolSize) {
            this.maximumPoolSize = maximumPoolSize;
        }
    }
}
