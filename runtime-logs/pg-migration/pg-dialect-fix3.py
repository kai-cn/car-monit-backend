#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""第三轮 PG 方言修正：把含 MyBatis 参数的 concat(...) 改写成 || 拼接。

原因：JDBC 以 stringtype=unspecified 下发字符串参数（参数类型为 unknown），
而 PG 的 concat() 是 variadic "any"，无法推断 unknown 参数类型，
报 "could not determine data type of parameter $1"。
`'%' || ? || '%'` 则可以把 ? 推断为 text，行为与 MySQL 一致。

只改写“至少有一个参数是 #{...}”的 concat 调用；纯字面量/列名的 concat 保持不动。

用法：python3 pg-dialect-fix3.py [--dry-run]
"""
from __future__ import annotations

import glob
import re
import sys

REPO = "/mnt/d/work/IdeaProjects/car-monit-backend-new"
CALL = re.compile(r"\bconcat\s*\(", re.I)


def split_args(body: str) -> list[str]:
    args, depth, cur = [], 0, []
    for ch in body:
        if ch == "(":
            depth += 1
        elif ch == ")":
            depth -= 1
        if ch == "," and depth == 0:
            args.append("".join(cur).strip())
            cur = []
        else:
            cur.append(ch)
    if cur:
        args.append("".join(cur).strip())
    return args


def rewrite(text: str) -> tuple[str, int]:
    out, i, n = [], 0, 0
    while True:
        m = CALL.search(text, i)
        if not m:
            out.append(text[i:])
            break
        start = m.start()
        j, depth = m.end(), 1
        while j < len(text) and depth:
            if text[j] == "(":
                depth += 1
            elif text[j] == ")":
                depth -= 1
            j += 1
        body = text[m.end():j - 1]
        out.append(text[i:start])
        if "#{" in body:
            args = split_args(body)
            out.append("(" + " || ".join(args) + ")")
            n += 1
        else:
            out.append(text[start:j])
        i = j
    return "".join(out), n


def main() -> int:
    dry = "--dry-run" in sys.argv
    files = sorted(glob.glob(REPO + "/ruoyi-*/src/main/resources/mapper/**/*.xml", recursive=True)) + \
        sorted(glob.glob(REPO + "/car-monit-go/src/main/resources/mapper/**/*.xml", recursive=True))
    total, touched = 0, []
    for path in files:
        text = open(path, encoding="utf-8").read()
        new, n = rewrite(text)
        if n:
            total += n
            touched.append("%s (%d)" % (path.replace(REPO + "/", ""), n))
            if not dry:
                open(path, "w", encoding="utf-8", newline="").write(new)
    print("改写 concat: %d%s" % (total, "（dry-run）" if dry else ""))
    for t in touched:
        print("  * " + t)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
