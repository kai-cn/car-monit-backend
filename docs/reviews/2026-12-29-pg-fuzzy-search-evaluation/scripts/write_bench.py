import subprocess, random, time, re, os

PSQL = ["runuser", "-u", "postgres", "--", "/usr/lib/postgresql/16/bin/psql", "-h", "/tmp/pgsock", "-p", "55433", "-d", "toll", "-X", "-q", "-At"]

def run_sql(sql):
    p = subprocess.run(PSQL + ["-c", sql], capture_output=True, text=True)
    if p.returncode != 0:
        print("SQLERR", p.stderr[:500])
    return p.stdout.strip()

setup = r"""
DROP TABLE IF EXISTS w_none, w_btree, w_trgm4, w_trgm64, w_bigm;
CREATE TABLE w_none (LIKE t_plain);
CREATE TABLE w_btree (LIKE t_plain);
CREATE TABLE w_trgm4 (LIKE t_plain);
CREATE TABLE w_trgm64 (LIKE t_plain);
CREATE TABLE w_bigm (LIKE t_plain);
CREATE INDEX w_btree_ix ON w_btree (plate text_pattern_ops, pay_time);
CREATE INDEX w_trgm4_ix ON w_trgm4 USING gin (section_id, center_id, plate gin_trgm_ops, section_name gin_trgm_ops, center_name gin_trgm_ops);
CREATE INDEX w_trgm64_ix ON w_trgm64 USING gin (section_id, center_id, plate gin_trgm_ops, section_name gin_trgm_ops, center_name gin_trgm_ops) WITH (gin_pending_list_limit = 65536);
CREATE INDEX w_bigm_ix ON w_bigm USING gin (plate gin_bigm_ops);
"""
run_sql(setup)

provs = ['赣','湘','粤','浙','苏','皖','鄂','闽']
letters = ['A','B','C','D','E','F','G','H']
sections = ['昌九高速九江段','昌九高速南昌段','赣粤高速赣州段','大广高速吉安段','沪昆高速宜春段','福银高速抚州段','济广高速上饶段','杭瑞高速景德镇段']
centers = ['吉安东管理中心','南昌管理中心','赣州管理中心','九江管理中心','抚州管理中心','宜春管理中心','上饶管理中心','萍乡管理中心']

def gen_inserts(table, n, seed):
    rnd = random.Random(seed)
    lines = ["\\timing on"]
    for i in range(n):
        g = rnd.randint(1, 10**9)
        plate = provs[g % 8] + letters[(g // 8) % 8] + f"{rnd.randint(0,99999):05d}"
        sec = sections[rnd.randint(0,7)]
        cen = centers[rnd.randint(0,7)]
        ts = f"2026-12-{(i % 28) + 1:02d} {i % 24:02d}:{(i * 7) % 60:02d}:00"
        lines.append(
            f"INSERT INTO {table} VALUES ({seed*100000+i}, '{ts}', '{plate}', '{sec}', '{cen}', {rnd.randint(1,8)}, {rnd.randint(1,8)});"
        )
    return "\n".join(lines) + "\n"

def lsn():
    return run_sql("SELECT pg_current_wal_lsn()")

def lsn_diff(a, b):
    return int(run_sql(f"SELECT pg_wal_lsn_diff('{b}', '{a}')") or 0)

N = 3000
results = []
for idx, table in enumerate(["w_none", "w_btree", "w_trgm4", "w_trgm64", "w_bigm"]):
    sql = gen_inserts(table, N, idx + 1)
    path = f"/tmp/pg_exp/ins_{table}.sql"
    open(path, "w").write(sql)
    a = lsn()
    t0 = time.time()
    p = subprocess.run(PSQL + ["-f", path], capture_output=True, text=True)
    elapsed = time.time() - t0
    b = lsn()
    wal = lsn_diff(a, b)
    times = [float(x) for x in re.findall(r"Time: ([0-9.]+) ms", p.stdout)]
    times.sort()
    def pct(q):
        if not times: return -1
        return times[min(len(times)-1, int(len(times)*q))]
    size = run_sql(f"SELECT pg_size_pretty(pg_total_relation_size('{table}'))")
    idxsize = run_sql(f"SELECT pg_size_pretty(pg_indexes_size('{table}'))")
    results.append((table, N, elapsed, wal, wal/N, pct(0.5), pct(0.95), pct(0.99), times[-1] if times else -1, size, idxsize, len(times)))

print("table | rows | wall_s | wal_bytes | wal_B_per_row | p50_ms | p95_ms | p99_ms | max_ms | total_size | index_size | stmt_times")
for r in results:
    print(" | ".join(str(x) for x in r))

# 批量 500 行/事务写入（模拟批量摄取），再测 WAL/耗时
print("\n=== batch 500 rows/tx ===")
for idx, table in enumerate(["w_none", "w_btree", "w_trgm4", "w_trgm64", "w_bigm"]):
    run_sql(f"TRUNCATE {table}")
    sql = gen_inserts(table, 10000, idx + 100)
    # convert single INSERTs into batches of 500 within BEGIN/COMMIT
    stmts = [l for l in sql.splitlines() if l.startswith("INSERT")]
    batched = []
    for i in range(0, len(stmts), 500):
        chunk = stmts[i:i+500]
        # multi-row VALUES
        vals = []
        for s in chunk:
            body = s[s.index("VALUES (")+8:s.rindex(");")]
            vals.append("(" + body + ")")
        batched.append(f"BEGIN;\nINSERT INTO {table} VALUES " + ",".join(vals) + ";\nCOMMIT;")
    path = f"/tmp/pg_exp/batch_{table}.sql"
    open(path, "w").write("\n".join(batched) + "\n")
    a = lsn(); t0 = time.time()
    p = subprocess.run(PSQL + ["-f", path], capture_output=True, text=True)
    elapsed = time.time() - t0; b = lsn()
    print(table, "rows=10000", f"wall_s={elapsed:.3f}", f"wal_MB={lsn_diff(a,b)/1048576:.2f}", f"err={p.stderr[:100]!r}")
