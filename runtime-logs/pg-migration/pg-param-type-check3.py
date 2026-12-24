#!/usr/bin/env python3
"""精确检查：mapper resultMap 中 Java 属性为数值类型、而 PG 列是字符类型的情况。

这类映射在 MySQL 下靠隐式转换工作，在 PG 下会报
`operator does not exist: character varying = bigint` 或写入类型不匹配。
"""
import os
import re
import subprocess
import sys

ROOT = "/mnt/d/work/IdeaProjects/car-monit-backend-new"
SQL = ("select column_name||'|'||data_type from information_schema.columns "
       "where table_schema='carmonit' and data_type in "
       "('character varying','character','bpchar');")
NUMERIC = {"Long", "long", "Integer", "int", "BigDecimal", "Double", "double", "Float", "float", "Short", "short"}


def pg_char_cols():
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
        if line.strip():
            c, t = line.split("|")
            res[c.lower()] = t
    return res


def java_classes():
    """class simple name -> {field: java type}，含父类字段（按类名继承链合并）。"""
    classes = {}
    exts = {}
    field_re = re.compile(r"^\s*(?:private|protected|public)\s+([A-Za-z_][\w<>\[\]., ]*?)\s+(\w+)\s*;")
    ext_re = re.compile(r"class\s+(\w+)[^{]*?\bextends\s+([\w.]+)")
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
            name = f[:-5]
            fields = classes.setdefault(name, {})
            for line in text.splitlines():
                m = field_re.match(line)
                if m:
                    fields[m.group(2)] = m.group(1).strip()
            m = ext_re.search(text)
            if m:
                exts[name] = m.group(2).split(".")[-1]
    return classes, exts


def field_type(cls, prop, classes, exts):
    seen = set()
    while cls and cls not in seen:
        seen.add(cls)
        f = classes.get(cls, {})
        if prop in f:
            return f[prop]
        cls = exts.get(cls)
    return None


def main():
    cols = pg_char_cols()
    classes, exts = java_classes()
    res_re = re.compile(r'<resultMap[^>]*type="([\w.]+)"')
    map_re = re.compile(r'<result\s+property="(\w+)"\s+column="(\w+)"')
    hits = []
    for base, _dirs, files in os.walk(ROOT):
        p = base.replace("\\", "/")
        if "/target/" in p or "runtime-logs" in p or "/src/main/resources/mapper" not in p:
            continue
        for f in files:
            if not f.endswith(".xml"):
                continue
            path = os.path.join(base, f)
            text = open(path, encoding="utf-8", errors="ignore").read()
            for block in re.finditer(r"<resultMap\b.*?</resultMap>", text, re.S):
                seg = block.group(0)
                m = res_re.search(seg)
                if not m:
                    continue
                cls = m.group(1).split(".")[-1]
                for pm in map_re.finditer(seg):
                    prop, col = pm.group(1), pm.group(2).lower()
                    if col not in cols:
                        continue
                    jt = field_type(cls, prop, classes, exts)
                    if jt in NUMERIC:
                        hits.append("%s  %s.%s <-> %s(%s)"
                                    % (os.path.relpath(path, ROOT), cls, prop, col, cols[col]))
    print("\n".join(sorted(set(hits))) or "no hits")
    print("--- total %d ---" % len(set(hits)))


main()
