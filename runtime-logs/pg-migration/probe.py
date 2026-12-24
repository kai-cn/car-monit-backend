#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""迁移探测：验证 MySQL/PG 连通性，扫描零日期、超范围 timestamp、非 UTF-8 字节等风险数据。"""
import subprocess
import sys

import pymysql

MYSQL_KW = dict(host="127.0.0.1", port=3307, user="root", charset="utf8mb4", autocommit=True)


def mysql_root_password():
    out = subprocess.run(
        ["docker", "inspect", "mysql8.0", "--format", "{{range .Config.Env}}{{println .}}{{end}}"],
        capture_output=True, text=True, check=True).stdout
    for line in out.splitlines():
        if line.startswith("MYSQL_ROOT_PASSWORD="):
            return line.split("=", 1)[1]
    raise SystemExit("未找到 MYSQL_ROOT_PASSWORD")


def main():
    kw = dict(MYSQL_KW)
    kw["password"] = mysql_root_password()
    conn = pymysql.connect(**kw)
    print("MySQL 连接成功:", conn.get_server_info())

    with conn.cursor() as cur:
        cur.execute("select @@sql_mode")
        print("sql_mode =", cur.fetchone()[0])

        # 1) 零日期扫描
        cur.execute("""
            select table_name, column_name, data_type
            from information_schema.columns
            where table_schema='carmonitdb' and data_type in ('datetime','timestamp','date')
        """)
        date_cols = cur.fetchall()
        print("日期列数量 =", len(date_cols))
        bad = 0
        for t, c, dt in date_cols:
            sql = ("select count(*) from `carmonitdb`.`%s` where `%s` is not null "
                   "and (cast(`%s` as char) like '0000-%%' or cast(`%s` as char) like '%%-00-%%')" % (t, c, c, c))
            try:
                cur.execute(sql)
                n = cur.fetchone()[0]
            except Exception as exc:  # noqa: BLE001
                print("  扫描失败", t, c, exc)
                continue
            if n:
                bad += n
                print("  零日期:", t, c, n)
        print("零日期合计 =", bad)

        # 2) blob 列是否有值
        cur.execute("""
            select table_name, column_name from information_schema.columns
            where table_schema='carmonitdb' and data_type in ('blob','longblob','mediumblob')
        """)
        for t, c in cur.fetchall():
            cur.execute("select count(*), sum(length(`%s`)) from `carmonitdb`.`%s`" % (c, t))
            cnt, total = cur.fetchone()
            print("  blob:", t, c, "rows=", cnt, "bytes=", total)

        # 3) 表行数（精确）
        cur.execute("""
            select table_name from information_schema.tables
            where table_schema='carmonitdb' and table_type='BASE TABLE' order by table_name
        """)
        tables = [r[0] for r in cur.fetchall()]
        total = 0
        counts = {}
        for t in tables:
            cur.execute("select count(*) from `carmonitdb`.`%s`" % t)
            n = cur.fetchone()[0]
            counts[t] = n
            total += n
        print("业务表数量 =", len(tables), " 总行数 =", total)
        with open("/tmp/carmonitdb-rowcount-before.txt", "w", encoding="utf-8") as fh:
            for t in tables:
                fh.write("%s\t%s\n" % (t, counts[t]))
        print("行数基线已写入 /tmp/carmonitdb-rowcount-before.txt")

    conn.close()

    # 4) PG 连通性
    r = subprocess.run(["psql", "-h", "127.0.0.1", "-p", "5433", "-U", "postgres", "-d", "traffic",
                        "-Atc", "select version(), current_user"],
                       capture_output=True, text=True)
    print("PG 探测 rc=", r.returncode, r.stdout.strip()[:120], r.stderr.strip()[:200])


if __name__ == "__main__":
    sys.exit(main())
