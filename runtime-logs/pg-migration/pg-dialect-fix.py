#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 backend 的 MyBatis Mapper XML 从 MySQL 方言改写为 PostgreSQL 方言。

只处理 ruoyi-*/src/main/resources/mapper 下的 XML，不碰 runtime-logs 里的历史备份。
每条规则带计数，便于核对命中数量。

用法：
  python3 pg-dialect-fix.py            # 执行改写并打印计数
  python3 pg-dialect-fix.py --dry-run  # 只统计不落盘
"""
from __future__ import annotations

import glob
import re
import sys

REPO = "/mnt/d/work/IdeaProjects/car-monit-backend-new"

RULES = [
    # sysdate() -> now()（PG 没有 sysdate()）
    ("sysdate", re.compile(r"\bsysdate\s*\(\s*\)", re.I), "now()"),
    # IFNULL(x, y) -> coalesce(x, y)
    ("ifnull", re.compile(r"\bifnull\s*\(", re.I), "coalesce("),
    # date_format(<参数>, '%y%m%d') -> to_char(CAST(<参数> AS timestamp), 'YYMMDD')
    ("date_format-param",
     re.compile(r"date_format\s*\(\s*(#\{params\.\w+\})\s*,\s*'%y%m%d'\s*\)", re.I),
     r"to_char(CAST(\1 AS timestamp),'YYMMDD')"),
    # date_format(<列>, '%y%m%d') -> to_char(<列>, 'YYMMDD')
    ("date_format-col",
     re.compile(r"date_format\s*\(\s*([A-Za-z_][\w.]*)\s*,\s*'%y%m%d'\s*\)", re.I),
     r"to_char(\1,'YYMMDD')"),
    # STR_TO_DATE(x, '%Y-%m-%d[ %H:%i:%s]') -> CAST(x AS timestamp)
    ("str_to_date",
     re.compile(r"STR_TO_DATE\s*\(\s*([^,]+?)\s*,\s*'%Y-%m-%d(?:\s+%H:%i:%s)?'\s*\)", re.I),
     r"CAST(\1 AS timestamp)"),
    # date_add(x, interval 1 day) -> (x + interval '1 day')
    ("date_add",
     re.compile(r"date_add\s*\(\s*(.+?)\s*,\s*interval\s+1\s+day\s*\)", re.I),
     r"(\1 + interval '1 day')"),
    # date_sub(curdate(), interval N day) -> (current_date - interval 'N day')
    ("date_sub",
     re.compile(r"date_sub\s*\(\s*curdate\(\)\s*,\s*interval\s+(\d+)\s+day\s*\)", re.I),
     r"(current_date - interval '\1 day')"),
    # LAST_DAY(x) -> 该月最后一天（保留 MySQL 的 date 语义）
    ("last_day",
     re.compile(r"LAST_DAY\s*\(\s*([^)]+?)\s*\)", re.I),
     r"((date_trunc('month', CAST(\1 AS timestamp)) + interval '1 month' - interval '1 day')::date)"),
    # group_concat(x SEPARATOR ',') -> string_agg(x, ',')
    ("group_concat",
     re.compile(r"group_concat\s*\(\s*(.+?)\s+SEPARATOR\s+'([^']*)'\s*\)", re.I),
     r"string_agg(\1, '\2')"),
    # group_concat(x) -> string_agg(x::text, ',')（无 SEPARATOR 的写法）
    ("group_concat-plain",
     re.compile(r"group_concat\s*\(\s*(.+?)\s*\)", re.I),
     r"string_agg(\1::text, ',')"),
    # find_in_set(a, b) > 0 -> (a = ANY (string_to_array(b, ',')))
    ("find_in_set-gt",
     re.compile(r"find_in_set\s*\(\s*([^,]+?)\s*,\s*([^)]+?)\s*\)\s*>\s*0", re.I),
     r"(\1 = ANY (string_to_array(\2, ',')))"),
    # find_in_set(a, b) -> (a = ANY (string_to_array(b, ',')))
    ("find_in_set",
     re.compile(r"find_in_set\s*\(\s*([^,]+?)\s*,\s*([^)]+?)\s*\)", re.I),
     r"(\1 = ANY (string_to_array(\2, ',')))"),
    # LIMIT offset, size -> LIMIT size OFFSET offset
    ("limit-offset",
     re.compile(r"LIMIT\s+(#\{[\w.]+\})\s*,\s*(#\{[\w.]+\})", re.I),
     r"LIMIT \2 OFFSET \1"),
    # GROUP BY x WITH ROLLUP -> GROUP BY ROLLUP(x)
    ("with-rollup",
     re.compile(r"GROUP\s+BY\s+(\w+)\s+WITH\s+ROLLUP", re.I),
     r"GROUP BY ROLLUP(\1)"),
    # TIMESTAMPDIFF(DAY, a, DATE_FORMAT(NOW(),'%Y-%m-%d')) -> (CURRENT_DATE - a::date)
    ("timestampdiff",
     re.compile(r"TIMESTAMPDIFF\s*\(\s*DAY\s*,\s*([\w.]+)\s*,\s*DATE_FORMAT\s*\(\s*NOW\(\)\s*,\s*'%Y-%m-%d'\s*\)\s*\)", re.I),
     r"(CURRENT_DATE - (\1)::date)"),
]


def main() -> int:
    dry = "--dry-run" in sys.argv
    files = sorted(glob.glob(REPO + "/ruoyi-*/src/main/resources/mapper/**/*.xml", recursive=True))
    totals: dict[str, int] = {name: 0 for name, _, _ in RULES}
    touched: list[str] = []
    for path in files:
        with open(path, encoding="utf-8") as f:
            text = orig = f.read()
        for name, pattern, repl in RULES:
            text, n = pattern.subn(repl, text)
            if n:
                totals[name] += n
        if text != orig:
            touched.append(path.replace(REPO + "/", ""))
            if not dry:
                with open(path, "w", encoding="utf-8", newline="") as f:
                    f.write(text)
    print("文件数: %d, 改写文件数: %d%s" % (len(files), len(touched), " (dry-run)" if dry else ""))
    for name, count in totals.items():
        print("  %-18s %d" % (name, count))
    for t in touched:
        print("  * " + t)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
