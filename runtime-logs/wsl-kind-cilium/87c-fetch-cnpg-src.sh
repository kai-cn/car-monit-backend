#!/usr/bin/env bash
# @description 经 GitHub API 获取 CNPG release-1.31 源码中 superuser 口令设置逻辑，定位 postgres 角色无口令的原因
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87c-fetch-cnpg-src.sh
set -u
REF=release-1.31
TMP=/tmp/cnpg-src
mkdir -p "$TMP"

echo "===== 1. fetch repo tree ====="
curl -sS -m 40 "https://api.github.com/repos/cloudnative-pg/cloudnative-pg/git/trees/$REF?recursive=1" -o "$TMP/tree.json"
python3 - "$TMP/tree.json" <<'PY'
import json,sys
d=json.load(open(sys.argv[1]))
paths=[t["path"] for t in d.get("tree",[]) if t.get("type")=="blob"]
open("/tmp/cnpg-src/paths.txt","w").write("\n".join(paths))
print("total_paths", len(paths))
for kw in ["superuser","initdb","password"]:
    hits=[p for p in paths if kw in p.lower()]
    print("==",kw,len(hits))
    for h in hits[:25]:
        print("  ", h)
PY

echo
echo "===== 2. fetch & grep candidate files ====="
python3 - <<'PY'
import json,urllib.request,base64,os,re
paths=[p.strip() for p in open("/tmp/cnpg-src/paths.txt") if p.strip()]
cands=[p for p in paths if p.endswith(".go") and not p.endswith("_test.go") and (
    "initdb" in p.lower() or "superuser" in p.lower() or "role" in p.lower() or "password" in p.lower()
)]
out=[]
for p in cands:
    url=f"https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/{p}?ref=release-1.31"
    try:
        req=urllib.request.Request(url, headers={"User-Agent":"cnpg-diag"})
        j=json.load(urllib.request.urlopen(req, timeout=40))
        txt=base64.b64decode(j["content"]).decode("utf-8","replace")
    except Exception as e:
        print("skip",p,e); continue
    lines=txt.splitlines()
    for i,l in enumerate(lines,1):
        if re.search(r"SuperuserSecret|superuser.*password|PASSWORD NULL|PASSWORD %|pwfile|ALTER ROLE", l, re.I):
            out.append(f"{p}:{i}: {l.strip()[:200]}")
print("\n".join(out[:80]))
PY
