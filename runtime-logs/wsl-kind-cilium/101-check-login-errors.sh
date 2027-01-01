#!/usr/bin/env bash
# @description 检查 backend 日志中所有 /login 请求及异常堆栈，确认真实登录 500 的原因分布
# @author Tencent Hunyuan Hy
# @date 2027-01-01 20:45:00
# @usage bash /mnt/d/work/IdeaProjects/car-monit-backend-new/runtime-logs/wsl-kind-cilium/101-check-login-errors.sh
set -u
CTX=kind-cilium-lab
NS=car-monit

echo "===== 1. all /login request completion lines ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend 2>&1 | grep -aE 'Path=/login' | tail -30

echo
echo "===== 2. exception classes logged around login/runtime handler ====="
kubectl --context "$CTX" -n "$NS" logs deploy/car-monit-backend 2>&1 | grep -aE 'CaptchaException|CaptchaExpireException|UserPasswordNotMatchException|发生未知异常|发生系统异常' | tail -30

echo
echo "===== 3. sys_logininfor latest rows (via CNPG rw) ====="
PRIM=$(kubectl --context "$CTX" -n "$NS" get cluster car-monit-pg-ha -o jsonpath='{.status.currentPrimary}')
kubectl --context "$CTX" -n "$NS" exec "$PRIM" -c postgres -- psql -U postgres -d traffic -At -c "select login_time, user_name, status, substr(coalesce(msg,''),1,20), substr(coalesce(login_location,''),1,10) from carmonit.sys_logininfor order by login_time desc limit 12;" 2>&1

echo
echo "===== 4. sys_config captcha switch in redis ====="
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli get 'sys_config:sys.account.captchaEnabled' 2>&1
kubectl --context "$CTX" -n "$NS" exec deploy/car-monit-redis -- redis-cli keys 'sys_config:*' 2>&1 | head -10
