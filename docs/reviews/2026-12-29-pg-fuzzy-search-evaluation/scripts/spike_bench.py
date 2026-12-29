import subprocess, random, time, re

PSQL = ["runuser", "-u", "postgres", "--", "/usr/lib/postgresql/16/bin/psql", "-h", "/tmp/pgsock", "-p", "55433", "-d", "toll", "-X", "-q", "-At"]

def run_sql(sql):
    p = subprocess.run(PSQL + ["-c", sql], capture_output=True, text=True)
    if p.returncode != 0:
        print("SQLERR", p.stderr[:300])
    return p.stdout.strip()

provs = ['赣','湘','粤','浙','苏','皖','鄂','闽']
letters = ['A','B','C','D','E','F','G','H']
sections = ['昌九高速九江段','昌九高速南昌段','赣粤高速赣州段','大广高速吉安段','沪昆高速宜春段','福银高速抚州段','济广高速上饶段','杭瑞高速景德镇段']
centers = ['吉安东管理中心','南昌管理中心','赣州管理中心','九江管理中心','抚州管理中心','宜春管理中心','上饶管理中心','萍乡管理中心']

def gen(table, n, seed):
    rnd = random.Random(seed)
    out = ["\\timing on"]
    for i in range(n):
        g = rnd.randint(1, 10**9)
        plate = provs[g % 8] + letters[(g // 8) % 8] + f"{rnd.randint(0,99999):05d}"
        out.append(f"INSERT INTO {table} VALUES ({seed*100000+i}, '2026-12-{(i%28)+1:02d} 12:00:00', '{plate}', '{sections[rnd.randint(0,7)]}', '{centers[rnd.randint(0,7)]}', {rnd.randint(1,8)}, {rnd.randint(1,8)});")
    return "\n".join(out) + "\n"

N = 20000
for idx, table in enumerate(["w_trgm4", "w_trgm64"]):
    run_sql(f"TRUNCATE {table}")
    run_sql(f"VACUUM {table}")
    path = f"/tmp/pg_exp/spike_{table}.sql"
    open(path, "w").write(gen(table, N, idx+50))
    t0 = time.time()
    p = subprocess.run(PSQL + ["-f", path], capture_output=True, text=True)
    wall = time.time() - t0
    times = [float(x) for x in re.findall(r"Time: ([0-9.]+) ms", p.stdout)]
    times_sorted = sorted(times)
    def pct(q): return times_sorted[min(len(times_sorted)-1, int(len(times_sorted)*q))]
    over5 = sum(1 for x in times if x > 5)
    over20 = sum(1 for x in times if x > 20)
    print(f"{table}: n={len(times)} wall_s={wall:.2f} p50={pct(.5):.3f} p95={pct(.95):.3f} p99={pct(.99):.3f} p99.9={pct(.999):.3f} max={max(times):.3f} >5ms={over5} >20ms={over20}")
    # 查询（pending list 未清理）
    q = "EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM %s WHERE plate LIKE '%%123%%' AND section_name LIKE '%%昌九%%'" % table
    r1 = run_sql(q)
    ex1 = re.search(r"Execution Time: ([0-9.]+) ms", r1)
    # 清理 pending list 后
    run_sql(f"SELECT gin_clean_pending_list('{table}_ix')")
    r2 = run_sql(q)
    ex2 = re.search(r"Execution Time: ([0-9.]+) ms", r2)
    print(f"  query before clean: {ex1.group(1) if ex1 else '?'} ms ; after gin_clean_pending_list: {ex2.group(1) if ex2 else '?'} ms")
