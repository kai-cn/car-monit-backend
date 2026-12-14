package com.ruoyi.dws.worker.job;

import com.fasterxml.jackson.core.JsonProcessingException;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.support.SchemaGuard;
import com.ruoyi.dws.worker.support.TimeUtils;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;

import java.sql.Timestamp;
import java.text.SimpleDateFormat;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.Date;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.TimeUnit;

/**
 * car_warning_info 变更采集：MySQL → {@code search_sync_outbox}（GaussDB）。
 *
 * <p>从 API 进程迁出的第二个 MySQL 读点。**为什么它也必须迁**：M5-B 的验收是
 * "API 无 MySQL 连接"，只迁 DWS ETL 而留着它，API 进程照样要连 carmonitdb，
 * 验收就是假的。迁走后 API 只保留 outbox relay（读 GaussDB、发 Kafka），
 * 与 MySQL 彻底解耦。</p>
 *
 * <p><b>水位改成复合游标 {@code (update_time, id)}</b>：原实现用
 * {@code update_time >= 水位} 推进，水位取"本批最大 update_time"，
 * 于是下一批必然把边界那一行再取一次——每轮都重复投递最后一条。
 * ES 侧按 {@code _id} 幂等所以没炸，但 outbox 会持续膨胀、对账永远差几条。
 * 现在用 {@code (update_time, id) > (水位时间, 水位id)}，checkpoint 的
 * {@code last_event_id} 列终于被用上了（建表时就留了这一列，一直没人写）。</p>
 *
 * <p>语义与 API 侧其余部分一致：{@code del_flag=1} 记删除事件，payload 为整行 JSON；
 * 水位先 UPDATE 再 INSERT（openGauss 3.0 不支持 ON CONFLICT）。</p>
 */
@Component
public class CarWarningSyncJob {

    private static final Logger log = LoggerFactory.getLogger(CarWarningSyncJob.class);

    /** outbox 与 checkpoint 里的表名标识，必须与消费者约定一致，不能跟着 schema 变。 */
    private static final String TABLE_NAME = "carmonitdb.car_warning_info";

    private final JdbcTemplate sourceJdbc;
    private final JdbcTemplate targetJdbc;
    private final DwsWorkerProperties properties;
    private final String schema;
    private final ObjectMapper objectMapper = new ObjectMapper();

    public CarWarningSyncJob(@Qualifier("sourceJdbc") JdbcTemplate sourceJdbc,
                             @Qualifier("targetJdbc") JdbcTemplate targetJdbc,
                             DwsWorkerProperties properties) {
        this.sourceJdbc = sourceJdbc;
        this.targetJdbc = targetJdbc;
        this.properties = properties;
        this.schema = SchemaGuard.require(properties.getWorker().getSchema());
    }

    /**
     * @param startMillis 显式起点；为 null 时读水位（无水位则按 lookbackDays 回看）
     * @param endMillis   显式终点；为 null 时取当前时间
     */
    public Map<String, Object> run(Long startMillis, Long endMillis) {
        long t0 = System.currentTimeMillis();
        Timestamp now = TimeUtils.toDbTimestamp(endMillis == null ? System.currentTimeMillis() : endMillis);

        Watermark cursor;
        if (startMillis == null) {
            cursor = loadWatermark();
        } else {
            cursor = new Watermark(TimeUtils.toDbTimestamp(startMillis), 0L);
        }
        if (cursor == null) {
            int lookback = Math.max(1, properties.getWorker().getJobs().getCarWarning().getLookbackDays());
            cursor = new Watermark(TimeUtils.toDbTimestamp(
                    System.currentTimeMillis() - TimeUnit.DAYS.toMillis(lookback)), 0L);
        }
        int batchSize = Math.max(1, properties.getWorker().getJobs().getCarWarning().getBatchSize());

        List<Map<String, Object>> rows = sourceJdbc.queryForList(
                "SELECT t.*, c.plate_color AS plate_color, c.escaped_type AS escaped_type, "
                        + "c.escaped_amount AS escaped_amount "
                        + "FROM car_warning_info t "
                        + "LEFT JOIN car_info c ON c.id = t.car_id AND c.del_flag = '0' "
                        + "WHERE (t.update_time > ? OR (t.update_time = ? AND t.id > ?)) "
                        + "  AND t.update_time < ? "
                        + "ORDER BY t.update_time, t.id LIMIT ?",
                cursor.time, cursor.time, cursor.id, now, batchSize);

        List<Object[]> outboxArgs = new ArrayList<>();
        Timestamp maxTime = cursor.time;
        long maxId = cursor.id;
        for (Map<String, Object> row : rows) {
            Object id = row.get("id");
            if (id == null) {
                continue;
            }
            long rowId = ((Number) id).longValue();
            Timestamp updateTime = toTimestamp(row.get("update_time"));
            if (updateTime == null) {
                updateTime = toTimestamp(row.get("gantry_time"));
            }
            if (updateTime == null) {
                updateTime = now;
            }
            if (updateTime.after(maxTime) || (updateTime.equals(maxTime) && rowId > maxId)) {
                maxTime = updateTime;
                maxId = rowId;
            }
            String op = "1".equals(String.valueOf(row.get("del_flag"))) ? "D" : "I";
            outboxArgs.add(new Object[]{
                    UUID.randomUUID().toString().replace("-", ""),
                    TABLE_NAME,
                    String.valueOf(rowId),
                    op,
                    updateTime,
                    toJson(row)
            });
        }

        if (!outboxArgs.isEmpty()) {
            targetJdbc.batchUpdate("INSERT INTO " + schema + ".search_sync_outbox "
                    + "(event_id, table_name, pk, op, event_time, payload, status) "
                    + "VALUES (?, ?, ?, ?, ?, ?, 'PENDING')", outboxArgs);
            saveWatermark(maxTime, maxId);
        }

        Map<String, Object> result = new LinkedHashMap<>();
        result.put("fetched", rows.size());
        result.put("outboxInserted", outboxArgs.size());
        result.put("watermarkFrom", TimeUtils.format(cursor.time.getTime()) + "#" + cursor.id);
        result.put("watermarkTo", TimeUtils.format(maxTime.getTime()) + "#" + maxId);
        result.put("costMs", System.currentTimeMillis() - t0);
        return result;
    }

    /**
     * payload 用 Jackson 而不是 fastjson2：worker 不引额外依赖。
     * <b>时间必须转成字符串</b>——Jackson 默认把 Date 写成 epoch millis，
     * 而下游 {@code EsBulkIndexer.toMillis} 对数字按"已经是毫秒"处理，
     * 数字与字符串两种形态它都认；但 epoch 数字落进 ES 的 dynamic mapping 后
     * 与历史索引的 date 类型冲突，会整批 bulk 失败。统一成
     * {@code yyyy-MM-dd HH:mm:ss} 与 API 侧 fastjson2 的输出保持一致。
     */
    private String toJson(Map<String, Object> row) {
        Map<String, Object> normalized = new LinkedHashMap<>();
        SimpleDateFormat format = new SimpleDateFormat("yyyy-MM-dd HH:mm:ss");
        format.setTimeZone(java.util.TimeZone.getTimeZone(TimeUtils.ZONE));
        for (Map.Entry<String, Object> entry : row.entrySet()) {
            Object value = entry.getValue();
            if (value instanceof Date) {
                normalized.put(entry.getKey(), format.format((Date) value));
            } else if (value instanceof LocalDateTime) {
                // mysql-connector-j 8.x 把 DATETIME 读成 LocalDateTime，不是 java.sql.Timestamp。
                // 不处理这一支时 Jackson 直接抛 InvalidDefinitionException（缺 jsr310 模块），
                // 整个作业 500 —— 这是 e2e 抓到的真实缺陷，不是"加个依赖"就能糊过去的：
                // 加了模块 Jackson 会写成 ISO 的 "2026-12-14T18:02:00"，与历史索引里
                // "yyyy-MM-dd HH:mm:ss" 的形态不一致，所以这里显式格式化。
                normalized.put(entry.getKey(), ((LocalDateTime) value)
                        .format(java.time.format.DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss")));
            } else if (value instanceof LocalDate) {
                normalized.put(entry.getKey(), value.toString());
            } else if (value instanceof byte[]) {
                normalized.put(entry.getKey(), java.util.Base64.getEncoder().encodeToString((byte[]) value));
            } else {
                normalized.put(entry.getKey(), value);
            }
        }
        try {
            return objectMapper.writeValueAsString(normalized);
        } catch (JsonProcessingException e) {
            throw new IllegalStateException("payload 序列化失败: " + e.getMessage(), e);
        }
    }

    private Watermark loadWatermark() {
        try {
            List<Map<String, Object>> rows = targetJdbc.queryForList(
                    "SELECT last_event_time, last_event_id FROM " + schema
                            + ".search_sync_checkpoint WHERE table_name = ?", TABLE_NAME);
            if (rows.isEmpty()) {
                return null;
            }
            Map<String, Object> row = rows.get(0);
            Timestamp time = toTimestamp(row.get("last_event_time"));
            if (time == null) {
                return null;
            }
            long id = parseId(row.get("last_event_id"));
            return new Watermark(time, id);
        } catch (Exception e) {
            log.debug("[dws-job] 读取水位失败（视为首次运行）: {}", e.getMessage());
            return null;
        }
    }

    private long parseId(Object value) {
        if (value == null) {
            return 0L;
        }
        try {
            return Long.parseLong(String.valueOf(value).trim());
        } catch (NumberFormatException e) {
            return 0L;
        }
    }

    private void saveWatermark(Timestamp time, long id) {
        int updated = targetJdbc.update("UPDATE " + schema + ".search_sync_checkpoint "
                        + "SET last_event_time = ?, last_event_id = ?, updated_at = now() WHERE table_name = ?",
                time, String.valueOf(id), TABLE_NAME);
        if (updated == 0) {
            targetJdbc.update("INSERT INTO " + schema + ".search_sync_checkpoint "
                            + "(table_name, last_event_id, last_event_time, updated_at) "
                            + "VALUES (?, ?, ?, now())",
                    TABLE_NAME, String.valueOf(id), time);
        }
    }

    private Timestamp toTimestamp(Object value) {
        if (value instanceof Timestamp) {
            return (Timestamp) value;
        }
        if (value instanceof LocalDateTime) {
            // 同上：MySQL DATETIME 走 JDBC 4.2 是 LocalDateTime。漏了这一支会让
            // updateTime 全部退化成 now()，水位永远停在"当前时间"，下一轮直接漏数据。
            return Timestamp.valueOf((LocalDateTime) value);
        }
        if (value instanceof LocalDate) {
            return Timestamp.valueOf(((LocalDate) value).atStartOfDay());
        }
        if (value instanceof Date) {
            return TimeUtils.toDbTimestamp(((Date) value).getTime());
        }
        return null;
    }

    /** 复合游标：同一 update_time 上可能有多行，只靠时间会漏/重。 */
    private static final class Watermark {
        private final Timestamp time;
        private final long id;

        private Watermark(Timestamp time, long id) {
            this.time = time;
            this.id = id;
        }
    }
}
