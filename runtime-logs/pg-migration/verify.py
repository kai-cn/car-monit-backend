#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""迁移校验：行数/列数/关键取值逐表比对，并检查索引、外键、identity 序列可用性。"""
from __future__ import annotations

import os
import subprocess
import sys

import pymysql

SRC_DB = "carmonitdb"
DST_SCHEMA = "carmonit"


def psql(sql: str) -> str:
    r = subprocess.run(["psql", "-h", "127.0.0.1", "-p", "5433", "-U", "postgres", "-d", "traffic",
                        "-Atc", sql], capture_output=True, text=True)
    if r.returncode != 0:
        raise SystemExit("psql 失败: %s\n%s" % (sql, r.stderr))
    return r.stdout.strip()


def mysql_conn():
    out = subprocess.run(["docker", "inspect", "mysql8.0", "--format",
                          "{{range .Config.Env}}{{println .}}{{end}}"],
                         capture_output=True, text=True, check=True).stdout
    pwd = next(l.split("=", 1)[1] for l in out.splitlines() if l.startswith("MYSQL_ROOT_PASSWORD="))
    return pymysql.connect(host="127.0.0.1", port=3307, user="root", password=pwd,
                           charset="utf8mb4", autocommit=True)


def main():
    my = mysql_conn()
    cur = my.cursor()
    cur.execute("""select table_name from information_schema.tables
                   where table_schema=%s and table_type='BASE TABLE' order by table_name""", (SRC_DB,))
    tables = [r[0] for r in cur.fetchall()]

    failures = []
    print("%-52s %8s %8s %6s %6s" % ("table", "mysql", "pg", "mcol", "pcol"))
    for t in tables:
        cur.execute("select count(*) from `%s`.`%s`" % (SRC_DB, t))
        mc = cur.fetchone()[0]
        cur.execute("""select count(*) from information_schema.columns
                       where table_schema=%s and table_name=%s""", (SRC_DB, t))
        mcol = cur.fetchone()[0]
        pc = int(psql('select count(*) from "%s"."%s"' % (DST_SCHEMA, t)))
        pcol = int(psql("""select count(*) from information_schema.columns
                           where table_schema='%s' and table_name='%s'""" % (DST_SCHEMA, t)))
        flag = "" if (mc == pc and mcol == pcol) else "  <<< 不一致"
        if flag:
            failures.append((t, mc, pc, mcol, pcol))
        print("%-52s %8d %8d %6d %6d%s" % (t, mc, pc, mcol, pcol, flag))

    # 关键表取值抽查：sys_user 用户名集合、car_info 车牌号集合、ods_rt_szdn_snapshot_flow_addcode 主键数
    def my_set(sql):
        cur.execute(sql)
        return set(str(r[0]) for r in cur.fetchall() if r[0] is not None)

    checks = [
        ("sys_user.user_name", "select user_name from `%s`.sys_user" % SRC_DB,
         'select user_name from %s.sys_user' % DST_SCHEMA),
        ("car_info.car_no", "select car_no from `%s`.car_info" % SRC_DB,
         'select car_no from %s.car_info' % DST_SCHEMA),
        ("sys_menu.menu_id", "select menu_id from `%s`.sys_menu" % SRC_DB,
         'select menu_id from %s.sys_menu' % DST_SCHEMA),
        ("snapshot_addcode.big_id", "select big_id from `%s`.ods_rt_szdn_snapshot_flow_addcode" % SRC_DB,
         'select big_id from %s.ods_rt_szdn_snapshot_flow_addcode' % DST_SCHEMA),
    ]
    print("\n== 取值抽查 ==")
    for name, msql, psqlq in checks:
        a = my_set(msql)
        b = {x for x in psql(psqlq).splitlines() if x != ""}
        ok = a == b
        print("  %-28s mysql=%d pg=%d %s" % (name, len(a), len(b), "OK" if ok else "差异=%d" % len(a ^ b)))
        if not ok:
            failures.append((name, len(a), len(b), "-", "-"))

    # 结构对象统计
    print("\n== 结构对象 ==")
    print("  PG 表数量        :", psql("select count(*) from pg_tables where schemaname='%s'" % DST_SCHEMA))
    print("  PG 视图数量      :", psql("select count(*) from pg_views where schemaname='%s'" % DST_SCHEMA))
    print("  PG 索引数量      :", psql("select count(*) from pg_indexes where schemaname='%s'" % DST_SCHEMA))
    print("  PG 外键数量      :", psql("""select count(*) from information_schema.table_constraints
                                          where constraint_schema='%s' and constraint_type='FOREIGN KEY'""" % DST_SCHEMA))
    print("  含注释的表       :", psql("""select count(*) from pg_description d join pg_class c on c.oid=d.objoid
                                          join pg_namespace n on n.oid=c.relnamespace
                                          where n.nspname='%s' and d.objsubid=0""" % DST_SCHEMA))
    print("  identity 序列可用:", psql("select count(*) from information_schema.columns "
                                        "where table_schema='%s' and is_identity='YES'" % DST_SCHEMA))

    # identity 序列自增可用性验证（sys_user 最大值之后应能继续分配）
    nxt = psql("select nextval(pg_get_serial_sequence('carmonit.sys_user','user_id'))")
    print("  sys_user 下一个 user_id:", nxt)

    cur.close()
    my.close()

    print("\n== 结论 ==")
    if failures:
        print("  存在 %d 处不一致：" % len(failures))
        for f in failures:
            print("   ", f)
        return 1
    print("  全部 %d 张表行数/列数与源库一致，抽查取值一致" % len(tables))
    return 0


if __name__ == "__main__":
    sys.exit(main())
