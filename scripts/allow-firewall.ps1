#Requires -RunAsAdministrator
<#
.SYNOPSIS
    WakeUpPC Agent가 로컬 네트워크(개인 프로필)에서 모바일 앱과 통신할 수 있도록
    Windows 방화벽 인바운드 규칙(TCP 48720, UDP 48721)을 등록합니다.
#>

$tcpRuleName = "WakeUpPC Agent HTTP/WebSocket (TCP 48720)"
$udpRuleName = "WakeUpPC Agent LAN Discovery (UDP 48721)"

if (-not (Get-NetFirewallRule -DisplayName $tcpRuleName -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName $tcpRuleName `
        -Direction Inbound -Protocol TCP -LocalPort 48720 `
        -Action Allow -Profile Private | Out-Null
    Write-Host "등록 완료: $tcpRuleName"
} else {
    Write-Host "이미 등록됨: $tcpRuleName"
}

if (-not (Get-NetFirewallRule -DisplayName $udpRuleName -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName $udpRuleName `
        -Direction Inbound -Protocol UDP -LocalPort 48721 `
        -Action Allow -Profile Private | Out-Null
    Write-Host "등록 완료: $udpRuleName"
} else {
    Write-Host "이미 등록됨: $udpRuleName"
}
