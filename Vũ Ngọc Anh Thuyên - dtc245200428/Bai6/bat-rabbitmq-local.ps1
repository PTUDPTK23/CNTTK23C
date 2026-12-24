#Requires -Version 5.1
[CmdletBinding()]
param([string]$ThuMuc = (Join-Path $env:LOCALAPPDATA 'Bai6-RabbitMQ'))
$ErrorActionPreference='Stop'
$labDir=(Resolve-Path -LiteralPath $ThuMuc).Path
$batch=Join-Path $labDir 'rabbitmq_server-3.13.7\sbin\rabbitmq-server.bat'
if (-not (Test-Path -LiteralPath $batch)) { throw "Khong thay RabbitMQ 3.13.7 tai $labDir" }
$env:ERLANG_HOME=Join-Path $labDir 'erlang'
$env:RABBITMQ_BASE=Join-Path $labDir 'data'
$env:RABBITMQ_NODENAME='bai6lab@localhost'
$env:ERL_EPMD_PORT='44369'
$env:ERL_EPMD_ADDRESS='127.0.0.1'
$env:RABBITMQ_CONFIG_FILE=Join-Path $env:RABBITMQ_BASE 'rabbitmq.conf'
$env:RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS='+S 2:2'
$env:RABBITMQ_ENABLED_PLUGINS_FILE=Join-Path $env:RABBITMQ_BASE 'enabled_plugins'
$ports=[Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
if (@($ports | Where-Object { $_.Port -in 5672,15672 }).Count) {
    Write-Output "Cong 5672 hoac 15672 dang duoc su dung. Kiem tra http://localhost:15672 truoc khi chay them broker."
    return
}
New-Item -Path $env:RABBITMQ_BASE -ItemType Directory -Force | Out-Null
if (-not (Test-Path -LiteralPath $env:RABBITMQ_CONFIG_FILE)) {
    @('listeners.tcp.1 = 127.0.0.1:5672','management.tcp.ip = 127.0.0.1','management.tcp.port = 15672','distribution.listener.interface = 127.0.0.1','collect_statistics_interval = 1000') | Set-Content -LiteralPath $env:RABBITMQ_CONFIG_FILE -Encoding ascii
}
if (-not (Test-Path -LiteralPath $env:RABBITMQ_ENABLED_PLUGINS_FILE)) {
    '[rabbitmq_management].' | Set-Content -LiteralPath $env:RABBITMQ_ENABLED_PLUGINS_FILE -Encoding ascii
}
& $batch

