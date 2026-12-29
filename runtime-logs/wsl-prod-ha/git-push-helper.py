#!/usr/bin/env python3
"""用本地缓存 token 对指定仓库执行 fetch/状态检查（不打印 token）。"""
import os
import subprocess
import sys

repo_dir = sys.argv[1]
mode = sys.argv[2] if len(sys.argv) > 2 else 'status'
branch = sys.argv[3] if len(sys.argv) > 3 else 'master'
repo_name = os.path.basename(repo_dir.rstrip('/'))
remote = f"https://github.com/kai-cn/{repo_name}.git"
sys.path.insert(0, '/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs')
from gh_cred import get_token
token = get_token()
url = remote.replace("https://", "https://x-access-token:" + token + "@")

def run(args):
    r = subprocess.run(args, cwd=repo_dir, capture_output=True, text=True)
    sys.stdout.write(r.stdout[-4000:])
    sys.stderr.write(r.stderr[-4000:])
    return r.returncode

if mode == 'fetch':
    sys.exit(run(["git", "fetch", url, branch]))
if mode == 'push':
    sys.exit(run(["git", "push", url, f"HEAD:{branch}"]))
if mode == 'status':
    rc = run(["git", "fetch", url, branch])
    if rc != 0:
        sys.exit(rc)
    print("--- divergence ---")
    run(["git", "log", "--oneline", "--left-right", "--max-count=20", f"HEAD...FETCH_HEAD"])
    sys.exit(0)
