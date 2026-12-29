#!/usr/bin/env python3
"""Inspect WSL master commit and status after blocked push.

@description 检查 backend/api WSL master 的提交、状态、远端差异和误纳入文件。
@author Tencent Hunyuan Hy
@date 2026-11-23 01:49:28
@usage python3 runtime-logs/inspect-wsl-repo-state.py
@dependencies WSL master clones。
"""
import subprocess
from pathlib import Path

for name in ['car-monit-backend', 'car-monit-api']:
    repo = Path('/home/dev/IdeaProjects') / name
    print('===', name, '===')
    print(subprocess.check_output(['git', '-C', str(repo), 'log', '-6', '--oneline'], text=True))
    print('STATUS')
    out = subprocess.check_output(['git', '-C', str(repo), 'status', '--porcelain'], text=True)
    print('\n'.join(out.splitlines()[:30]))
    print('REMOTE')
    print(subprocess.check_output(['git', '-C', str(repo), 'rev-parse', 'origin/master'], text=True).strip())
