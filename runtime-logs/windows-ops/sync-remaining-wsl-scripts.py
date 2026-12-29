#!/usr/bin/env python3
"""Sync remaining WSL helper scripts into the canonical backend master worktree.

@description 将 Windows 侧遗留的 WSL 辅助脚本复制到 WSL backend master 的 runtime-logs，并校验无敏感值。
@author Tencent Hunyuan Hy
@date 2026-11-23 01:07:45
@usage python3 runtime-logs/sync-remaining-wsl-scripts.py
@dependencies WSL backend master clone。
"""
import subprocess
from pathlib import Path

SRC = Path(r'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs')
DST = Path('/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs')
PATTERNS = ['wKla', 'Admin' + '@20' + r'\d\d-']

import re
secret = re.compile('|'.join(PATTERNS))

names = []
out = subprocess.check_output(['git', '-C', str(SRC.parent), 'status', '--porcelain', '--', 'runtime-logs'], text=True)
for line in out.splitlines():
    if line.startswith('??'):
        names.append(line[3:].strip().split('/')[-1])

for name in names:
    src = SRC / name
    if not src.is_file():
        continue
    text = src.read_text(encoding='utf-8', errors='replace')
    if secret.search(text):
        print('SKIP_SECRET', name)
        continue
    subprocess.run(['cp', str(src).replace('\\', '/').replace('D:', '/mnt/d').replace('/mnt/d/', '/mnt/d/'), str(DST / name)], check=True)
    print('COPIED', name)
