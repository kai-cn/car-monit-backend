#!/usr/bin/env python3
"""列出字符型列与“疑似数值型”参数（名为 id / *Id / sort / ids）的比较点，附 Java 字段类型。"""
import os
import re
import subprocess
import sys

ROOT = "/mnt/d/work/IdeaProjects/car-monit-backend-new"
SQL = ("select column_name||'|'||string_agg(distinct table_name, ',') from information_schema.columns "
       "where table_schema='carmonit' and data_type in ('character varying','character','bpchar') "
       "group by column_name;")


def pg_char_columns():
    out = subprocess.run(
        ["bash", "-lc",
         "set -a; . /srv/compose/wsl-services/.env; set +a; "
         "PGPASSWORD=\"$PG18_PASSWORD\" psql -h 127.0.0.1 -p 5433 -U postgres -d traffic -X -t -A -c \"%s\"" % SQL],
        capture_output=True, text=True)
    if out.returncode != 0:
        print(out.stderr, file=sys.stderr)
        sys.exit(1)
    res = {}
    for line in out.stdout.splitlines():
        if not line.strip():
            continue
        col, tables = line.split("|")
        res[col.lower()] = tables
    return res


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
    cols = pg_char_columns()
    ftypes = java_field_types()
    param_re = re.compile(r"(?:\b\w+\.)?([A-Za-z_]\w*)\s*=\s*#\{\s*(\w+)")
    suspicious = re.compile(r"^(id|ids|.*Id|.*_id|sort|.*No|.*no|.*Code|.*code)$")
    hits = []
    for base, _dirs, files in os.walk(ROOT):
        if "/target/" in base or "runtime-logs" in base:
            continue
        if "/src/main/resources/mapper" not in base.replace("\\", "/"):
            continue
        for f in files:
            if not f.endswith(".xml"):
                continue
            path = os.path.join(base, f)
            for no, line in enumerate(open(path, encoding="utf-8", errors="ignore"), 1):
                for m in param_re.finditer(line):
                    col, param = m.group(1), m.group(2)
                    if col.lower() not in cols or not suspicious.match(param):
                        continue
                    jt = sorted(ftypes.get(param, set()))
                    if any(t in NUMERIC for t in jt):
                        hits.append("%s:%d  %s = #{%s}  java=%s"
                                    % (os.path.relpath(path, ROOT), no, col, param, ",".join(jt) or "?"))
    print("\n".join(hits) or "no hits")
    print("--- total %d ---" % len(hits))


main()
