# @description 从 Windows 验证持久化端口转发：front 18080 / pg 15432 TCP
# @author Tencent Hunyuan Hy
# @date 2027-01-01 10:20:00
# @usage powershell 执行
$fc = try { (Invoke-WebRequest -Uri http://localhost:18080/ -UseBasicParsing -TimeoutSec 10).StatusCode } catch { "ERR:" + $_.Exception.Message }
Write-Output ("front_18080=" + $fc)
$cap = try { (Invoke-WebRequest -Uri http://localhost:18080/prod-api/captchaImage -UseBasicParsing -TimeoutSec 10).StatusCode } catch { "ERR:" + $_.Exception.Message }
Write-Output ("front_captcha=" + $cap)
$t = Test-NetConnection 127.0.0.1 -Port 15432 -InformationLevel Quiet -WarningAction SilentlyContinue
Write-Output ("pg_15432_tcp=" + $t)
