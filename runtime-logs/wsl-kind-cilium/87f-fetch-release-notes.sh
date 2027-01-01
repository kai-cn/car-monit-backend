#!/usr/bin/env bash
# @description 查看 CNPG v1.31 发布说明中与 superuser/口令 相关的条目，并用 grep.app 搜索 DisableSuperuserPassword 调用点
# @author Tencent Hunyuan Hy
# @date 2027-01-01 18:02:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87f-fetch-release-notes.sh
set -u
python3 - <<'PY'
import json,urllib.request,base64,re
def get(p):
    url=f"https://api.github.com/repos/cloudnative-pg/cloudnative-pg/contents/{p}?ref=release-1.31"
    req=urllib.request.Request(url, headers={"User-Agent":"cnpg-diag"})
    j=json.load(urllib.request.urlopen(req, timeout=40))
    return base64.b64decode(j["content"]).decode("utf-8","replace")
txt=get("docs/src/release_notes/v1.31.md")
lines=txt.splitlines()
for i,l in enumerate(lines):
    if re.search(r"superuser|password", l, re.I):
        print(f"{i+1}: {l}")
PY
echo "===== grep.app ====="
curl -sS -m 30 "https://grep.app/api/search?q=DisableSuperuserPassword" | python3 -c "
import json,sys
for h in json.load(sys.stdin).get('hits',{}).get('hits',[]):
    print(h.get('repo'), h.get('path'))
    for sn in h.get('content',{}).get('snippet','').split('\\n')[:6]:
        print('   ', sn[:150])
" 2>&1 | head -40
