#!/usr/bin/env bash
# @description 查看实例容器日志中是否有口令相关操作，并验证 superuser 口令在实例 restart 后是否保留
# @author Tencent Hunyuan Hy
# @date 2027-01-01 17:40:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/87b-check-promotion-pw.sh
set -u
CTX=kind-cilium-lab
NS=car-monit
CL=car-monit-pg-ha

echo "===== 1. instance logs (all instances) grep password/superuser/ALTER/promot ====="
for p in "$CL-1" "$CL-2"; do
  echo "--- $p"
  kubectl --context "$CTX" -n "$NS" logs "$p" -c postgres 2>&1 | grep -iE 'password|superuser|alter role|promot|SetSuperuser' | tail -15
done

echo
echo "===== 2. secret vs env ====="
PGPW=$(grep -E '^SPRING_DATASOURCE_DRUID_MASTER_PASSWORD=' /srv/env/wsl-prod.env | head -1 | cut -d= -f2-)
SUP=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.data.password}' | base64 -d)
echo "secret_len=${#SUP} env_len=${#PGPW} match=$([ "$SUP" = "$PGPW" ] && echo yes || echo no)"
echo "secret_ownerRefs=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.metadata.ownerReferences[*].kind}' 2>/dev/null)"
echo "secret_labels=$(kubectl --context "$CTX" -n "$NS" get secret "$CL-superuser" -o jsonpath='{.metadata.labels}' 2>/dev/null)"

echo
echo "===== 3. CNPG cluster spec superuser section (full) ====="
kubectl --context "$CTX" -n "$NS" get cluster "$CL" -o jsonpath='{.spec.superuserSecret}{"\n"}'

echo
echo "===== 4. operator version and docs hint: check managed roles? ====="
kubectl --context "$CTX" -n cnpg-system get deploy cnpg-controller-manager -o jsonpath='{.spec.template.spec.containers[0].image}{"\n"}'
