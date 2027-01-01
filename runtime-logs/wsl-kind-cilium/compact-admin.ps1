# @description 以管理员权限压缩 openEuler ext4.vhdx（触发 UAC，请在弹窗中确认）
# @author Tencent Hunyuan Hy
# @date 2027-01-01 09:20:00
# @usage 由执行器调用
$vhdx = 'D:\wsl\openEuler-24.03-LTS-SP4\ext4.vhdx'
$dp = @"
select vdisk file="$vhdx"
attach vdisk readonly
compact vdisk
detach vdisk
exit
"@
Set-Content -Path 'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\wsl-kind-cilium\compact-admin.txt' -Value $dp -Encoding ascii
$before = [math]::Round((Get-Item $vhdx).Length/1GB,2)
diskpart /s 'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\wsl-kind-cilium\compact-admin.txt'
$after = [math]::Round((Get-Item $vhdx).Length/1GB,2)
"vhdx_before_GB=$before"
"vhdx_after_GB=$after"
Remove-Item 'D:\work\IdeaProjects\car-monit-backend-new\runtime-logs\wsl-kind-cilium\compact-admin.txt' -ErrorAction SilentlyContinue
