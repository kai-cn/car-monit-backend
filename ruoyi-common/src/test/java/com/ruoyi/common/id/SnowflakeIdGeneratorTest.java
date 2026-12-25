package com.ruoyi.common.id;

import org.junit.jupiter.api.Test;

import java.util.HashSet;
import java.util.Set;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicLong;
import java.util.function.LongSupplier;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

class SnowflakeIdGeneratorTest {

    @Test
    void layoutMatchesUnifiedSpec() {
        AtomicLong clock = new AtomicLong(1_735_689_600_000L);
        SnowflakeIdGenerator gen = new SnowflakeIdGenerator(7, SnowflakeIdGenerator.EPOCH_MS,
                SnowflakeIdGenerator.DEFAULT_MAX_BACKWARDS_MS, clock::get, 0L);
        long id = gen.nextId();
        SnowflakeIdGenerator.Decoded d = SnowflakeIdGenerator.decode(id);
        assertEquals(1_735_689_600_000L, d.getTimestampMs());
        assertEquals(7, d.getWorkerId());
        assertEquals(0, d.getSequence());
        assertEquals(0L, id >>> 63);
    }

    @Test
    void sequenceIncrementsAndOverflowsIntoNextMillis() {
        final long base = 1_735_689_600_000L;
        final AtomicInteger calls = new AtomicInteger();
        // 前 4097 次读时钟返回同一毫秒，之后推进 1ms，避免测试死循环
        LongSupplier clock = new LongSupplier() {
            @Override
            public long getAsLong() {
                return calls.incrementAndGet() <= 4097 ? base : base + 1;
            }
        };
        SnowflakeIdGenerator gen = new SnowflakeIdGenerator(1, SnowflakeIdGenerator.EPOCH_MS,
                SnowflakeIdGenerator.DEFAULT_MAX_BACKWARDS_MS, clock, 0L);
        Set<Long> ids = new HashSet<Long>();
        long first = gen.nextId();
        ids.add(first);
        long prev = first;
        for (int i = 1; i <= SnowflakeIdGenerator.MAX_SEQUENCE; i++) {
            long id = gen.nextId();
            assertTrue(id > prev, "同毫秒内 ID 必须严格递增");
            ids.add(id);
            prev = id;
        }
        assertEquals(SnowflakeIdGenerator.MAX_SEQUENCE + 1, ids.size());
        long overflow = gen.nextId();
        SnowflakeIdGenerator.Decoded d = SnowflakeIdGenerator.decode(overflow);
        assertEquals(base + 1, d.getTimestampMs());
        assertEquals(0, d.getSequence());
        assertTrue(overflow > prev);
    }

    @Test
    void smallClockBackwardsWithinToleranceWaits() {
        AtomicLong clock = new AtomicLong(1_735_689_600_100L);
        SnowflakeIdGenerator gen = new SnowflakeIdGenerator(1, SnowflakeIdGenerator.EPOCH_MS,
                SnowflakeIdGenerator.DEFAULT_MAX_BACKWARDS_MS, clock::get, 0L);
        long id1 = gen.nextId();
        clock.addAndGet(-3);
        long id2 = gen.nextId();
        assertTrue(id2 > id1);
    }

    @Test
    void largeClockBackwardsFailsClosed() {
        AtomicLong clock = new AtomicLong(1_735_689_600_100L);
        SnowflakeIdGenerator gen = new SnowflakeIdGenerator(1, SnowflakeIdGenerator.EPOCH_MS,
                SnowflakeIdGenerator.DEFAULT_MAX_BACKWARDS_MS, clock::get, 0L);
        gen.nextId();
        clock.addAndGet(-100);
        assertThrows(SnowflakeIdGenerator.ClockBackwardsException.class, gen::nextId);
    }

    @Test
    void workerIdRangeValidated() {
        assertThrows(IllegalArgumentException.class, () -> new SnowflakeIdGenerator(-1));
        assertThrows(IllegalArgumentException.class, () -> new SnowflakeIdGenerator(1024));
        new SnowflakeIdGenerator(1023);
    }
}
