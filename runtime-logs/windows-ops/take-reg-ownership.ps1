<#
@description 获取受保护服务注册表键的所有权并授予 Administrators 完全控制，从而允许写入 Start=4 禁用服务。Windows 11 26H2 中 WaaSMedicSvc/wuauserv/BITS/UsoSvc 可用本脚本成功突破（实测 Start=4 生效）；WinDefend/wscsvc 受更强 PPL 保护，TakeOwnership 也被拒，需安全模式或组策略处理。使用 [System.Security.AccessControl.RegistryRights]::TakeOwnership + RegistrySecurity.SetSecurityDescriptor 实现。
@author Tencent Hunyuan Hy
@date 2026-11-29 18:24:00
@usage 管理员执行：powershell -ExecutionPolicy Bypass -File D:\work\runtime-logs\take-reg-ownership.ps1 -ServiceName WinDefend [-SetStart 4]
       先不带 -SetStart 获取所有权，再带 -SetStart 4 写入禁用值。
@dependencies 需管理员权限；.NET Framework RegistrySecurity（Windows PowerShell 5.1 内置）；不修改服务二进制文件。
#>
param([Parameter(Mandatory=$true)][string]$ServiceName, [int]$SetStart = -1)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName mscorlib
$path = "SYSTEM\CurrentControlSet\Services\$ServiceName"

# NOTE: TakeOwnership 权限打开键（Windows 内置机制，非第三方工具）
$reg = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey(
    $path,
    [Microsoft.Win32.RegistryKeyPermissionCheck]::ReadWriteSubTree,
    ([System.Security.AccessControl.RegistryRights]::TakeOwnership -bor [System.Security.AccessControl.RegistryRights]::ReadPermissions)
)
if (-not $reg) { throw "无法以 TakeOwnership 打开注册表键 HKLM\$path" }

try {
    $ownerSid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User
    $acl = $reg.GetAccessControl()
    $acl.SetOwner($ownerSid)
    $rule = New-Object System.Security.AccessControl.RegistryAccessRule(
        $ownerSid,
        [System.Security.AccessControl.RegistryRights]::FullControl,
        [System.Security.AccessControl.AccessControlType]::Allow
    )
    $acl.AddAccessRule($rule)
    $reg.SetAccessControl($acl)
    Write-Host "OWNERSHIP_TAKEN: $ServiceName" -ForegroundColor Green

    if ($SetStart -ge 0) {
        $reg2 = [Microsoft.Win32.Registry]::LocalMachine.OpenSubKey($path, $true)
        $reg2.SetValue('Start', $SetStart, [Microsoft.Win32.RegistryValueKind]::DWord)
        $reg2.Close()
        Write-Host "START_SET: $ServiceName = $SetStart" -ForegroundColor Green
    }
} finally {
    $reg.Close()
}
