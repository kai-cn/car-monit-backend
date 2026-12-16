#!/usr/bin/env python3

"""
@description WSL 环境下用本地缓存 token 经 HTTPS 推送分支到 GitHub：不打印 token、不触发 GCM 账号选择弹窗。
@author Tencent Hunyuan Hy
@date 2026-12-16 16:31:00
@usage python3 runtime-logs/push-with-cached-token.py <repo_dir> <branch>
@dependencies 同目录 gh_cred.py 与 .gh_token_cache（仅当前用户可读）；git；Python3
"""
# 缓存文件位于 runtime-logs/.gh_token_cache，token 永不打印；仅从本地读取。
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from gh_cred import get_token

repo_dir, branch = sys.argv[1:3]
token = get_token()
remote = "https://github.com/kai-cn/car-monit-backend.git"
url = remote.replace("https://", "https://x-access-token:" + token + "@")

r = subprocess.run(["git", "push", url, branch], cwd=repo_dir, capture_output=True, text=True)
sys.stdout.write(r.stdout[-3000:])
sys.stderr.write(r.stderr[-3000:])
sys.exit(r.returncode)
