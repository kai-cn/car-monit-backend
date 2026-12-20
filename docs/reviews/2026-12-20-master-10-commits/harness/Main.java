import com.ruoyi.dws.worker.config.DwsWorkerProperties;
import com.ruoyi.dws.worker.core.SingleWriterLock;
import com.ruoyi.dws.worker.job.CarWarningSyncJob;
import com.ruoyi.dws.worker.job.DwsAggregateJob;
import com.ruoyi.dws.worker.support.TimeUtils;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.datasource.DataSourceTransactionManager;
import org.springframework.jdbc.datasource.DriverManagerDataSource;
import org.springframework.transaction.support.TransactionTemplate;

import java.sql.Date;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.Map;
import java.util.TimeZone;

public class Main {

    static final ZoneId SH = ZoneId.of("Asia/Shanghai");
    static final String SRC = "jdbc:mysql://127.0.0.1:3307/carmonitdb?useUnicode=true&characterEncoding=utf8"
            + "&useSSL=false&allowPublicKeyRetrieval=true&serverTimezone=Asia/Shanghai";
    static final String SRC_NO_TZ = "jdbc:mysql://127.0.0.1:3307/carmonitdb?useUnicode=true&characterEncoding=utf8"
            + "&useSSL=false&allowPublicKeyRetrieval=true&connectionTimeZone=LOCAL&preserveInstants=false";
    static final String TGT = "jdbc:postgresql://127.0.0.1:55432/postgres";
    static final DateTimeFormatter F = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss");

    static DriverManagerDataSource ds(String url, String user, String pwd, String driver) {
        DriverManagerDataSource d = new DriverManagerDataSource();
        d.setUrl(url); d.setUsername(user); d.setPassword(pwd); d.setDriverClassName(driver);
        return d;
    }

    static JdbcTemplate src() { return new JdbcTemplate(ds(SRC, "root", "", "com.mysql.cj.jdbc.Driver")); }
    static JdbcTemplate tgt() { return new JdbcTemplate(ds(TGT, "postgres", "", "org.postgresql.Driver")); }

    static void initSchema(JdbcTemplate t) {
        String[] ddl = {
            "CREATE SCHEMA IF NOT EXISTS jl_data01",
            "CREATE TABLE IF NOT EXISTS jl_data01.dws_worker_lock (lock_key varchar(64) PRIMARY KEY, owner varchar(128) NOT NULL, acquired_at timestamptz NOT NULL, expires_at timestamptz NOT NULL)",
            "CREATE TABLE IF NOT EXISTS jl_data01.dim_plate_color (code integer PRIMARY KEY, name varchar(64) NOT NULL, sort integer, dict_type varchar(64) NOT NULL, synced_at timestamp NOT NULL)",
            "CREATE TABLE IF NOT EXISTS jl_data01.dws_escape_daily (stat_date date NOT NULL, org_id varchar(32) NOT NULL, escaped_type varchar(32) NOT NULL, cnt bigint NOT NULL DEFAULT 0, amount numeric(18,2) NOT NULL DEFAULT 0, car_cnt bigint NOT NULL DEFAULT 0, PRIMARY KEY (stat_date, org_id, escaped_type))",
            "CREATE TABLE IF NOT EXISTS jl_data01.dws_income_daily (stat_date date NOT NULL, org_id varchar(32) NOT NULL, org_name varchar(100), query_type varchar(8) NOT NULL, amount numeric(18,2) NOT NULL DEFAULT 0, car_cnt bigint NOT NULL DEFAULT 0, PRIMARY KEY (stat_date, org_id, query_type))",
            "CREATE TABLE IF NOT EXISTS jl_data01.dws_warning_section_daily (stat_date date NOT NULL, road_code varchar(32) NOT NULL, section_code varchar(32) NOT NULL, warning_cnt bigint NOT NULL DEFAULT 0, PRIMARY KEY (stat_date, road_code, section_code))",
            "CREATE TABLE IF NOT EXISTS jl_data01.search_sync_outbox (id bigserial PRIMARY KEY, event_id varchar(64) NOT NULL, table_name varchar(64) NOT NULL, pk varchar(100) NOT NULL, op varchar(8) NOT NULL, event_time timestamp(6) NOT NULL, payload text, schema_version int NOT NULL DEFAULT 1, status varchar(16) NOT NULL DEFAULT 'PENDING', retry_count int NOT NULL DEFAULT 0, last_error varchar(500), created_at timestamp(6) NOT NULL DEFAULT now(), sent_at timestamp(6))",
            "CREATE TABLE IF NOT EXISTS jl_data01.search_sync_checkpoint (table_name varchar(64) PRIMARY KEY, last_event_id varchar(64), last_event_time timestamp(6), updated_at timestamp(6) NOT NULL DEFAULT now())"
        };
        for (String s : ddl) t.execute(s);
    }

    static void initSource(JdbcTemplate s) {
        String[] ddl = {
            "CREATE TABLE IF NOT EXISTS car_except_record (id bigint PRIMARY KEY, create_time datetime, eps_id bigint, escaped_type varchar(32), dif_amount decimal(18,2), car_no varchar(32), del_flag char(1))",
            "CREATE TABLE IF NOT EXISTS car_confim_free (id bigint PRIMARY KEY, create_time datetime, org_id varchar(32), org_name varchar(100), amount decimal(18,2), aduit_amount decimal(18,2), car_no varchar(32), del_flag char(1), status char(1))",
            "CREATE TABLE IF NOT EXISTS car_aduit_free (id bigint PRIMARY KEY, create_time datetime, org_id varchar(32), org_name varchar(100), amount decimal(18,2), car_no varchar(32), del_flag char(1), status char(1))",
            "CREATE TABLE IF NOT EXISTS car_warning_info (id bigint PRIMARY KEY, update_time datetime NOT NULL, gantry_time datetime, car_id bigint, road_code varchar(32), section_code varchar(32), del_flag char(1))",
            "CREATE TABLE IF NOT EXISTS car_info (id bigint PRIMARY KEY, plate_color smallint, escaped_type varchar(32), escaped_amount decimal(18,2), del_flag char(1))"
        };
        for (String x : ddl) s.execute(x);
    }

    static DwsWorkerProperties props() {
        DwsWorkerProperties p = new DwsWorkerProperties();
        p.getWorker().setSchema("jl_data01");
        return p;
    }

    public static void main(String[] args) throws Exception {
        String mode = args.length > 0 ? args[0] : "aggregate";
        if (args.length > 1) TimeZone.setDefault(TimeZone.getTimeZone(args[1]));
        System.out.println("MODE=" + mode + " JVM_TZ=" + TimeZone.getDefault().getID()
                + " nowShanghai=" + LocalDateTime.ofInstant(Instant.now(), SH).format(F));
        JdbcTemplate s = src(), t = tgt();
        initSource(s);
        if ("aggregate".equals(mode)) aggregate(s, t);
        else if ("tz".equals(mode)) tz();
        else if ("warning".equals(mode)) warning(s, t);
        else if ("throughput".equals(mode)) throughput(s, t);
        else if ("crash".equals(mode)) crash(s, t);
        else if ("lock".equals(mode)) lock(t);
        else if ("priv".equals(mode)) priv(t);
        else throw new IllegalArgumentException("unknown mode " + mode);
    }

    static void aggregate(JdbcTemplate s, JdbcTemplate t) {
        initSchema(t);
        s.execute("TRUNCATE TABLE car_except_record");
        t.execute("DELETE FROM jl_data01.dws_escape_daily");

        long now = System.currentTimeMillis();
        LocalDateTime winStartSh = LocalDateTime.ofInstant(Instant.ofEpochMilli(now), SH).minusHours(48);
        LocalDate d = winStartSh.toLocalDate();
        LocalDateTime outside = winStartSh.minusHours(1);
        LocalDateTime inside = winStartSh.plusMinutes(30);
        if (!outside.toLocalDate().equals(d)) outside = d.atTime(0, 5);
        if (!inside.toLocalDate().equals(d)) inside = d.atTime(23, 30);

        s.update("INSERT INTO car_except_record(id,create_time,eps_id,escaped_type,dif_amount,car_no,del_flag) VALUES (1,?,1001,'A',10,'CAR1','0')", Timestamp.valueOf(outside));
        s.update("INSERT INTO car_except_record(id,create_time,eps_id,escaped_type,dif_amount,car_no,del_flag) VALUES (2,?,1001,'A',10,'CAR2','0')", Timestamp.valueOf(inside));
        Integer sourceRows = s.queryForObject("SELECT COUNT(*) FROM car_except_record WHERE create_time >= ? AND create_time < ?",
                Integer.class, Timestamp.valueOf(d.atStartOfDay()), Timestamp.valueOf(d.plusDays(1).atStartOfDay()));
        t.update("INSERT INTO jl_data01.dws_escape_daily(stat_date,org_id,escaped_type,cnt,amount,car_cnt) VALUES (?,?,?,?,?,?)",
                Date.valueOf(d), "1001", "A", 2L, new java.math.BigDecimal("20.00"), 2L);

        System.out.println("[A] D=" + d + " windowStart=" + winStartSh.format(F)
                + " outside=" + outside.format(F) + " inside=" + inside.format(F)
                + " sourceRowsOnD=" + sourceRows + " preexistingTargetCnt=2");

        DwsAggregateJob job = new DwsAggregateJob(s, t,
                new TransactionTemplate(new DataSourceTransactionManager(t.getDataSource())), props());
        long[] w = job.defaultWindow(2);
        job.run(w[0], w[1]);
        Map<String, Object> afterDefault = t.queryForMap(
                "SELECT COUNT(*) rows, COALESCE(SUM(cnt),0) cnt FROM jl_data01.dws_escape_daily WHERE stat_date=?", Date.valueOf(d));
        System.out.println("[A] after defaultWindow(" + LocalDateTime.ofInstant(Instant.ofEpochMilli(w[0]), SH).format(F)
                + " ~ " + LocalDateTime.ofInstant(Instant.ofEpochMilli(w[1]), SH).format(F)
                + "): rows=" + afterDefault.get("rows") + " cnt=" + afterDefault.get("cnt"));

        long dayStart = d.atStartOfDay(SH).toInstant().toEpochMilli();
        job.run(dayStart, now);
        Map<String, Object> afterAligned = t.queryForMap(
                "SELECT COUNT(*) rows, COALESCE(SUM(cnt),0) cnt FROM jl_data01.dws_escape_daily WHERE stat_date=?", Date.valueOf(d));
        System.out.println("[A] after day-aligned run: rows=" + afterAligned.get("rows") + " cnt=" + afterAligned.get("cnt"));
    }

    static void tz() {
        long millis = LocalDateTime.of(2026, 12, 14, 18, 2, 0).atZone(SH).toInstant().toEpochMilli();
        Timestamp ts = TimeUtils.toDbTimestamp(millis);
        for (String[] c : new String[][]{{"with serverTimezone=Asia/Shanghai", SRC}, {"with connectionTimeZone=LOCAL&preserveInstants=false", SRC_NO_TZ}}) {
            JdbcTemplate j = new JdbcTemplate(ds(c[1], "root", "", "com.mysql.cj.jdbc.Driver"));
            String got = j.queryForObject("SELECT DATE_FORMAT(?, '%Y-%m-%d %H:%i:%s')", String.class, ts);
            System.out.println("[B] " + c[0] + " -> server sees " + got + " (expected 2026-12-14 18:02:00)");
        }
    }

    static void warning(JdbcTemplate s, JdbcTemplate t) {
        initSchema(t);
        s.execute("TRUNCATE TABLE car_warning_info");
        t.execute("DELETE FROM jl_data01.search_sync_outbox");
        t.execute("DELETE FROM jl_data01.search_sync_checkpoint");
        LocalDateTime nowSh = LocalDateTime.ofInstant(Instant.now(), SH);
        s.update("INSERT INTO car_warning_info(id,update_time,gantry_time,car_id,road_code,section_code,del_flag) VALUES (101,?,?,1,'R1','S1','0')",
                Timestamp.valueOf(nowSh.minusHours(2)), Timestamp.valueOf(nowSh.minusHours(2)));
        CarWarningSyncJob job = new CarWarningSyncJob(s, t, props());
        Map<String, Object> r1 = job.run(null, null);
        s.update("INSERT INTO car_warning_info(id,update_time,gantry_time,car_id,road_code,section_code,del_flag) VALUES (102,?,?,1,'R1','S1','0')",
                Timestamp.valueOf(nowSh.minusHours(1)), Timestamp.valueOf(nowSh.minusHours(1)));
        Map<String, Object> r2 = job.run(null, null);
        System.out.println("[C] run1=" + r1);
        System.out.println("[C] run2=" + r2 + "  (row 102 update_time=" + nowSh.minusHours(1).format(F) + ", 1h after watermark)");
        List<Map<String, Object>> cp = t.queryForList("SELECT * FROM jl_data01.search_sync_checkpoint");
        System.out.println("[C] checkpoint=" + cp);
    }

    static void crash(JdbcTemplate s, JdbcTemplate t) {
        initSchema(t);
        s.execute("TRUNCATE TABLE car_warning_info");
        t.execute("DELETE FROM jl_data01.search_sync_outbox");
        t.execute("DELETE FROM jl_data01.search_sync_checkpoint");
        LocalDateTime nowSh = LocalDateTime.ofInstant(Instant.now(), SH);
        s.update("INSERT INTO car_warning_info(id,update_time,gantry_time,car_id,road_code,section_code,del_flag) VALUES (101,?,?,1,'R1','S1','0')",
                Timestamp.valueOf(nowSh.minusHours(2)), Timestamp.valueOf(nowSh.minusHours(2)));
        CarWarningSyncJob job = new CarWarningSyncJob(s, t, props());
        System.out.println("[G] run1=" + job.run(null, null));
        t.execute("DELETE FROM jl_data01.search_sync_checkpoint");
        System.out.println("[G] simulated crash: checkpoint row deleted before watermark commit");
        System.out.println("[G] run2=" + job.run(null, null));
        System.out.println("[G] outbox rows=" + t.queryForList(
                "SELECT pk, event_id FROM jl_data01.search_sync_outbox ORDER BY id"));
    }

    static void throughput(JdbcTemplate s, JdbcTemplate t) {
        initSchema(t);
        s.execute("TRUNCATE TABLE car_warning_info");
        t.execute("DELETE FROM jl_data01.search_sync_outbox");
        t.execute("DELETE FROM jl_data01.search_sync_checkpoint");
        LocalDateTime base = LocalDateTime.ofInstant(Instant.now(), SH).minusHours(5);
        for (int i = 1; i <= 1200; i++) {
            LocalDateTime ts = base.plusSeconds(i);
            s.update("INSERT INTO car_warning_info(id,update_time,gantry_time,car_id,road_code,section_code,del_flag) VALUES (?,?,?,1,'R1','S1','0')",
                    (long) i, Timestamp.valueOf(ts), Timestamp.valueOf(ts));
        }
        CarWarningSyncJob job = new CarWarningSyncJob(s, t, props());
        Map<String, Object> r1 = job.run(null, null);
        Map<String, Object> r2 = job.run(null, null);
        System.out.println("[H] 1200 pending rows, run1=" + r1);
        System.out.println("[H] run2=" + r2);
    }

    static void lock(JdbcTemplate t) throws Exception {
        initSchema(t);
        t.execute("DELETE FROM jl_data01.dws_worker_lock");
        DwsWorkerProperties p = props();
        p.getWorker().getLock().setTtlSeconds(30);
        SingleWriterLock a = new SingleWriterLock(t, p);
        SingleWriterLock b = new SingleWriterLock(t, p);
        System.out.println("[D] A acquire=" + a.tryAcquire("aggregate"));
        System.out.println("[D] B acquire while A holds=" + b.tryAcquire("aggregate"));
        long t0 = System.currentTimeMillis();
        Thread.sleep(31000);
        System.out.println("[D] after " + (System.currentTimeMillis() - t0) / 1000 + "s (TTL=30s), B acquire=" + b.tryAcquire("aggregate"));

        TransactionTemplate tt = new TransactionTemplate(new DataSourceTransactionManager(t.getDataSource()));
        tt.setTimeout(2);
        long s0 = System.currentTimeMillis();
        String outcome;
        try {
            tt.execute(status -> { t.queryForObject("SELECT pg_sleep(4)", Object.class); return null; });
            outcome = "completed without timeout exception";
        } catch (Exception e) {
            outcome = "threw " + e.getClass().getSimpleName() + ": " + e.getMessage();
        }
        System.out.println("[D] TransactionTemplate(timeout=2s) pg_sleep(4): elapsed=" + (System.currentTimeMillis() - s0) + "ms, " + outcome);
    }

    static void priv(JdbcTemplate t) {
        initSchema(t);
        t.execute("DELETE FROM jl_data01.dws_worker_lock");
        String role = "dws_limited_" + System.currentTimeMillis();
        t.execute("CREATE ROLE " + role + " LOGIN");
        t.execute("GRANT USAGE ON SCHEMA jl_data01 TO " + role);
        t.execute("GRANT SELECT, INSERT, DELETE ON ALL TABLES IN SCHEMA jl_data01 TO " + role);
        t.execute("GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA jl_data01 TO " + role);
        JdbcTemplate limited = new JdbcTemplate(ds(TGT, role, "", "org.postgresql.Driver"));
        try {
            boolean ok = new SingleWriterLock(limited, props()).tryAcquire("aggregate");
            System.out.println("[E] limited role tryAcquire=" + ok + " (unexpected: no CREATE needed?)");
        } catch (Exception e) {
            Throwable r = e; while (r.getCause() != null) r = r.getCause();
            System.out.println("[E] limited role tryAcquire threw " + r.getClass().getSimpleName() + ": " + r.getMessage());
        }
        t.execute("GRANT CREATE ON SCHEMA jl_data01 TO " + role);
        try {
            boolean ok = new SingleWriterLock(limited, props()).tryAcquire("aggregate");
            System.out.println("[E] after GRANT CREATE, tryAcquire=" + ok);
        } catch (Exception e) {
            Throwable r = e; while (r.getCause() != null) r = r.getCause();
            System.out.println("[E] after GRANT CREATE still threw " + r.getClass().getSimpleName() + ": " + r.getMessage());
        }
        t.execute("GRANT UPDATE ON ALL TABLES IN SCHEMA jl_data01 TO " + role);
        try {
            boolean ok = new SingleWriterLock(limited, props()).tryAcquire("aggregate");
            System.out.println("[E] after GRANT CREATE + UPDATE, tryAcquire=" + ok);
        } catch (Exception e) {
            Throwable r = e; while (r.getCause() != null) r = r.getCause();
            System.out.println("[E] after GRANT CREATE + UPDATE still threw " + r.getClass().getSimpleName() + ": " + r.getMessage());
        }
        t.execute("DROP OWNED BY " + role);
        t.execute("DROP ROLE " + role);
    }
}
