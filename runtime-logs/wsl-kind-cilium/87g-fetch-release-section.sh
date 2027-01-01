#!/usr/bin/env bash
# @description 查看 CNPG v1.31 发布说明 300-400 行（GHSA 与 superuser/口令处理变更）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:05:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87g-fetch-release-section.sh
set -u
python3 - <<'PY'
import json,urllib.request,base64
url="https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/docs/src/release_notes/v1.31.md?ref=release-1.31"
req=urllib.request.Request(url, headers={"User-Agent":"cnpg-diag"})
j=json.load(urllib.request.urlopen(req, timeout=40))
txt=base64.b64decode(j["content"]).decode("utf-8","replace")
lines=txt.splitlines()
for i in range(295, min(len(lines), 420)):
    print(f"{i+1}: {lines[i]}")
PY
