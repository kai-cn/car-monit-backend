#!/usr/bin/env python3
"""Commit and push only clean WSL documentation.

@description 将 wsl-master-fixes-20261123.md 与 docs/v3/review/16-wsl-master-fixes-20261123.md 本地提交后推送。
@author Tencent Hunyuan Hy
@date 2026-11-23 01:49:28
@usage python3 runtime-logs/push-wsl-docs-only.py
@dependencies WSL backend/api master、Git askpass。
"""
import os
import subprocess
from pathlib import Path

REPOS = [Path('/mnt/d/work/IdeaProjects/car-monit-backend-new'),
         Path('/mnt/d/work/IdeaProjects/car-monit-api')]
FILES = ['runtime-logs/wsl-master-fixes-20261123.md',
         'docs/v3/review/16-wsl-master-fixes-20261123.md']
env = dict(os.environ)
env['GIT_ASKPASS'] = '/home/dev/tools/git-askpass.sh'
env['GIT_TERMINAL_PROMPT'] = '0'

for repo in REPOS:
    """Add only documentation files, commit locally, then push."""
    subprocess.run(['git', '-C', str(repo), 'add', '-A', '--', *FILES], check=True)
    rc = subprocess.run(['git', '-C', str(repo), 'diff', '--cached', '--quiet']).returncode
    if rc:
        subprocess.run(['git', '-C', str(repo), '-c', 'user.name=Tencent Hunyuan Hy',
                        '-c', 'user.email=ai@example.local', 'commit',
                        '-m', 'docs(evidence): record WSL fix process and verification results'],
                       check=True, env=env)
    subprocess.run(['git', '-C', str(repo), 'push', 'origin', 'HEAD:master'], check=True, env=env)
    head = subprocess.check_output(['git', '-C', str(repo), 'rev-parse', '--short', 'HEAD'], text=True).strip()
    print('PUSHED', repo.name, head)
