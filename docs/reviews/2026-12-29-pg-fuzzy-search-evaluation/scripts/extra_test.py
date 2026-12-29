import subprocess, random, time, re
PSQL = ["runuser", "-u", "postgres", "--", "/usr/lib/postgresql/16/bin/psql", "-h", "/tmp/pgsock", "-p", "55433", "-d", "toll", "-X", "-q", "-At"]
def run(sql):
    p = subprocess.run(PSQL + ["-c", sql], capture_output=True, text=True)
    return p.stdout.strip() + (("\nERR:" + p.stderr.strip()) if p.returncode != 0 else "")

print("=== fastupdate=off 单行写入对照 ===")
run("DROP TABLE IF EXISTS w_trgm_nofu; CREATE TABLE w_trgm_nofu (LIKE t_plain);")
run("CREATE INDEX w_trgm_nofu_ix ON w_trgm_nofu USING gin (section_id, center_id, plate gin_trgm_ops, section_name gin_trgm_ops, center_name gin_trgm_ops) WITH (gin_pending_list_limit = 65536, fastupdate = off);")
print(run("SELECT reloptions FROM pg_class WHERE relname='w_trgm_nofu_ix'"))
provs=['赣','湘','粤','浙','苏','皖','鄂','闽']; letters=['A','B','C','D','E','F','G','H']
sections=['昌九高速九江段','昌九高速南昌段','赣粤高速赣州段','大广高速吉安段','沪昆高速宜春段','福银高速抚州段','济广高速上饶段','杭瑞高速景德镇段']
centers=['吉安东管理中心','南昌管理中心','赣州管理中心','九江管理中心','抚州管理中心','宜春管理中心','上饶管理中心','萍乡管理中心']
rnd=random.Random(77); lines=["\\timing on"]
for i in range(3000):
    g=rnd.randint(1,10**9); plate=provs[g%8]+letters[(g//8)%8]+f"{rnd.randint(0,99999):05d}"
    lines.append(f"INSERT INTO w_trgm_nofu VALUES ({7700000+i}, '2026-12-{(i%28)+1:02d} 12:00:00', '{plate}', '{sections[rnd.randint(0,7)]}', '{centers[rnd.randint(0,7)]}', {rnd.randint(1,8)}, {rnd.randint(1,8)});")
open('/tmp/pg_exp/ins_nofu.sql','w').write("\n".join(lines)+"\n")
a=run("SELECT pg_current_wal_lsn()"); t0=time.time()
p=subprocess.run(PSQL+["-f","/tmp/pg_exp/ins_nofu.sql"],capture_output=True,text=True)
wall=time.time()-t0; b=run("SELECT pg_current_wal_lsn()")
times=sorted(float(x) for x in re.findall(r"Time: ([0-9.]+) ms",p.stdout))
wal=int(run(f"SELECT pg_wal_lsn_diff('{b}','{a}')") or 0)
print(f"fastupdate=off: n={len(times)} wall={wall:.2f}s wal={wal} B/row={wal/len(times):.1f} p50={times[len(times)//2]:.3f} p99={times[int(len(times)*.99)]:.3f} max={max(times):.3f}")

print("\n=== work_mem 位图 lossy（关闭并行，单查询） ===")
for wm in ["64kB","16MB"]:
    q=f"SET max_parallel_workers_per_gather=0; SET enable_seqscan=off; SET work_mem='{wm}'; EXPLAIN (ANALYZE, BUFFERS, COSTS OFF) SELECT count(*) FROM t_trgm_sep WHERE plate LIKE '%赣A%';"
    out=run(q)
    m=re.search(r"Execution Time: ([0-9.]+) ms",out); lossy=re.search(r"Heap Blocks: ([^\n]+)",out)
    print(wm, "exec_ms=", m.group(1) if m else "?", "heap_blocks=", lossy.group(1) if lossy else "?")

print("\n=== 分区父表 REINDEX CONCURRENTLY ===")
print(run("REINDEX INDEX CONCURRENTLY ix_part_fuzzy;"))
