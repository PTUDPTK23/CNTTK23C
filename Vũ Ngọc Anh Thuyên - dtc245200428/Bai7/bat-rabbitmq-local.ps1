#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$ThuMuc = (Join-Path $env:LOCALAPPDATA 'Bai6-RabbitMQ'),
    [string]$ThuMucDuLieu = (Join-Path $env:LOCALAPPDATA 'Bai7-RabbitMQ\data'),
    [string]$HostAlias = 'rmq-dtc245200428'
)
$ErrorActionPreference = 'Stop'
$labDir = (Resolve-Path -LiteralPath $ThuMuc).Path
$batch = Join-Path $labDir 'rabbitmq_server-3.13.7\sbin\rabbitmq-server.bat'
if (-not (Test-Path -LiteralPath $batch)) {
    throw "Khong thay RabbitMQ 3.13.7 tai $labDir"
}

$ports = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
if (@($ports | Where-Object { $_.Port -in 5672, 15672 }).Count) {
    Write-Output "Cong 5672 hoac 15672 dang duoc su dung. Kiem tra http://localhost:15672 truoc khi chay them broker."
    return
}

New-Item -Path $ThuMucDuLieu -ItemType Directory -Force | Out-Null
$dataDir = (Resolve-Path -LiteralPath $ThuMucDuLieu).Path
$inetrcPath = Join-Path $dataDir 'erl_inetrc'
$inetrcErl = $inetrcPath.Replace('\', '/')

@(
    "{host, {127,0,0,1}, [`"$HostAlias`"]}."
    "{lookup, [file, native]}."
) | Set-Content -LiteralPath $inetrcPath -Encoding ascii

$configPath = Join-Path $dataDir 'rabbitmq.conf'
@(
    'listeners.tcp.1 = 127.0.0.1:5672'
    'management.tcp.ip = 127.0.0.1'
    'management.tcp.port = 15672'
    'distribution.listener.interface = 127.0.0.1'
    'collect_statistics_interval = 1000'
) | Set-Content -LiteralPath $configPath -Encoding ascii

$pluginsPath = Join-Path $dataDir 'enabled_plugins'
'[rabbitmq_management].' | Set-Content -LiteralPath $pluginsPath -Encoding ascii

$env:ERLANG_HOME = Join-Path $labDir 'erlang'
$env:RABBITMQ_BASE = $dataDir
$env:RABBITMQ_NODENAME = "rabbit@$HostAlias"
$env:ERL_EPMD_PORT = '44369'
$env:ERL_EPMD_ADDRESS = '127.0.0.1'
$env:RABBITMQ_CONFIG_FILE = $configPath
$env:RABBITMQ_ENABLED_PLUGINS_FILE = $pluginsPath
$env:RABBITMQ_USE_LONGNAME = 'false'
$env:ERL_INETRC = $inetrcPath
$env:RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS = "+S 2:2"

Write-Host "[dtc245200428] Khoi dong RabbitMQ local (khong co Docker tren may)" -ForegroundColor Cyan
Write-Host "[dtc245200428] Tuong duong: docker run --name edusubmit-rabbitmq --hostname $HostAlias --rm -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management" -ForegroundColor Yellow
Write-Host "[dtc245200428] RABBITMQ_NODENAME=$env:RABBITMQ_NODENAME" -ForegroundColor Green
Write-Host "[dtc245200428] ERL_INETRC=$env:ERL_INETRC" -ForegroundColor Green
Write-Host "[dtc245200428] RABBITMQ_BASE=$env:RABBITMQ_BASE" -ForegroundColor Green
Write-Host "[dtc245200428] Dang cho Server startup complete... Quan tri: http://localhost:15672 (guest / guest)" -ForegroundColor Cyan

& $batch
