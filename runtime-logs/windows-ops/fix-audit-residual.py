#!/usr/bin/env python3
"""
@description 修复最终审核指出的旧 job success 表述，确保所有交接文档与严格对拍结论一致。
@author Tencent Hunyuan Hy
@date 2026-11-22
@usage python runtime-logs/fix-audit-residual.py
@dependencies Python 3 标准库。
"""
from pathlib import Path

FILES = [
    Path(r'D:\work\IdeaProjects\car-monit-api-java-V3\.workbuddy\memory\2026-11-22.md'),
    Path(r'D:\work\IdeaProjects\car-monit-backend-java-V3\runtime-logs\final-java-junit-crosslang-20261122.md'),
    Path(r'D:\work\IdeaProjects\car-monit-api\docs\v3\review\13-final-junit-crosslang-20261122.md'),
]
for p in FILES:
    if not p.exists():
        continue
    t = p.read_text(encoding='utf-8')
    t = t.replace('baseline + 4 个候选 job 全部 success',
                  'baseline success；严格门禁下 4 个候选 job failure，真实差异已保留')
    t = t.replace('全部 job success', 'baseline success；候选严格对拍 failure')
    p.write_text(t, encoding='utf-8')
    print('FIXED', p)
