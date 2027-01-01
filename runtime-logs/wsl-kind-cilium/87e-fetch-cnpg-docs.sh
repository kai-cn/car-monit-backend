#!/usr/bin/env bash
# @description 查阅 CNPG 1.31 发布说明与相关源码调用点（限制请求数避免 API 限流）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:58:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87e-fetch-cnpg-docs.sh
set -u
echo "===== candidate doc/go paths ====="
grep -iE 'release_notes.*1\.31|release_notes.*31' /tmp/cnpg-src/paths.txt | head -5
grep -E 'instance/(run|boot)/|postgres/instance\.go$|roles/(runnable|postgres)\.go$|bootstrap' /tmp/cnpg-src/paths.txt | head -15
python3 - <<'PY'
import json,urllib.request,base64
def get(p):
    url=f"https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/{p}?ref=release-1.31"
    req=urllib.request.Request(url, headers={"User-Agent":"cnpg-diag"})
    j=json.load(urllib.request.urlopen(req, timeout=40))
    return base64.b64decode(j["content"]).decode("utf-8","replace")

paths=[p.strip() for p in open("/tmp/cnpg-src/paths.txt") if p.strip()]
targets=[p for p in paths if p.endswith("_test.go")==False and (
    p in ("pkg/management/postgres/instance.go","pkg/management/postgres/initdb.go",
          "internal/management/controller/roles/runnable.go",
          "pkg/management/postgres/utils/roles.go")
    or "/cmd/manager/instance/run/" in p or "release_notes" in p.lower() and "1.31" in p.lower()
)]
targets=targets[:14]
print("fetching:", len(targets))
for p in targets:
    try:
        txt=get(p)
    except Exception as e:
        print("FAIL", p, e); continue
    for i,l in enumerate(txt.splitlines(),1):
        if any(k in l for k in ("DisableSuperuserPassword","superuser","Superuser","PASSWORD NULL","pwfile")):
            print(f"{p}:{i}: {l.strip()[:170]}")
PY
