#!/usr/bin/env python3
"""
@description 将工作记忆与交接文档中的旧跨语言数字替换为最终严格对拍结果。
@author Tencent Hunyuan Hy
@date 2026-11-22
@usage python runtime-logs/final-doc-sync.py
@dependencies Python 3 标准库。
"""
from pathlib import Path

FILES = [
    Path(r'D:\work\IdeaProjects\car-monit-api-java-V3\.workbuddy\memory\2026-11-22.md'),
    Path(r'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\SESSION-HANDOFF.md'),
    Path(r'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\公开仓库安全加固-任务清单.md'),
    Path(r'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\公开仓库安全加固-脚本与证据索引.md'),
    Path(r'D:\work\IdeaProjects\car-monit-backend-java-V3\docs\v3\review\12-session-handoff-20261118.md'),
    Path(r'D:\work\IdeaProjects\car-monit-api-java-V3\docs\v3\review\12-session-handoff-20261118.md'),
]
OLD = '''### 证据摘要
- backend Python：302 端点 status_match=302，exact=301，fails=0。
- backend Go：302 端点 status_match=297，fails=9。
- backend C++：302 端点 status_match=302，fails=6。
- backend Rust：302 端点 status_match=302，exact=301，fails=0；已按最终 artifact 更新。
- api Python/Go/C++/Rust 的 status_match 与 fails 见 `crosslang-evidence.md`，差异均为真实记录，未通过断言掩盖。'''
NEW = '''### 证据摘要
- 最终严格对拍结论以 `crosslang-evidence.json` / `final-java-junit-crosslang-20261122.md` 为准。
- backend Python：status_match=302、fails=0。
- backend Go：status_match=297、fails=80。
- backend C++：status_match=302、fails=6。
- backend Rust：status_match=297、fails=81。
- api Python/Go/C++/Rust：fails=49/37/50/23；全部为真实差异，严格门禁未通过。'''
for p in FILES:
    if not p.exists():
        continue
    t = p.read_text(encoding='utf-8')
    t = t.replace(OLD, NEW)
    t = t.replace('全部 job success', 'baseline success；候选严格对拍 failure')
    t = t.replace('baseline + python/go/cpp/rust 全部 job success', 'baseline success；python/go/cpp/rust 严格对拍 failure')
    p.write_text(t, encoding='utf-8')
    print('SYNCED', p)
