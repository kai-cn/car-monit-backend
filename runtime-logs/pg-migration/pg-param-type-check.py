#!/usr/bin/env python3
"""找出 PG 下字符列与数值型参数直接比较的风险点。

1) 从 PG 元数据取 carmonit schema 中 varchar/char 列；
2) 扫描 Java 域对象，统计每个字段名出现过的 Java 类型；
3) 扫描 mapper XML 中 `列 = #{参数}` 形式，若列是字符型且参数在所有域对象中
   只以数值类型（Long/Integer/int/long/BigDecimal）出现，则输出。
"""
import json
import os
import re
import subprocess
import sys

ROOT = "/mnt/d/work/IdeaProjects/car-monit-backend-new"
SQL = ("select table_name||'|'||column_name||'|'||data_type from information_schema.columns "
       "where table_schema='carmonit' and data_type in ('character varying','character','bpchar');")


def pg_columns():
    out = subprocess.run(
        ["bash", "-lc",
         "set -a; . /srv/compose/wsl-services/.env; set +a; "
         "PGPASSWORD=\"$PG18_PASSWORD\" psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -t -A -c \"%s\"" % SQL],
        capture_output=True, text=True)
    if out.returncode != 0:
        print(out.stderr, file=sys.stderr)
        sys.exit(1)
    cols = {}
    for line in out.stdout.splitlines():
        if not line.strip():
            continue
        table, col, typ = line.split("|")
        cols.setdefault(col.lower(), set()).add(typ)
    return cols


NUMERIC = {"Long", "long", "Integer", "int", "BigDecimal", "Double", "double", "Float", "float", "Short", "short"}


def java_field_types():
    types = {}
    field_re = re.compile(r"^\s*(?:private|protected|public)\s+([A-Za-z_][\w<>\[\]., ]*?)\s+(\w+)\s*;")
    for base, _dirs, files in os.walk(ROOT):
        if "/target/" in base or "runtime-logs" in base:
            continue
        for f in files:
            if not f.endswith(".java"):
                continue
            try:
                text = open(os.path.join(base, f), encoding="utf-8", errors="ignore").read()
            except OSError:
                continue
            for line in text.splitlines():
                m = field_re.match(line)
                if m:
                    types.setdefault(m.group(2), set()).add(m.group(1).strip())
    return types


def main():
    cols = pg_columns()
    ftypes = java_field_types()
    param_re = re.compile(r"(?:\b\w+\.)?([A-Za-z_]\w*)\s*=\s*#\{\s*(\w+)")
    hits = []
    for base, _dirs, files in os.walk(ROOT):
        if "/target/" in base or "runtime-logs" in base or "/src/main/resources/mapper" not in base.replace("\\", "/"):
            continue
        for f in files:
            if not f.endswith(".xml"):
                continue
            path = os.path.join(base, f)
            for no, line in enumerate(open(path, encoding="utf-8", errors="ignore"), 1):
                for m in param_re.finditer(line):
                    col, param = m.group(1).lower(), m.group(2)
                    if col not in cols:
                        continue
                    jt = ftypes.get(param, set())
                    if jt and jt <= NUMERIC:
                        hits.append("%s:%d  %s(%s) = #{%s}  java=%s"
                                    % (os.path.relpath(path, ROOT), no, col, ",".join(cols[col]), param, ",".join(jt)))
    print("\n".join(hits) or "no hits")
    print("--- total %d ---" % len(hits))


main()
