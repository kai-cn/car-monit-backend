package com.ruoyi.common.id;

/**
 * 统一 64 位雪花 ID 生成器（Java 8 兼容版）。
 *
 * <p>布局与 API / Python / Flink 保持一致：
 * 1 bit 符号(0) | 41 bit 毫秒（相对 2024-01-01T00:00:00Z）| 10 bit worker_id | 12 bit 序列。</p>
 *
 * <p>线程安全、同毫秒单调；序列溢出逻辑时间 +1ms；时钟回拨超过容忍阈值 fail-closed。</p>
 */
public final class SnowflakeIdGenerator {

    /** 2024-01-01T00:00:00Z */
    public static final long EPOCH_MS = 1_704_067_200_000L;
    public static final int WORKER_ID_BITS = 10;
    public static final int SEQUENCE_BITS = 12;
    public static final int MAX_WORKER_ID = (1 << WORKER_ID_BITS) - 1;
    public static final int MAX_SEQUENCE = (1 << SEQUENCE_BITS) - 1;
    public static final int WORKER_ID_SHIFT = SEQUENCE_BITS;
    public static final int TIMESTAMP_SHIFT = WORKER_ID_BITS + SEQUENCE_BITS;
    public static final long MAX_TIME_DELTA = (1L << 41) - 1;
    public static final int DEFAULT_MAX_BACKWARDS_MS = 5;

    /** 时钟回拨超过容忍阈值，拒绝发号。 */
    public static final class ClockBackwardsException extends IllegalStateException {
        private static final long serialVersionUID = 1L;

        public ClockBackwardsException(String message) {
            super(message);
        }
    }

    /** 解码结果。 */
    public static final class Decoded {
        private final long timestampMs;
        private final int workerId;
        private final int sequence;

        public Decoded(long timestampMs, int workerId, int sequence) {
            this.timestampMs = timestampMs;
            this.workerId = workerId;
            this.sequence = sequence;
        }

        public long getTimestampMs() {
            return timestampMs;
        }

        public int getWorkerId() {
            return workerId;
        }

        public int getSequence() {
            return sequence;
        }
    }

    private final int workerId;
    private final long epochMs;
    private final int maxBackwardsMs;
    private final java.util.function.LongSupplier clock;
    private long lastMs;
    private int sequence;

    public SnowflakeIdGenerator(int workerId) {
        this(workerId, EPOCH_MS, DEFAULT_MAX_BACKWARDS_MS, null, 0L);
    }

    public SnowflakeIdGenerator(int workerId, long epochMs, int maxBackwardsMs,
                                java.util.function.LongSupplier clock, long lastTimestampMs) {
        if (workerId < 0 || workerId > MAX_WORKER_ID) {
            throw new IllegalArgumentException("worker_id 必须在 0.." + MAX_WORKER_ID + " 之间，实际 " + workerId);
        }
        if (epochMs < 0) {
            throw new IllegalArgumentException("epochMs 不能为负");
        }
        if (maxBackwardsMs < 0) {
            throw new IllegalArgumentException("maxBackwardsMs 不能为负");
        }
        if (lastTimestampMs < 0) {
            throw new IllegalArgumentException("lastTimestampMs 不能为负");
        }
        this.workerId = workerId;
        this.epochMs = epochMs;
        this.maxBackwardsMs = maxBackwardsMs;
        this.clock = clock == null ? new java.util.function.LongSupplier() {
            @Override
            public long getAsLong() {
                return System.currentTimeMillis();
            }
        } : clock;
        this.lastMs = lastTimestampMs;
        this.sequence = lastTimestampMs > 0 ? MAX_SEQUENCE : 0;
    }

    public synchronized long nextId() {
        long now = clock.getAsLong();
        if (now < lastMs) {
            long backwards = lastMs - now;
            if (backwards > maxBackwardsMs) {
                throw new ClockBackwardsException(
                        "检测到时钟回拨 " + backwards + " ms（超过容忍阈值 " + maxBackwardsMs + " ms）");
            }
            now = lastMs;
        }
        if (now == lastMs) {
            sequence = (sequence + 1) & MAX_SEQUENCE;
            if (sequence == 0) {
                now = waitNextMillis(lastMs);
            }
        } else {
            sequence = 0;
        }
        long delta = now - epochMs;
        if (delta < 0 || delta > MAX_TIME_DELTA) {
            throw new IllegalStateException("时间戳超出 41 位范围: " + now);
        }
        lastMs = now;
        return (delta << TIMESTAMP_SHIFT) | ((long) workerId << WORKER_ID_SHIFT) | (long) sequence;
    }

    private long waitNextMillis(long last) {
        long now = clock.getAsLong();
        while (now <= last) {
            Thread.yield();
            now = clock.getAsLong();
        }
        return now;
    }

    public int getWorkerId() {
        return workerId;
    }

    public static Decoded decode(long id) {
        long delta = id >>> TIMESTAMP_SHIFT;
        int worker = (int) ((id >>> WORKER_ID_SHIFT) & MAX_WORKER_ID);
        int seq = (int) (id & MAX_SEQUENCE);
        return new Decoded(delta + EPOCH_MS, worker, seq);
    }
}
