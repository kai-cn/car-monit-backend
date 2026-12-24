#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""扫描 Mapper XML 中“列 = 列”的等值条件，找出两侧列类型不一致（MySQL 隐式转换，PG 会报错）的位置。

思路：先从 PG 元数据取 列名 -> 类型集合，再用正则抓 `x.col = y.col` / `on x.col = y.col`，
若两侧列名不同且类型集合无交集（char/varchar 视作同族），则打印出来人工确认。

用法：python3 pg-type-check.py
"""
from __future__ import annotations

import glob
import re
import subprocess

REPO = "/mnt/d/work/IdeaProjects/car-monit-backend-new"

SQL = """select column_name, data_type from information_schema.columns where table_schema='carmonit';"""


def load_types() -> dict[str, set]:
    out = subprocess.run(
        ["psql", "-h", "127.0.0.1", "-p", "5433", "-U", "postgres", "-d", "traffic", "-X", "-tAF", "|", "-c", SQL],
        capture_output=True, text=True, check=True, env=None).stdout
    types: dict[str, set] = {}
    for line in out.splitlines():
        if not line.strip():
            continue
        name, dtype = line.split("|", 1)
        types.setdefault(name, set()).add(dtype)
    return types


def family(dtypes: set) -> set:
    fam = set()
    for d in dtypes:
        fam.add("str" if d in ("character", "character varying", "text") else d)
    return fam


COMPARE = re.compile(r"\b(\w+)\.(\w+)\s*=\s*(\w+)\.(\w+)\b")


def main() -> int:
    types = load_types()
    files = sorted(glob.glob(REPO + "/ruoyi-*/src/main/resources/mapper/**/*.xml", recursive=True))
    hits = 0
    for path in files:
        for ln, line in enumerate(open(path, encoding="utf-8"), 1):
            for m in COMPARE.finditer(line):
                _, c1, _, c2 = m.groups()
                if c1 == c2:
                    continue
                t1, t2 = types.get(c1), types.get(c2)
                if not t1 or not t2:
                    continue
                # 列名类型在库内有多种可能时跳过，避免误报
                if len(family(t1)) > 1 or len(family(t2)) > 1:
                    continue
                if family(t1) != family(t2):
                    hits += 1
                    print("%s:%d  %s(%s) = %s(%s)\n    %s" % (
                        path.replace(REPO + "/", ""), ln, c1, ",".join(sorted(t1)), c2,
                        ",".join(sorted(t2)), line.strip()[:160]))
    print("可能类型不一致的等值条件: %d" % hits)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
