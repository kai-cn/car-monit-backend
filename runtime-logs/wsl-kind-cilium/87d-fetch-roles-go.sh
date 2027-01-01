#!/usr/bin/env bash
# @description 获取 CNPG utils/roles.go 与相关源码，理解 DisableSuperuserPassword 触发条件
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:50:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87d-fetch-roles-go.sh
set -u
python3 - <<'PY'
import json,urllib.request,base64
def get(p):
    url=f"https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/{p}?ref=release-1.31"
    req=urllib.request.Request(url, headers={"User-Agent":"cnpg-diag"})
    j=json.load(urllib.request.urlopen(req, timeout=40))
    return base64.b64decode(j["content"]).decode("utf-8","replace")
for p in ["pkg/management/postgres/utils/roles.go","pkg/specs/roles.go"]:
    txt=get(p)
    print("="*20, p)
    for i,l in enumerate(txt.splitlines(),1):
        if p.endswith("utils/roles.go") and i<=160:
            print(f"{i}: {l}")
        if p.endswith("specs/roles.go") and 300<=i<=360:
            print(f"{i}: {l}")
PY
