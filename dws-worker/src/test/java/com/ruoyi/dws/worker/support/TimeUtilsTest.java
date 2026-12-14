package com.ruoyi.dws.worker.support;

import org.junit.jupiter.api.Test;

import java.sql.Timestamp;
import java.time.LocalDateTime;

import static org.junit.jupiter.api.Assertions.assertEquals;

/**
 * 时区口径的回归测试。
 *
 * <p>这些断言在 UTC 容器里跑也必须过：{@code new Timestamp(millis)} 会随 JVM 默认时区变化，
 * 而 DWS 的 stat_date 是按上海日历日切的。用固定 epoch 值钉住"与 JVM 时区无关"。</p>
 */
class TimeUtilsTest {

    /** 2026-12-14 10:00:00 +08:00 */
    private static final long MILLIS = 1797213600000L;

    @Test
    void toDbTimestampUsesShanghaiRegardlessOfJvmZone() {
        Timestamp ts = TimeUtils.toDbTimestamp(MILLIS);
        assertEquals(Timestamp.valueOf(LocalDateTime.of(2026, 12, 14, 10, 0, 0)), ts);
    }

    @Test
    void toDbDateUsesShanghaiCalendarDay() {
        // 2026-12-13 23:30 UTC == 2026-12-14 07:30 上海；按 UTC 切会落到 13 号
        long utcLateNight = 1797204600000L;
        assertEquals("2026-12-14", TimeUtils.toDbDate(utcLateNight).toString());
    }

    @Test
    void parsesDateOnlyWithEndOfDay() {
        long start = TimeUtils.parse("2026-12-14", false);
        long end = TimeUtils.parse("2026-12-14", true);
        assertEquals("2026-12-14 00:00:00", TimeUtils.format(start));
        assertEquals("2026-12-14 23:59:59", TimeUtils.format(end));
    }

    @Test
    void parsesEpochSecondsAndMillis() {
        assertEquals(MILLIS, TimeUtils.parse(String.valueOf(MILLIS), false));
        assertEquals(MILLIS, TimeUtils.parse(String.valueOf(MILLIS / 1000), false));
    }
}
