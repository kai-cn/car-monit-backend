package com.ruoyi.dws.worker.support;

import java.sql.Date;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.Arrays;
import java.util.List;

/**
 * 时间口径：统一 Asia/Shanghai。
 *
 * <p>与 API 侧 {@code TrafficTimeUtils} 保持逐字一致的语义，但不复制它的异常类型——
 * worker 不依赖 pro-business-api，独立部署单元不能反向依赖被替代的进程。</p>
 *
 * <p><b>为什么不能直接 {@code new Timestamp(millis)}</b>：那依赖 JVM 默认时区。
 * 容器默认 UTC 时，绑定到 GaussDB 的 {@code timestamp without time zone} 会整体偏 8 小时；
 * 而 DWS 的 {@code stat_date} 是按上海日历日切的，偏 8 小时会让 00:00–08:00 的数据
 * 落到前一天——这类错误不会报错，只会让日报表静默错位。</p>
 */
public final class TimeUtils {

    public static final ZoneId ZONE = ZoneId.of("Asia/Shanghai");

    private static final List<DateTimeFormatter> DATE_TIME_FORMATS = Arrays.asList(
            DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss"),
            DateTimeFormatter.ofPattern("yyyy-MM-dd'T'HH:mm:ss"),
            DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm"),
            DateTimeFormatter.ISO_LOCAL_DATE_TIME
    );

    private TimeUtils() {
    }

    /** epoch millis -> JDBC timestamp（按上海本地时间解释）。 */
    public static Timestamp toDbTimestamp(long millis) {
        return Timestamp.valueOf(LocalDateTime.ofInstant(Instant.ofEpochMilli(millis), ZONE));
    }

    /** epoch millis -> JDBC date（按上海日历日）。 */
    public static Date toDbDate(long millis) {
        return Date.valueOf(LocalDateTime.ofInstant(Instant.ofEpochMilli(millis), ZONE).toLocalDate());
    }

    /**
     * 解析时间字符串；纯数字按 epoch millis，仅日期时按 {@code endOfDay} 取当天边界。
     */
    public static long parse(String value, boolean endOfDay) {
        if (value == null || value.trim().isEmpty()) {
            throw new IllegalArgumentException("时间不能为空");
        }
        String s = value.trim();
        if (s.matches("\\d{10,13}")) {
            long v = Long.parseLong(s);
            return s.length() == 10 ? v * 1000L : v;
        }
        for (DateTimeFormatter f : DATE_TIME_FORMATS) {
            try {
                return LocalDateTime.parse(s, f).atZone(ZONE).toInstant().toEpochMilli();
            } catch (Exception ignored) {
                // 尝试下一个格式
            }
        }
        LocalDate date;
        try {
            date = LocalDate.parse(s);
        } catch (Exception e) {
            throw new IllegalArgumentException("无法解析时间: " + value
                    + "，支持 yyyy-MM-dd HH:mm:ss / yyyy-MM-dd / epoch millis");
        }
        LocalDateTime dt = endOfDay ? date.atTime(23, 59, 59, 999_000_000) : date.atStartOfDay();
        return dt.atZone(ZONE).toInstant().toEpochMilli();
    }

    public static String format(long millis) {
        return LocalDateTime.ofInstant(Instant.ofEpochMilli(millis), ZONE)
                .format(DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss"));
    }
}
