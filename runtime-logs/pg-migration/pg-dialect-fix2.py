#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""第二轮 PG 方言修正：解决 MySQL 隐式类型转换在 PG 下会直接报错的两类写法。

1) 列与列等值但类型不同：car_* 表的 org_id 是 varchar，sys_dept.dept_id 是 bigint，
   `d.dept_id = t.org_id` 在 PG 报 "operator does not exist: bigint = character varying"，
   统一改成 `d.dept_id::text = t.org_id`。
2) 字符型标志列（char/varchar，如 status / del_flag / visible）与数字字面量比较或赋值：
   PG 不允许 character = integer，统一把 0/1 写成 '0'/'1'。

用法：python3 pg-dialect-fix2.py [--dry-run]
"""
from __future__ import annotations

import glob
import re
import subprocess
import sys

REPO = "/mnt/d/work/IdeaProjects/car-monit-backend-new"

ORG_JOIN = re.compile(r"\b(\w+)\.dept_id\s*=\s*(\w+)\.org_id\b")


def char_columns() -> list[str]:
    sql = ("select distinct column_name from information_schema.columns "
           "where table_schema='carmonit' and data_type in ('character','character varying')")
    out = subprocess.run(["psql", "-h", "127.0.0.1", "-p", "5433", "-U", "postgres",
                          "-d", "traffic", "-X", "-tA", "-c", sql],
                         capture_output=True, text=True, check=True).stdout
    return sorted({line.strip() for line in out.splitlines() if line.strip()})


def main() -> int:
    dry = "--dry-run" in sys.argv
    cols = char_columns()
    # 只处理实际出现在 Mapper 里的列名，避免规则过长
    files = sorted(glob.glob(REPO + "/ruoyi-*/src/main/resources/mapper/**/*.xml", recursive=True))
    texts = {p: open(p, encoding="utf-8").read() for p in files}
    present = [c for c in cols if any(re.search(r"\b%s\b" % re.escape(c), t, re.I) for t in texts.values())]
    literal = re.compile(r"(?<![\w'])(%s)\s*=\s*([01])(?![\d.])" % "|".join(map(re.escape, present)), re.I)

    total_join = total_lit = 0
    touched = []
    for path, text in texts.items():
        new, n1 = ORG_JOIN.subn(r"\1.dept_id::text = \2.org_id", text)
        new, n2 = literal.subn(lambda m: "%s = '%s'" % (m.group(1), m.group(2)), new)
        if new != text:
            touched.append("%s (join=%d, literal=%d)" % (path.replace(REPO + "/", ""), n1, n2))
            total_join += n1
            total_lit += n2
            if not dry:
                with open(path, "w", encoding="utf-8", newline="") as f:
                    f.write(new)
    print("字符型标志列: %s" % ", ".join(present))
    print("org_id 关联改写: %d，标志列字面量改写: %d%s" % (total_join, total_lit, "（dry-run）" if dry else ""))
    for t in touched:
        print("  * " + t)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
