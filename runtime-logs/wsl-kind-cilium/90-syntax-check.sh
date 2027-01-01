#!/usr/bin/env bash
# @description 对 wsl-kind-cilium 下 74..89 脚本做 bash -n 语法检查
# @author Tencent Hunyuan Hy
# @date 2027-01-01 19:00:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/90-syntax-check.sh
set -u
DIR=/mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium
fail=0
for f in "$DIR"/74*.sh "$DIR"/75*.sh "$DIR"/76*.sh "$DIR"/77*.sh "$DIR"/78*.sh "$DIR"/79*.sh "$DIR"/80*.sh "$DIR"/81*.sh "$DIR"/82*.sh "$DIR"/83*.sh "$DIR"/84*.sh "$DIR"/85*.sh "$DIR"/86*.sh "$DIR"/87*.sh "$DIR"/88*.sh "$DIR"/89*.sh; do
  [ -f "$f" ] || continue
  if ! bash -n "$f"; then
    echo "SYNTAX_FAIL $f"
    fail=$((fail+1))
  fi
done
echo "checked scripts, syntax_fail=$fail"
