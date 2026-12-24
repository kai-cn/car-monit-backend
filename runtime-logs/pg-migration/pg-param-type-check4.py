#!/usr/bin/env python3
"""按“语句所在表”精确检查：数值型 Java 参数写入/比较字符型列。

做法：
1) 解析每个 mapper 语句（select/insert/update/delete）涉及的表名；
2) 解析语句的 parameterType（或 mapper 接口方法参数）对应的 Java 类；
3) 取该类中数值型字段（含父类），按驼峰转下划线得到列名；
4) 若该表该列在 PG 中是字符型，则输出。
"""
import os
import re
import subprocess
import sys

ROOT = "/mnt/d/work/IdeaProjects/car-monit-backend-new"
NUMERIC = {"Long", "long", "Integer", "int", "BigDecimal", "Double", "double", "Float", "float", "Short", "short"}
SQL = ("select table_name||'|'||column_name||'|'||data_type from information_schema.columns "
       "where table_schema='carmonit';")


def pg_cols():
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
        if line.strip():
            t, c, d = line.split("|")
            cols[(t, c)] = d
    return cols


def java_classes():
    classes, exts = {}, {}
    field_re = re.compile(r"^\s*(?:private|protected|public)\s+([A-Za-z_][\w<>\[\]., ]*?)\s+(\w+)\s*;")
    ext_re = re.compile(r"class\s+(\w+)[^{]*?\bextends\s+([\w.]+)")
    for base, _dirs, files in os.walk(ROOT):
        if "/target/" in base or "runtime-logs" in base:
            continue
        for f in files:
            if not f.endswith(".java"):
                continue
            text = open(os.path.join(base, f), encoding="utf-8", errors="ignore").read()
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


def numeric_fields(cls, classes, exts):
    res, seen = {}, set()
    while cls and cls not in seen:
        seen.add(cls)
        for k, v in classes.get(cls, {}).items():
            if v in NUMERIC:
                res[k] = v
        cls = exts.get(cls)
    return res


def camel_to_snake(s):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", s).lower()


def main():
    cols = pg_cols()
    classes, exts = java_classes()
    stmt_re = re.compile(r"<(select|insert|update|delete)\b([^>]*)>(.*?)</\1>", re.S)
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
            for m in stmt_re.finditer(text):
                attrs, body = m.group(2), m.group(3)
                pt = re.search(r'parameterType="([\w.]+)"', attrs)
                if not pt:
                    continue
                cls = pt.group(1).split(".")[-1]
                if cls in ("map", "Map", "java.util.Map", "String", "Long", "Integer"):
                    continue
                params = set(re.findall(r"#\{\s*(\w+)", body))
                if not params:
                    continue
                tables = set()
                for t in re.findall(r"\bfrom\s+([a-zA-Z_][\w]*)", body, re.I):
                    tables.add(t.lower())
                for t in re.findall(r"\binsert\s+into\s+([a-zA-Z_][\w]*)", body, re.I):
                    tables.add(t.lower())
                for t in re.findall(r"\bupdate\s+([a-zA-Z_][\w]*)", body, re.I):
                    tables.add(t.lower())
                for t in re.findall(r"\bdelete\s+from\s+([a-zA-Z_][\w]*)", body, re.I):
                    tables.add(t.lower())
                if not tables:
                    continue
                nums = numeric_fields(cls, classes, exts)
                for param, jt in nums.items():
                    if param not in params:
                        continue
                    col = camel_to_snake(param)
                    for t in tables:
                        dt = cols.get((t, col))
                        if dt and dt.startswith("character"):
                            hits.append("%s  statement=%s %s(%s)  %s.%s(%s)"
                                        % (os.path.relpath(path, ROOT), m.group(1), cls, jt, t, col, dt))
    print("\n".join(sorted(set(hits))) or "no hits")
    print("--- total %d ---" % len(set(hits)))


main()
