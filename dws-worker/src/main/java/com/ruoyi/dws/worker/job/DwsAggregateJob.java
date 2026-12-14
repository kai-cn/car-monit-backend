package com.ruoyi.dws.worker.job;

import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.support.SchemaGuard;
import com.ruoyi.dws.worker.support.TimeUtils;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;
import org.springframework.transaction.support.TransactionTemplate;

import java.sql.Date;
import java.sql.Timestamp;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.LinkedHashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.TimeUnit;

/**
 * 大屏预聚合 ETL：MySQL carmonitdb → GaussDB {@code dws_*}。
 *
 * <p>逐字沿用 API 进程里 {@code DwsEtlService} 的三条聚合 SQL 与幂等语义
 * （只删本次算出的 stat_date；查询为空不执行 DELETE），只改了两件事：</p>
 * <ol>
 *   <li>schema 可配置——不再硬编码 {@code jl_data01}，多环境共存时写错 schema
 *       不会报错、只会"写成功但没人读得到"；</li>
 *   <li>不再自己 new DataSource——源库/目标库连接池由进程统一管理。</li>
 * </ol>
 *
 * <p><b>为什么不在这里加"增量水位"</b>：按 stat_date 整体重算本身就是幂等的，
 * 水位只会在源库补录历史数据时漏掉。2 天回看窗口的代价是每次多扫两天，可接受。</p>
 */
@Component
public class DwsAggregateJob {

    private static final Logger log = LoggerFactory.getLogger(DwsAggregateJob.class);

    private final JdbcTemplate sourceJdbc;
    private final JdbcTemplate targetJdbc;
    private final TransactionTemplate transactionTemplate;
    private final String schema;

    public DwsAggregateJob(@Qualifier("sourceJdbc") JdbcTemplate sourceJdbc,
                           @Qualifier("targetJdbc") JdbcTemplate targetJdbc,
                           @Qualifier("targetTransactionTemplate") TransactionTemplate transactionTemplate,
                           DwsWorkerProperties properties) {
        this.sourceJdbc = sourceJdbc;
        this.targetJdbc = targetJdbc;
        this.transactionTemplate = transactionTemplate;
        this.schema = SchemaGuard.require(properties.getWorker().getSchema());
    }

    public Map<String, Object> run(long startMillis, long endMillis) {
        if (startMillis >= endMillis) {
            throw new IllegalArgumentException("startTime 必须早于 endTime");
        }
        long t0 = System.currentTimeMillis();
        Timestamp startTs = TimeUtils.toDbTimestamp(startMillis);
        Timestamp endTs = TimeUtils.toDbTimestamp(endMillis);

        List<Object[]> escapeRows = new ArrayList<>();
        Set<Date> escapeDates = new LinkedHashSet<>();
        sourceJdbc.query(
                "SELECT DATE(create_time) stat_date, COALESCE(CAST(eps_id AS CHAR), '') org_id, "
                        + "escaped_type, COUNT(*) cnt, COALESCE(SUM(dif_amount), 0) amount, "
                        + "COUNT(DISTINCT car_no) car_cnt "
                        + "FROM car_except_record "
                        + "WHERE del_flag = '0' AND create_time >= ? AND create_time < ? "
                        + "GROUP BY DATE(create_time), COALESCE(CAST(eps_id AS CHAR), ''), escaped_type",
                new Object[]{startTs, endTs},
                rs -> {
                    Date date = rs.getDate("stat_date");
                    escapeRows.add(new Object[]{
                            date, rs.getString("org_id"), rs.getString("escaped_type"),
                            rs.getLong("cnt"), rs.getBigDecimal("amount"), rs.getLong("car_cnt")
                    });
                    escapeDates.add(date);
                });

        List<Object[]> incomeRows = new ArrayList<>();
        Set<Date> incomeDates = new LinkedHashSet<>();
        sourceJdbc.query(
                "SELECT DATE(create_time) stat_date, COALESCE(org_id, '') org_id, "
                        + "COALESCE(MAX(org_name), '') org_name, "
                        + "COALESCE(SUM(amount), 0) amount, COUNT(DISTINCT car_no) car_cnt "
                        + "FROM ("
                        + "  SELECT create_time, org_id, org_name, "
                        + "         COALESCE(amount, 0) + COALESCE(aduit_amount, 0) amount, car_no "
                        + "  FROM car_confim_free "
                        + "  WHERE del_flag = '0' AND status = '0' AND create_time >= ? AND create_time < ? "
                        + "  UNION ALL "
                        + "  SELECT create_time, org_id, org_name, COALESCE(amount, 0) amount, car_no "
                        + "  FROM car_aduit_free "
                        + "  WHERE del_flag = '0' AND status = '0' AND create_time >= ? AND create_time < ? "
                        + ") t "
                        + "GROUP BY DATE(create_time), COALESCE(org_id, '')",
                new Object[]{startTs, endTs, startTs, endTs},
                rs -> {
                    Date date = rs.getDate("stat_date");
                    incomeRows.add(new Object[]{
                            date, rs.getString("org_id"), rs.getString("org_name"),
                            "suo", rs.getBigDecimal("amount"), rs.getLong("car_cnt")
                    });
                    incomeDates.add(date);
                });

        List<Object[]> warningRows = new ArrayList<>();
        Set<Date> warningDates = new LinkedHashSet<>();
        sourceJdbc.query(
                "SELECT DATE(gantry_time) stat_date, COALESCE(road_code, '') road_code, "
                        + "COALESCE(section_code, '') section_code, COUNT(*) warning_cnt "
                        + "FROM car_warning_info "
                        + "WHERE del_flag = '0' AND gantry_time >= ? AND gantry_time < ? "
                        + "GROUP BY DATE(gantry_time), COALESCE(road_code, ''), COALESCE(section_code, '')",
                new Object[]{startTs, endTs},
                rs -> {
                    Date date = rs.getDate("stat_date");
                    warningRows.add(new Object[]{
                            date, rs.getString("road_code"), rs.getString("section_code"),
                            rs.getLong("warning_cnt")
                    });
                    warningDates.add(date);
                });

        transactionTemplate.execute(status -> {
            deleteByDates("dws_escape_daily", escapeDates);
            deleteByDates("dws_income_daily", incomeDates);
            deleteByDates("dws_warning_section_daily", warningDates);

            if (!escapeRows.isEmpty()) {
                targetJdbc.batchUpdate("INSERT INTO " + schema + ".dws_escape_daily "
                        + "(stat_date, org_id, escaped_type, cnt, amount, car_cnt) VALUES (?, ?, ?, ?, ?, ?)",
                        escapeRows);
            }
            if (!incomeRows.isEmpty()) {
                targetJdbc.batchUpdate("INSERT INTO " + schema + ".dws_income_daily "
                        + "(stat_date, org_id, org_name, query_type, amount, car_cnt) VALUES (?, ?, ?, ?, ?, ?)",
                        incomeRows);
            }
            if (!warningRows.isEmpty()) {
                targetJdbc.batchUpdate("INSERT INTO " + schema + ".dws_warning_section_daily "
                        + "(stat_date, road_code, section_code, warning_cnt) VALUES (?, ?, ?, ?)",
                        warningRows);
            }
            return null;
        });

        Map<String, Object> result = new LinkedHashMap<>();
        result.put("escapeRows", escapeRows.size());
        result.put("incomeRows", incomeRows.size());
        result.put("warningRows", warningRows.size());
        result.put("escapeDates", datesToStrings(escapeDates));
        result.put("incomeDates", datesToStrings(incomeDates));
        result.put("warningDates", datesToStrings(warningDates));
        result.put("windowStart", TimeUtils.format(startMillis));
        result.put("windowEnd", TimeUtils.format(endMillis));
        result.put("costMs", System.currentTimeMillis() - t0);
        return result;
    }

    /** 只删除本次重算覆盖到的日期；空集合不做任何删除（避免源表归档后误删历史）。 */
    private void deleteByDates(String table, Set<Date> dates) {
        for (Date date : dates) {
            targetJdbc.update("DELETE FROM " + schema + "." + table + " WHERE stat_date = ?", date);
        }
    }

    private List<String> datesToStrings(Set<Date> dates) {
        List<String> out = new ArrayList<>();
        for (Date date : dates) {
            out.add(date.toString());
        }
        return out;
    }

    /** 默认回看窗口：从 {@code now - lookbackDays} 到今天结束。 */
    public long[] defaultWindow(int lookbackDays) {
        long end = System.currentTimeMillis();
        long start = end - TimeUnit.DAYS.toMillis(Math.max(1, lookbackDays));
        return new long[]{start, end};
    }
}
