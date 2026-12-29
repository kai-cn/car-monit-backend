#!/usr/bin/env python3
"""Rebuild WSL doc commits without secret-bearing session evidence.

@description 撤销含 token 的本地文档提交，移除 .workbuddy/memory/imported-evidence 等误纳入文件，重新提交并推送。
@author Tencent Hunyuan Hy
@date 2026-11-23 01:49:28
@usage python3 runtime-logs/rebuild-wsl-doc-commit.py
@dependencies WSL backend/api master、Git。
"""
import os
import re
import shutil
import subprocess
from pathlib import Path

STAMP = '2026-11-23 01:49:28'
B = Path('/mnt/d/work/IdeaProjects/car-monit-backend-new')
A = Path('/mnt/d/work/IdeaProjects/car-monit-api')


def run(repo, *args, check=True):
    """Run git command."""
    return subprocess.run(['git', '-C', str(repo), *args], check=check, text=True, capture_output=True)


def clean_repo(repo):
    """Remove untracked/imported evidence and keep only intended docs."""
    memory = repo / '.workbuddy/memory'
    if memory.exists():
        imported = memory / 'imported-evidence'
        if imported.exists():
            shutil.rmtree(imported, ignore_errors=True)
        for p in memory.iterdir():
            if p.is_file() and ('JDK' in p.name and p.suffix == '.json'):
                p.unlink(missing_ok=True)
            if p.is_file() and p.name.startswith(('dump_session_', 'extract_session_', 'extract_wsl_')):
                p.unlink(missing_ok=True)
    # Remove any malformed path created from Windows drive strings.
    for p in repo.rglob('D:*'):
        if p.is_dir():
            shutil.rmtree(p, ignore_errors=True)
        elif p.is_file():
            p.unlink(missing_ok=True)


# Backend: local commit 0ad3327 contains token evidence; reset softly to remote a66f648.
run(B, 'reset', '--soft', 'origin/master')
clean_repo(B)
run(B, 'reset')
# Re-stage only documentation deliverables.
run(B, 'add', '-A', '--', 'runtime-logs/wsl-master-fixes-20261123.md',
    'docs/v3/review/16-wsl-master-fixes-20261123.md',
    'runtime-logs/finalize-wsl-docs.py')
env = dict(os.environ)
env['GIT_ASKPASS'] = '/home/dev/tools/git-askpass.sh'
env['GIT_TERMINAL_PROMPT'] = '0'
if run(B, 'diff', '--cached', '--quiet').returncode:
    run(B, '-c', 'user.name=Tencent Hunyuan Hy', '-c', 'user.email=ai@example.local',
        'commit', '-m', 'docs(evidence): record WSL fix process and verification results')
run(B, 'push', 'origin', 'HEAD:master')
print('BACKEND', subprocess.check_output(['git', '-C', str(B), 'rev-parse', '--short', 'HEAD'], text=True).strip())

# API: commit docs normally.
clean_repo(A)
run(A, 'add', '-A', '--', 'runtime-logs/wsl-master-fixes-20261123.md',
    'docs/v3/review/16-wsl-master-fixes-20261123.md')
if run(A, 'diff', '--cached', '--quiet').returncode:
    run(A, '-c', 'user.name=Tencent Hunyuan Hy', '-c', 'user.email=ai@example.local',
        'commit', '-m', 'docs(evidence): record WSL fix process and verification results')
run(A, 'push', 'origin', 'HEAD:master')
print('API', subprocess.check_output(['git', '-C', str(A), 'rev-parse', '--short', 'HEAD'], text=True).strip())
