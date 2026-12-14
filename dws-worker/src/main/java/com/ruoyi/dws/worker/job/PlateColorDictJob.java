package com.ruoyi.dws.worker.job;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.support.SchemaGuard;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;
import org.springframework.transaction.support.TransactionTemplate;

import java.sql.Timestamp;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * 车牌颜色字典同步：MySQL {@code sys_dict_type/sys_dict_data} → {@code dim_plate_color}。
 *
 * <p>第三个、也是最后一个 MySQL 读点。字典是"低频变更、高频读"的典型：
 * API 侧仍保留内存快照与 TTL 刷新，只是**数据源从 MySQL 换成 GaussDB**。
 * 这样 API 不连 MySQL，而字典的单一事实源仍在 carmonitdb，只是多了一跳同步。</p>
 *
 * <p>空结果不覆盖：源库字典被误删/查询失败时，保留目标库上一版，
 * 否则全站车牌颜色会在一瞬间集体变成"未知"。</p>
 */
@Component
public class PlateColorDictJob {

    private static final Logger log = LoggerFactory.getLogger(PlateColorDictJob.class);

    private static final String QUERY_SQL =
            "SELECT d.dict_value, d.dict_label, d.dict_sort "
                    + "FROM sys_dict_data d "
                    + "JOIN sys_dict_type t ON t.dict_type = d.dict_type "
                    + "WHERE d.dict_type = ? AND d.status = '0' AND t.status = '0' "
                    + "ORDER BY d.dict_sort, d.dict_code";

    private final JdbcTemplate sourceJdbc;
    private final JdbcTemplate targetJdbc;
    private final TransactionTemplate transactionTemplate;
    private final DwsWorkerProperties properties;
    private final String schema;

    public PlateColorDictJob(@Qualifier("sourceJdbc") JdbcTemplate sourceJdbc,
                             @Qualifier("targetJdbc") JdbcTemplate targetJdbc,
                             @Qualifier("targetTransactionTemplate") TransactionTemplate transactionTemplate,
                             DwsWorkerProperties properties) {
        this.sourceJdbc = sourceJdbc;
        this.targetJdbc = targetJdbc;
        this.transactionTemplate = transactionTemplate;
        this.properties = properties;
        this.schema = SchemaGuard.require(properties.getWorker().getSchema());
    }

    public Map<String, Object> run() {
        long t0 = System.currentTimeMillis();
        String dictType = properties.getWorker().getJobs().getPlateColor().getDictType();

        List<Map<String, Object>> rows = sourceJdbc.queryForList(QUERY_SQL, dictType);
        List<Object[]> args = new ArrayList<>();
        for (Map<String, Object> row : rows) {
            String value = row.get("dict_value") == null ? null : String.valueOf(row.get("dict_value"));
            String label = row.get("dict_label") == null ? null : String.valueOf(row.get("dict_label"));
            if (value == null || label == null || value.trim().isEmpty() || label.trim().isEmpty()) {
                continue;
            }
            int code;
            try {
                code = Integer.parseInt(value.trim());
            } catch (NumberFormatException e) {
                log.warn("[dws-job] 忽略非数字颜色码: value={}, label={}", value, label);
                continue;
            }
            Object sort = row.get("dict_sort");
            args.add(new Object[]{code, label.trim(), sort instanceof Number ? ((Number) sort).intValue() : 0,
                    dictType});
        }

        if (args.isEmpty()) {
            // 不删旧数据：源库为空时保留上一版，避免全站颜色集体变"未知"。
            log.error("[dws-job] plate_color 字典为空，保留目标库上一版（本次未写入）");
            Map<String, Object> skipped = new LinkedHashMap<>();
            skipped.put("entries", 0);
            skipped.put("skipped", true);
            skipped.put("reason", "源库字典为空");
            skipped.put("costMs", System.currentTimeMillis() - t0);
            return skipped;
        }

        ensureTable();
        Timestamp syncedAt = new Timestamp(System.currentTimeMillis());
        transactionTemplate.execute(status -> {
            targetJdbc.update("DELETE FROM " + schema + ".dim_plate_color WHERE dict_type = ?", dictType);
            targetJdbc.batchUpdate("INSERT INTO " + schema + ".dim_plate_color "
                    + "(code, name, sort, dict_type, synced_at) VALUES (?, ?, ?, ?, ?)",
                    withSyncedAt(args, syncedAt));
            return null;
        });

        Map<String, Object> result = new LinkedHashMap<>();
        result.put("entries", args.size());
        result.put("dictType", dictType);
        result.put("costMs", System.currentTimeMillis() - t0);
        return result;
    }

    private List<Object[]> withSyncedAt(List<Object[]> args, Timestamp syncedAt) {
        List<Object[]> out = new ArrayList<>(args.size());
        for (Object[] row : args) {
            out.add(new Object[]{row[0], row[1], row[2], row[3], syncedAt});
        }
        return out;
    }

    private void ensureTable() {
        targetJdbc.execute("CREATE TABLE IF NOT EXISTS " + schema + ".dim_plate_color ("
                + " code integer NOT NULL PRIMARY KEY,"
                + " name varchar(64) NOT NULL,"
                + " sort integer,"
                + " dict_type varchar(64) NOT NULL,"
                + " synced_at timestamp NOT NULL)");
    }
}
