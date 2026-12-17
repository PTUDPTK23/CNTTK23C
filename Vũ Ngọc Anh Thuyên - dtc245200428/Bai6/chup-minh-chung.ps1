#Requires -Version 5.1
<#
.SYNOPSIS
    Script ho tro chay lai tung moc minh chung Bai 6 (RabbitMQ + Worker Service + EduSubmit)
    bang file thuc thi da build, quan ly dung PID, doi dieu kien queue/log co timeout
    va dung tai cac moc on dinh de chup bang Win + Shift + S.
.NOTES
    Chay tai thu muc Bai6/: .\chup-minh-chung.ps1
#>

[CmdletBinding()]
param(
    [string]$RabbitMqHost = "localhost",
    [string]$ContainerName = "edusubmit-rabbitmq",
    [switch]$NoInteractiveMenu
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$Bai6Dir      = Split-Path -Parent $MyInvocation.MyCommand.Path
$DemoDir      = Join-Path $Bai6Dir "TaskQueueDemo"
$EduDir       = Join-Path $Bai6Dir "AsyncQueueSubmissionSystem"
$NotifDir     = Join-Path $Bai6Dir "Experiments\Notification.Worker"
$NotifProj    = Join-Path $NotifDir "Notification.Worker.csproj"
$ImgDir       = Join-Path $Bai6Dir "minh-chung"
$LogDir       = Join-Path $ImgDir "logs"

$MessageSenderExe      = Join-Path $DemoDir "src\MessageSender\bin\Debug\net10.0\MessageSender.exe"
$TaskProcessorExe      = Join-Path $DemoDir "src\TaskProcessor\bin\Debug\net10.0\TaskProcessor.exe"
$SubmissionApiProjectDir = Join-Path $EduDir "src\Submission.Api"
$SubmissionApiExe      = Join-Path $SubmissionApiProjectDir "bin\Debug\net10.0\Submission.Api.exe"
$GradingWorkerExe      = Join-Path $EduDir "src\Grading.Worker\bin\Debug\net10.0\Grading.Worker.exe"
$NotificationWorkerExe = Join-Path $NotifDir "bin\Debug\net10.0\Notification.Worker.exe"

New-Item -ItemType Directory -Path $ImgDir, $LogDir -Force | Out-Null
Add-Type -AssemblyName System.Net.Http

function Write-Banner([string]$Title) {
    Write-Host ""
    Write-Host ("=" * 78) -ForegroundColor Cyan
    Write-Host "  $Title" -ForegroundColor Yellow
    Write-Host ("=" * 78) -ForegroundColor Cyan
}

function Pause-ForScreenshot {
    param(
        [string]$FileName,
        [string]$Instructions
    )
    $targetPath = Join-Path $ImgDir $FileName
    Write-Host ""
    Write-Host ">>> CAN CHUP ANH: $FileName" -ForegroundColor Green
    Write-Host "    Duong dan luu: $targetPath" -ForegroundColor White
    Write-Host "    Noi dung can ro: $Instructions" -ForegroundColor Gray
    Write-Host "    Thao tac: Dung Win + Shift + S -> chup dung vung lien quan -> luu thanh '$FileName'." -ForegroundColor Yellow
    [void](Read-Host "    Nhan Enter sau khi da luu anh de tiep tuc")
}

function Test-TcpPort([string]$TargetHost, [int]$Port) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $iar = $client.BeginConnect($TargetHost, $Port, $null, $null)
        if ($iar.AsyncWaitHandle.WaitOne(1200, $false)) {
            $client.EndConnect($iar)
            return $true
        }
        return $false
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Ensure-BuiltArtifacts {
    $targets = @(
        @{ Exe = $MessageSenderExe;      BuildTarget = (Join-Path $DemoDir "TaskQueueDemo.slnx") },
        @{ Exe = $TaskProcessorExe;      BuildTarget = (Join-Path $DemoDir "TaskQueueDemo.slnx") },
        @{ Exe = $SubmissionApiExe;      BuildTarget = (Join-Path $EduDir "AsyncQueueSubmissionSystem.slnx") },
        @{ Exe = $GradingWorkerExe;      BuildTarget = (Join-Path $EduDir "AsyncQueueSubmissionSystem.slnx") },
        @{ Exe = $NotificationWorkerExe; BuildTarget = $NotifProj }
    )

    $builtTargets = @{}
    foreach ($item in $targets) {
        if (-not (Test-Path $item.Exe) -and -not $builtTargets.ContainsKey($item.BuildTarget)) {
            Write-Host "[BUILD] Dang build $($item.BuildTarget)..." -ForegroundColor Cyan
            & dotnet build $item.BuildTarget --verbosity minimal
            if ($LASTEXITCODE -ne 0) {
                throw "Build that bai: $($item.BuildTarget)"
            }
            $builtTargets[$item.BuildTarget] = $true
        }
    }

    foreach ($item in $targets) {
        if (-not (Test-Path $item.Exe)) {
            throw "Khong tim thay file thuc thi sau khi build: $($item.Exe)"
        }
    }
}

function Ensure-RabbitMqReady {
    if (-not (Test-TcpPort $RabbitMqHost 5672)) {
        Write-Host ""
        Write-Host "[LOI] Khong thay RabbitMQ dang chay tai ${RabbitMqHost}:5672." -ForegroundColor Red
        Write-Host "Hay chay lenh sau trong PowerShell (neu dung Docker Desktop):" -ForegroundColor Yellow
        Write-Host "  docker run -d --name $ContainerName -p 127.0.0.1:5672:5672 -p 127.0.0.1:15672:15672 rabbitmq:3-management" -ForegroundColor Cyan
        Write-Host "Hoac khoi dong dich vu RabbitMQ cuc bo roi thu lai." -ForegroundColor Gray
        return $false
    }
    return $true
}

function Get-QueueStats([string]$QueueName) {
    $uri = "http://${RabbitMqHost}:15672/api/queues/%2F/$([Uri]::EscapeDataString($QueueName))"
    $pair = "guest:guest"
    $auth = [Convert]::ToBase64String([System.Text.Encoding]::ASCII.GetBytes($pair))

    $handler = New-Object System.Net.Http.HttpClientHandler
    $client = New-Object System.Net.Http.HttpClient($handler)
    $client.Timeout = [TimeSpan]::FromSeconds(3)
    try {
        $req = New-Object System.Net.Http.HttpRequestMessage("GET", $uri)
        $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue("Basic", $auth)
        $res = $client.SendAsync($req).GetAwaiter().GetResult()
        $code = [int]$res.StatusCode

        if ($code -eq 200) {
            $jsonText = $res.Content.ReadAsStringAsync().GetAwaiter().GetResult()
            $q = $jsonText | ConvertFrom-Json
            return [PSCustomObject]@{
                Reachable = $true
                Exists    = $true
                Status    = "OK"
                Error     = $null
                Name      = [string]$q.name
                Ready     = [int]$q.messages_ready
                Unacked   = [int]$q.messages_unacknowledged
                Consumers = [int]$q.consumers
                Durable   = [bool]$q.durable
            }
        }

        if ($code -eq 404) {
            return [PSCustomObject]@{
                Reachable = $true
                Exists    = $false
                Status    = "NOT_FOUND"
                Error     = $null
                Name      = $QueueName
                Ready     = 0
                Unacked   = 0
                Consumers = 0
                Durable   = $false
            }
        }

        $mgmtErr = "HTTP $code $($res.ReasonPhrase) tu Management API 15672"
    } catch {
        $mgmtErr = $_.Exception.Message
    } finally {
        $client.Dispose()
        $handler.Dispose()
    }

    if (Get-Command docker -ErrorAction SilentlyContinue) {
        try {
            $out = & docker exec $ContainerName rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers 2>&1
            if ($LASTEXITCODE -eq 0) {
                foreach ($line in $out) {
                    if ($line -match "^$([Regex]::Escape($QueueName))\s+(\d+)\s+(\d+)\s+(\d+)") {
                        return [PSCustomObject]@{
                            Reachable = $true
                            Exists    = $true
                            Status    = "OK"
                            Error     = $null
                            Name      = $QueueName
                            Ready     = [int]$Matches[1]
                            Unacked   = [int]$Matches[2]
                            Consumers = [int]$Matches[3]
                            Durable   = $true
                        }
                    }
                }
                return [PSCustomObject]@{
                    Reachable = $true
                    Exists    = $false
                    Status    = "NOT_FOUND"
                    Error     = $null
                    Name      = $QueueName
                    Ready     = 0
                    Unacked   = 0
                    Consumers = 0
                    Durable   = $false
                }
            }
        } catch {}
    }

    return [PSCustomObject]@{
        Reachable = $false
        Exists    = $false
        Status    = "UNREACHABLE"
        Error     = $mgmtErr
        Name      = $QueueName
        Ready     = -1
        Unacked   = -1
        Consumers = -1
        Durable   = $false
    }
}

function Show-QueueStats([string]$QueueName) {
    $st = Get-QueueStats $QueueName
    switch ($st.Status) {
        "OK" {
            Write-Host ("[Queue] {0} | Ready={1} | Unacked={2} | Consumers={3}" -f $st.Name, $st.Ready, $st.Unacked, $st.Consumers) -ForegroundColor Magenta
        }
        "NOT_FOUND" {
            Write-Host ("[Queue] {0} chua duoc khai bao tren broker (NOT_FOUND, Ready=0, Unacked=0)." -f $st.Name) -ForegroundColor DarkYellow
        }
        default {
            Write-Host ("[Queue] KHONG DOC DUOC THONG KE '{0}': {1}" -f $st.Name, $st.Error) -ForegroundColor Red
        }
    }
    return $st
}

function Wait-QueueCondition {
    param(
        [string]$QueueName,
        [scriptblock]$Predicate,
        [string]$Description,
        [int]$TimeoutSeconds = 20
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $lastStats = $null
    while ((Get-Date) -lt $deadline) {
        $st = Get-QueueStats $QueueName
        $lastStats = $st
        if ($st.Reachable -and (& $Predicate $st)) {
            return $st
        }
        Start-Sleep -Milliseconds 350
    }

    if ($null -ne $lastStats -and -not $lastStats.Reachable) {
        throw "Khong doc duoc thong ke hang doi '$QueueName' trong ${TimeoutSeconds}s (UNREACHABLE: $($lastStats.Error))."
    }
    $summary = if ($lastStats) { "Status=$($lastStats.Status), Ready=$($lastStats.Ready), Unacked=$($lastStats.Unacked), Consumers=$($lastStats.Consumers)" } else { "Khong co du lieu" }
    throw "Het thoi gian cho (${TimeoutSeconds}s) cho dieu kien '$Description' tren '$QueueName'. Trang thai cuoi: $summary"
}

function Wait-LogPattern {
    param(
        [string]$LogPath,
        [string]$Pattern,
        [int]$TimeoutSeconds = 20,
        [string]$Description = $Pattern
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-Path $LogPath) {
            $raw = Get-Content $LogPath -Raw -ErrorAction SilentlyContinue
            if ($raw -and ($raw -match $Pattern)) {
                return $true
            }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "Het thoi gian cho (${TimeoutSeconds}s) log khop '$Description' trong '$LogPath'."
}

function Wait-SubmissionAcks {
    param([string[]]$LogPaths, [int[]]$SubmissionIds, [int]$TimeoutSeconds = 35)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        $acked = @(
            foreach ($logPath in $LogPaths) {
                if (Test-Path -LiteralPath $logPath) {
                    foreach ($line in (Get-Content -LiteralPath $logPath)) {
                        if ($line -match 'Da ACK submission (\d+)\b') { [int]$Matches[1] }
                    }
                }
            }
        )
        if ($acked.Count -eq $SubmissionIds.Count -and
            @(Compare-Object ($SubmissionIds | Sort-Object) ($acked | Sort-Object)).Count -eq 0) {
            return
        }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "ACK timeout. Expected: $($SubmissionIds -join ', ') | Observed: $($acked -join ', ')"
}

function Open-QueuesPage {
    if (Test-TcpPort $RabbitMqHost 15672) {
        Write-Host "Dang mo trang quan tri RabbitMQ: http://${RabbitMqHost}:15672/#/queues (guest / guest)" -ForegroundColor Cyan
        Start-Process "http://${RabbitMqHost}:15672/#/queues"
    } else {
        Write-Host "Khong truy cap duoc cong 15672; dung lenh: docker exec $ContainerName rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers" -ForegroundColor DarkYellow
    }
}

function Start-DirectProcess {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$ArgumentList = @(),
        [Parameter(Mandatory = $true)][string]$WorkingDirectory,
        [hashtable]$Environment = @{},
        [switch]$Hidden,
        [string]$RedirectStdout = $null,
        [string]$RedirectStderr = $null
    )
    if (-not (Test-Path $FilePath)) {
        throw "Khong tim thay file thuc thi: $FilePath"
    }

    $backup = @{}
    foreach ($k in $Environment.Keys) {
        $backup[$k] = [Environment]::GetEnvironmentVariable($k, "Process")
        [Environment]::SetEnvironmentVariable($k, [string]$Environment[$k], "Process")
    }

    try {
        $params = @{
            FilePath         = $FilePath
            WorkingDirectory = $WorkingDirectory
            PassThru         = $true
        }
        if ($ArgumentList -and $ArgumentList.Count -gt 0) {
            $params.ArgumentList = $ArgumentList
        }
        if ($Hidden) {
            $params.WindowStyle = "Hidden"
        }
        if (-not [string]::IsNullOrWhiteSpace($RedirectStdout)) {
            $params.RedirectStandardOutput = $RedirectStdout
        }
        if (-not [string]::IsNullOrWhiteSpace($RedirectStderr)) {
            $params.RedirectStandardError = $RedirectStderr
        }
        $proc = Start-Process @params
        return $proc
    } finally {
        foreach ($k in $backup.Keys) {
            [Environment]::SetEnvironmentVariable($k, $backup[$k], "Process")
        }
    }
}

function Stop-Spawned([array]$Procs) {
    foreach ($p in $Procs) {
        if ($null -eq $p) { continue }
        try {
            $p.Refresh()
            if (-not $p.HasExited) {
                Write-Host ("[Cleanup] Dang dung PID={0} ({1})..." -f $p.Id, $p.ProcessName) -ForegroundColor DarkGray
                Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
                [void]$p.WaitForExit(3000)
            }
        } catch {
            # Ignore if already exited
        }
    }
}

function Ensure-SubmissionApi {
    if (Test-TcpPort "127.0.0.1" 5000) {
        Write-Host "[API] Submission.Api da chay san tai http://localhost:5000 (khong thuoc script quan ly -> khong tu dung khi ket thuc moc)." -ForegroundColor Green
        return $null
    }
    Ensure-BuiltArtifacts
    $apiOut = Join-Path $LogDir "submission-api.out.log"
    $apiErr = Join-Path $LogDir "submission-api.err.log"
    Remove-Item $apiOut, $apiErr -Force -ErrorAction SilentlyContinue

    Write-Host "[API] Dang khoi dong truc tiep Submission.Api.exe tai http://localhost:5000..." -ForegroundColor Cyan
    $proc = Start-DirectProcess `
        -FilePath $SubmissionApiExe `
        -WorkingDirectory $SubmissionApiProjectDir `
        -Environment @{
            "RabbitMq__HostName"     = $RabbitMqHost
            "ASPNETCORE_ENVIRONMENT" = "Development"
            "ASPNETCORE_URLS"        = "http://localhost:5000"
        } `
        -Hidden `
        -RedirectStdout $apiOut `
        -RedirectStderr $apiErr

    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 300
        if ($proc.HasExited) {
            $errText = (Get-Content $apiErr -Raw -ErrorAction SilentlyContinue)
            throw "Submission.Api.exe thoat som (ExitCode=$($proc.ExitCode)): $errText"
        }
        try {
            $resp = Invoke-WebRequest -Uri "http://localhost:5000/" -UseBasicParsing -TimeoutSec 2
            if ($resp.StatusCode -eq 200) {
                Write-Host "[API] Submission.Api.exe da san sang (PID=$($proc.Id)) tai http://localhost:5000." -ForegroundColor Green
                return $proc
            }
        } catch {}
    }

    Stop-Spawned @($proc)
    throw "Khong khoi dong duoc Submission.Api.exe tai http://localhost:5000."
}

function New-SubmissionPayloadJson {
    param(
        [int]$AssignmentId = 1,
        [string]$StudentId = "SV001",
        [string]$AnswerText = "Em dung RabbitMQ de chuyen viec cham bai sang worker nen.",
        [Nullable[int]]$Priority = $null
    )
    $payload = [ordered]@{
        assignmentId = $AssignmentId
        studentId    = $StudentId
        answerText   = $AnswerText
    }
    if ($null -ne $Priority) {
        $payload.priority = [int]$Priority
    }
    return ($payload | ConvertTo-Json -Compress)
}

function Post-Submission {
    param(
        [int]$AssignmentId = 1,
        [string]$StudentId = "SV001",
        [string]$AnswerText = "Em dung RabbitMQ de chuyen viec cham bai sang worker nen.",
        [Nullable[int]]$Priority = $null
    )
    $json = New-SubmissionPayloadJson -AssignmentId $AssignmentId -StudentId $StudentId -AnswerText $AnswerText -Priority $Priority

    $client = New-Object System.Net.Http.HttpClient
    $client.Timeout = [TimeSpan]::FromSeconds(15)
    try {
        $req = New-Object System.Net.Http.HttpRequestMessage("POST", "http://localhost:5000/api/submissions")
        $req.Content = New-Object System.Net.Http.StringContent($json, [System.Text.Encoding]::UTF8, "application/json")
        $res = $client.SendAsync($req).GetAwaiter().GetResult()
        $body = $res.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $loc = if ($res.Headers.Location) { $res.Headers.Location.ToString() } else { "" }
        $parsed = $null
        try { $parsed = $body | ConvertFrom-Json } catch {}
        $sid = if ($parsed -and $parsed.PSObject.Properties["submissionId"]) { [int]$parsed.submissionId } else { $null }
        $statusCode = [int]$res.StatusCode
        $ok = ($statusCode -eq 202) -and ($null -ne $sid)
        return [PSCustomObject]@{
            Ok           = $ok
            StatusCode   = $statusCode
            ReasonPhrase = $res.ReasonPhrase
            Location     = $loc
            PayloadJson  = $json
            Body         = $body
            SubmissionId = $sid
        }
    } finally {
        $client.Dispose()
    }
}

# ==================== CAC MOC CHUP ANH ====================

function Run-Moc02 {
    Write-Banner "MOC 02: TaskQueueDemo - Gui 5 viec khi CHUA bat TaskProcessor (Ready=5)"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $st = Show-QueueStats "demo.task.queue"
    if (-not $st.Reachable) {
        Write-Host "[LOI] Khong doc duoc trang thai queue tu Management API/rabbitmqctl." -ForegroundColor Red
        return
    }
    if ($st.Consumers -gt 0 -or $st.Ready -gt 0 -or $st.Unacked -gt 0) {
        Write-Host "[CANH BAO] Hay dam bao khong co TaskProcessor dang chay va demo.task.queue dang trong (Ready=0, Unacked=0) truoc khi gui." -ForegroundColor Yellow
        [void](Read-Host "Nhan Enter khi da san sang")
    }

    $env:RabbitMQ__HostName = $RabbitMqHost
    $out = & $MessageSenderExe 5 2>&1
    $out | Tee-Object -FilePath (Join-Path $LogDir "02-demo-ready5.log") | Write-Host
    if ($LASTEXITCODE -ne 0) {
        throw "MessageSender.exe that bai (ExitCode=$LASTEXITCODE)."
    }

    $after = Wait-QueueCondition -QueueName "demo.task.queue" -Description "Ready = 5, Unacked = 0" -TimeoutSeconds 10 -Predicate {
        param($q) $q.Exists -and $q.Ready -eq 5 -and $q.Unacked -eq 0
    }
    Show-QueueStats "demo.task.queue" | Out-Null
    Write-Host ("[OK] Queue da dat Ready={0}, Unacked={1}, Consumers={2}" -f $after.Ready, $after.Unacked, $after.Consumers) -ForegroundColor Green
    Open-QueuesPage
    Pause-ForScreenshot -FileName "02-demo-ready5.png" -Instructions "Tab Queues hien thi demo.task.queue voi Ready=5, Unacked=0, Consumers=0 (chua bat TaskProcessor)."
}

function Run-Moc03 {
    Write-Banner "MOC 03: TaskQueueDemo - Chay W1, W2; thu 3 gap 3, 1 tam-thoi, hong"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $procs = @()
    try {
        $w1 = Start-DirectProcess -FilePath $TaskProcessorExe -WorkingDirectory (Join-Path $DemoDir "src\TaskProcessor") -Environment @{
            "RabbitMQ__HostName" = $RabbitMqHost
            "WORKER_WINDOW_TITLE" = "TaskProcessor - W1"
        }
        $procs += $w1
        $w2 = Start-DirectProcess -FilePath $TaskProcessorExe -ArgumentList @("--Worker:Name=W2") -WorkingDirectory (Join-Path $DemoDir "src\TaskProcessor") -Environment @{
            "RabbitMQ__HostName" = $RabbitMqHost
            "WORKER_WINDOW_TITLE" = "TaskProcessor - W2"
        }
        $procs += $w2

        Write-Host "Dang cho W1 (PID=$($w1.Id)) va W2 (PID=$($w2.Id)) ket noi vao demo.task.queue..." -ForegroundColor Cyan
        [void](Wait-QueueCondition -QueueName "demo.task.queue" -Description "Consumers >= 2" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Consumers -eq 2
        })
        [void](Wait-QueueCondition -QueueName "demo.task.queue" -Description "Xu ly het viec ton (Ready=0, Unacked=0)" -TimeoutSeconds 30 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })
        Show-QueueStats "demo.task.queue" | Out-Null

        $env:RabbitMQ__HostName = $RabbitMqHost
        Write-Host "Gui 3 gap 3 (uu tien 3 -> 1s/viec)..." -ForegroundColor Cyan
        & $MessageSenderExe 3 gap 3
        if ($LASTEXITCODE -ne 0) { throw "MessageSender '3 gap 3' that bai." }
        [void](Wait-QueueCondition -QueueName "demo.task.queue" -Description "Xong 3 gap 3" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })

        Write-Host "Gui 1 tam-thoi (NACK requeue=true -> GIAO LAI -> ACK)..." -ForegroundColor Cyan
        & $MessageSenderExe 1 tam-thoi
        if ($LASTEXITCODE -ne 0) { throw "MessageSender '1 tam-thoi' that bai." }
        [void](Wait-QueueCondition -QueueName "demo.task.queue" -Description "Xong 1 tam-thoi" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })

        Write-Host "Gui hong (JSON loi -> NACK requeue=false)..." -ForegroundColor Cyan
        & $MessageSenderExe hong
        if ($LASTEXITCODE -ne 0) { throw "MessageSender 'hong' that bai." }
        [void](Wait-QueueCondition -QueueName "demo.task.queue" -Description "Loai xong hong" -TimeoutSeconds 15 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })

        Show-QueueStats "demo.task.queue" | Out-Null
        Pause-ForScreenshot -FileName "03-demo-worker.png" -Instructions "Hai cua so TaskProcessor W1 (PID=$($w1.Id)) va W2 (PID=$($w2.Id)) the hien chia viec, uu tien 3 (1s), ACK, NACK (requeue=true -> GIAO LAI) va loai JSON hong (requeue=false)."
    } finally {
        Write-Host "Ban co the nhan Ctrl+C trong cua so W1/W2 de xem tong so viec xong va so lan NACK truoc khi dong." -ForegroundColor Gray
        [void](Read-Host "Nhan Enter de dong W1 va W2")
        Stop-Spawned $procs
    }
}

function Run-Moc04And05 {
    Write-Banner "MOC 04 & 05: Submission.Api (202 Accepted, GET 200) & BT1 Priority=3"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $procs = @()
    $w1Log = Join-Path $LogDir "moc04-05-w1.log"
    Remove-Item $w1Log -Force -ErrorAction SilentlyContinue
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $w1 = Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName"    = $RabbitMqHost
            "WORKER_NAME"           = "W1"
            "GRADING_DELAY_SECONDS" = "2"
            "WORKER_WINDOW_TITLE"   = "Grading.Worker - W1 (Moc 04-05)"
            "WORKER_LOG_FILE"       = $w1Log
        }
        $procs += $w1

        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Consumers >= 1" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Consumers -ge 1
        })

        Write-Host "Gui ca 2 (bo priority -> mac dinh 1):" -ForegroundColor Cyan
        $r1 = Post-Submission -StudentId "SV001" -AnswerText "Hang doi RabbitMQ giup tach viec tiep nhan bai nop ra khoi qua trinh cham bai nen."
        if (-not $r1.Ok) {
            throw "POST ca 2 that bai: HTTP $($r1.StatusCode) $($r1.Body)"
        }
        Write-Host ("  POST -> {0} {1} | Location: {2}" -f $r1.StatusCode, $r1.ReasonPhrase, $r1.Location) -ForegroundColor Green
        Write-Host ("  Body -> {0}" -f $r1.Body)

        $getRes = Invoke-WebRequest -Uri "http://localhost:5000/api/submissions/$($r1.SubmissionId)" -UseBasicParsing
        Write-Host ("  GET /api/submissions/{0} -> {1} | {2}" -f $r1.SubmissionId, $getRes.StatusCode, $getRes.Content) -ForegroundColor Green

        [void](Wait-LogPattern -LogPath $w1Log -Pattern "Da ACK submission $($r1.SubmissionId)\b" -TimeoutSeconds 20 -Description "W1 Da ACK submission $($r1.SubmissionId)")
        Pause-ForScreenshot -FileName "04-api-202.png" -Instructions "Phan hoi POST 202 Accepted (Location, submissionId, Processing, statusUrl) va GET dung ID tra 200 (khuyen nghi chup trong VS Code REST Client voi requests.http)."

        Write-Host "Gui ca 5 (BT1 priority = 3):" -ForegroundColor Cyan
        $r2 = Post-Submission -StudentId "SV001" -AnswerText "Em dùng RabbitMQ để chuyển việc chấm bài sang worker." -Priority 3
        if (-not $r2.Ok) {
            throw "POST ca 5 (priority=3) that bai: HTTP $($r2.StatusCode) $($r2.Body)"
        }
        Write-Host ("  POST (priority=3) -> {0} {1} | Location: {2}" -f $r2.StatusCode, $r2.ReasonPhrase, $r2.Location) -ForegroundColor Green
        Write-Host ("  Body -> {0}" -f $r2.Body)

        [void](Wait-LogPattern -LogPath $w1Log -Pattern "Da ACK submission $($r2.SubmissionId)\b" -TimeoutSeconds 20 -Description "W1 Da ACK submission $($r2.SubmissionId)")
        Pause-ForScreenshot -FileName "05-bt1-priority3.png" -Instructions "Phan hoi 202 cua ca priority=3 va log 'Da cham submission $($r2.SubmissionId): score=8 ... priority=3' + Da ACK o cua so Grading.Worker."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc08And09 {
    Write-Banner "MOC 08 & 09: Tat worker -> Gui 3 bai (Ready=3) -> Bat lai worker (Cham het)"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $procs = @()
    $w1Log = Join-Path $LogDir "moc08-09-w1.log"
    Remove-Item $w1Log -Force -ErrorAction SilentlyContinue
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $st = Show-QueueStats "edusubmit.grading.jobs"
        if (-not $st.Reachable) {
            throw "Khong doc duoc thong ke edusubmit.grading.jobs: $($st.Error)"
        }
        if ($st.Consumers -gt 0 -or $st.Ready -gt 0 -or $st.Unacked -gt 0) {
            Write-Host "[CANH BAO] Hay tat het Grading.Worker (Consumers=0) va de queue trong (Ready=0, Unacked=0) truoc khi chay moc 08." -ForegroundColor Red
            [void](Read-Host "Nhan Enter sau khi da san sang")
        }

        $ids = @()
        for ($i = 1; $i -le 3; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV10{0}" -f $i) -AnswerText ("Bai nop thu $i khi worker dang tat de kiem chung tach roi thoi gian voi RabbitMQ.") -Priority 1
            if (-not $r.Ok) {
                throw "POST bai thu $i that bai (HTTP $($r.StatusCode)): $($r.Body). Khong tiep tuc moc 08!"
            }
            Write-Host ("  Bai {0}: HTTP {1} -> ID={2} | {3}" -f $i, $r.StatusCode, $r.SubmissionId, $r.Body) -ForegroundColor Green
            $ids += $r.SubmissionId
        }
        Write-Host ("=> 3 submissionId hop le da gui: {0}" -f ($ids -join ", ")) -ForegroundColor Yellow

        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=3, Unacked=0, Consumers=0" -TimeoutSeconds 10 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 3 -and $q.Unacked -eq 0 -and $q.Consumers -eq 0
        })
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Open-QueuesPage
        Pause-ForScreenshot -FileName "08-edusubmit-ready3.png" -Instructions "Tab Queues co edusubmit.grading.jobs voi Ready=3, Unacked=0, Consumers=0 (chua bat worker)."

        $w1 = Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName"    = $RabbitMqHost
            "WORKER_NAME"           = "W1"
            "GRADING_DELAY_SECONDS" = "2"
            "WORKER_WINDOW_TITLE"   = "Grading.Worker - W1 (Cham 3 bai ton)"
            "WORKER_LOG_FILE"       = $w1Log
        }
        $procs += $w1

        foreach ($sid in $ids) {
            [void](Wait-LogPattern -LogPath $w1Log -Pattern "Da ACK submission $sid\b" -TimeoutSeconds 25 -Description "Da ACK submission $sid")
        }
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=0, Unacked=0" -TimeoutSeconds 15 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Pause-ForScreenshot -FileName "09-cham-het.png" -Instructions "Du 3 dong 'Da cham' va 'Da ACK' khop dung 3 ID ($($ids -join ', ')) va trang thai queue Ready=0, Unacked=0."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc10 {
    Write-Banner "MOC 10 (BT2): 3 Grading.Worker (W1, W2, W3) chia nhau 10 bai"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $procs = @()
    $w1Log = Join-Path $LogDir "bt2-w1.log"
    $w2Log = Join-Path $LogDir "bt2-w2.log"
    $w3Log = Join-Path $LogDir "bt2-w3.log"
    Remove-Item $w1Log, $w2Log, $w3Log -Force -ErrorAction SilentlyContinue

    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }

        $pre = Show-QueueStats "edusubmit.grading.jobs"
        if (-not $pre.Reachable) { throw "Khong doc duoc thong ke queue: $($pre.Error)" }
        if ($pre.Consumers -gt 0 -or $pre.Ready -gt 0 -or $pre.Unacked -gt 0) {
            Write-Host "[CANH BAO] Hay de edusubmit.grading.jobs trong (Consumers=0, Ready=0, Unacked=0) truoc khi bat W1/W2/W3." -ForegroundColor Yellow
            [void](Read-Host "Nhan Enter sau khi da san sang")
        }

        $procs += Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName" = $RabbitMqHost; "WORKER_NAME" = "W1"; "GRADING_DELAY_SECONDS" = "2"; "WORKER_WINDOW_TITLE" = "BT2 - W1"; "WORKER_LOG_FILE" = $w1Log
        }
        $procs += Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName" = $RabbitMqHost; "WORKER_NAME" = "W2"; "GRADING_DELAY_SECONDS" = "2"; "WORKER_WINDOW_TITLE" = "BT2 - W2"; "WORKER_LOG_FILE" = $w2Log
        }
        $procs += Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName" = $RabbitMqHost; "WORKER_NAME" = "W3"; "GRADING_DELAY_SECONDS" = "2"; "WORKER_WINDOW_TITLE" = "BT2 - W3"; "WORKER_LOG_FILE" = $w3Log
        }

        Write-Host "Dang cho du 3 consumer ket noi..." -ForegroundColor Cyan
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Consumers = 3" -TimeoutSeconds 25 -Predicate {
            param($q) $q.Exists -and $q.Consumers -eq 3
        })
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        $sentIds = @()
        for ($i = 1; $i -le 10; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV2{0:00}" -f $i) -AnswerText ("Bai thi nghiem BT2 so $i dung 3 worker chia nhau xu ly tren cung hang doi RabbitMQ.") -Priority (($i % 3) + 1)
            if (-not $r.Ok) {
                throw "POST bai $i/10 that bai (HTTP $($r.StatusCode)): $($r.Body). Dung thi nghiem BT2!"
            }
            $sentIds += $r.SubmissionId
            Write-Host ("  Da gui bai {0,2}/10 -> submissionId={1} (HTTP {2})" -f $i, $r.SubmissionId, $r.StatusCode) -ForegroundColor Green
        }

        Write-Host "Dang cho 3 worker cham va ACK het 10 bai..." -ForegroundColor Cyan
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=0, Unacked=0" -TimeoutSeconds 35 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })
        Wait-SubmissionAcks -LogPaths @($w1Log, $w2Log, $w3Log) -SubmissionIds $sentIds
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        Write-Host ""
        Write-Host "=== TONG HOP BT2 TU LOG THAT DE GHI VAO README.md ===" -ForegroundColor Yellow
        Write-Host ("10 ID da gui: {0}" -f ($sentIds -join ", "))
        $allGraded = @()
        foreach ($pair in @(@("W1", $w1Log), @("W2", $w2Log), @("W3", $w3Log))) {
            $wn = $pair[0]; $lf = $pair[1]
            $matched = @()
            if (Test-Path $lf) {
                foreach ($line in (Get-Content $lf)) {
                    if ($line -match "Da cham submission (\d+):") { $matched += [int]$Matches[1] }
                }
            }
            $allGraded += $matched
            Write-Host ("| {0} | {1} | {2} |" -f $wn, ($matched -join ", "), $matched.Count) -ForegroundColor Cyan
        }

        $missing = $sentIds | Where-Object { $_ -notin $allGraded }
        $dups = $allGraded | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name }
        Write-Host ("Kiem tra thieu: {0} | Trung: {1}" -f ($(if ($missing) { $missing -join ", " } else { "Khong" }), $(if ($dups) { $dups -join ", " } else { "Khong" }))) -ForegroundColor Green

        Pause-ForScreenshot -FileName "10-bt2-ba-worker.png" -Instructions "Log ca 3 cua so W1, W2, W3 sau khi cham xong 10 bai (tong 10, khong thieu, khong trung)."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc11To13 {
    Write-Banner "MOC 11, 12, 13 (BT3): Tat W1 giua luc cham -> Ready=1 -> W2 GIAO LAI"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $delayInput = Read-Host "Nhap GRADING_DELAY_SECONDS cho W1 (mac dinh 10; khuyen nghi 20-30 de kip chup 11-bt3-truoc.png)"
    $delay = 10
    if ([int]::TryParse($delayInput, [ref]$delay) -and $delay -ge 5) { } else { $delay = 10 }
    Write-Host "=> Thoi gian cham thuc dung cho W1: $delay giay (ghi ro trong README.md)." -ForegroundColor Yellow

    $procs = @()
    $w1Log = Join-Path $LogDir "bt3-w1.log"
    $w2Log = Join-Path $LogDir "bt3-w2.log"
    Remove-Item $w1Log, $w2Log -Force -ErrorAction SilentlyContinue

    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $pre = Show-QueueStats "edusubmit.grading.jobs"
        if (-not $pre.Reachable) { throw "Khong doc duoc thong ke queue: $($pre.Error)" }
        if ($pre.Consumers -gt 0 -or $pre.Ready -gt 0 -or $pre.Unacked -gt 0) {
            Write-Host "[CANH BAO] Hay de edusubmit.grading.jobs trong (Consumers=0, Ready=0, Unacked=0) truoc khi chay BT3." -ForegroundColor Yellow
            [void](Read-Host "Nhan Enter sau khi da san sang")
        }

        Open-QueuesPage
        Write-Host "Hay dat san cua so trinh duyet tab Queues de quan sat truoc khi bat W1." -ForegroundColor Cyan
        [void](Read-Host "Nhan Enter de bat W1 (chi 1 worker duy nhat)")

        $w1 = Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName"    = $RabbitMqHost
            "WORKER_NAME"           = "W1"
            "GRADING_DELAY_SECONDS" = "$delay"
            "WORKER_WINDOW_TITLE"   = "BT3 - W1 (PID se bi dung truoc ACK, delay=${delay}s)"
            "WORKER_LOG_FILE"       = $w1Log
        }
        $procs += $w1

        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "W1 ket noi (Consumers=1)" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Consumers -eq 1
        })
        [void](Wait-LogPattern -LogPath $w1Log -Pattern "dang lang nghe" -TimeoutSeconds 15 -Description "W1 dang lang nghe")

        $r = Post-Submission -AssignmentId 1 -StudentId "SV777" -AnswerText "Thi nghiem BT3 tat W1 giua luc cham de quan sat Unacked=1 -> Ready=1 -> GIAO LAI." -Priority 1
        if (-not $r.Ok) {
            throw "POST bai thu BT3 that bai (HTTP $($r.StatusCode)): $($r.Body)"
        }
        $sid = $r.SubmissionId
        Write-Host ("=> Da gui submissionId={0} (HTTP {1}). Dang cho W1 nhan bai..." -f $sid, $r.StatusCode) -ForegroundColor Green

        [void](Wait-LogPattern -LogPath $w1Log -Pattern "Nhan #$sid\b" -TimeoutSeconds 15 -Description "W1 Nhan #$sid")
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=0, Unacked=1, Consumers=1" -TimeoutSeconds 10 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 1 -and $q.Consumers -eq 1
        })

        $w1TextBefore = Get-Content $w1Log -Raw -ErrorAction SilentlyContinue
        if ($w1TextBefore -match "Da ACK submission $sid\b") {
            throw "W1 da kip ACK submission $sid truoc khi dung chup anh! Hay chay lai voi GRADING_DELAY_SECONDS lon hon."
        }
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        Pause-ForScreenshot -FileName "11-bt3-truoc.png" -Instructions "Chup NGAY khi W1 (PID=$($w1.Id)) dang cham #${sid}: Tab Queues hien Ready=0, Unacked=1, Consumers=1."

        # Kiem tra lai mot lan nua ngay truoc khi dung W1 xem da lo ACK trong luc cho chup anh chua
        $w1TextNow = Get-Content $w1Log -Raw -ErrorAction SilentlyContinue
        $qNow = Get-QueueStats "edusubmit.grading.jobs"
        if (($w1TextNow -match "Da ACK submission $sid\b") -or ($qNow.Reachable -and $qNow.Unacked -eq 0)) {
            Write-Host "[LO THOI DIEM] W1 da kip ACK submission $sid trong luc cho bam Enter! Hay chay lai moc 11 voi GRADING_DELAY_SECONDS lon hon (vd: 25-30s)." -ForegroundColor Red
            return
        }

        Write-Host "Dang dung dung tien trinh W1 (PID=$($w1.Id)) truoc khi ACK..." -ForegroundColor Red
        Stop-Process -Id $w1.Id -Force -ErrorAction SilentlyContinue
        [void]$w1.WaitForExit(5000)

        # Doi broker phat hien dong ket noi va tra message ve Ready (poll co timeout, khong doan bang sleep co dinh)
        $afterKill = Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Consumers=0, Unacked=0" -TimeoutSeconds 15 -Predicate {
            param($q) $q.Exists -and $q.Consumers -eq 0 -and $q.Unacked -eq 0
        }
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        if ($afterKill.Ready -lt 1) {
            $w1Final = Get-Content $w1Log -Raw -ErrorAction SilentlyContinue
            if ($w1Final -match "Da ACK submission $sid\b") {
                Write-Host "[LO THOI DIEM] W1 da kip ghi Da ACK submission $sid ngay truoc tin hieu Stop-Process! Hay chay lai voi delay dai hon." -ForegroundColor Red
            } else {
                Write-Host "[CANH BAO] Ready=$($afterKill.Ready) du W1 chua ghi Da ACK trong log! Kiem tra lai kenh/trang thai broker." -ForegroundColor Red
            }
            return
        }

        Pause-ForScreenshot -FileName "12-bt3-sau.png" -Instructions "Sau khi W1 (PID=$($w1.Id)) dung truoc ACK: Tab Queues hien thi Ready=1, Unacked=0, Consumers=0 (chua bat W2)."

        $w2 = Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName"    = $RabbitMqHost
            "WORKER_NAME"           = "W2"
            "GRADING_DELAY_SECONDS" = "2"
            "WORKER_WINDOW_TITLE"   = "BT3 - W2 (delay=2s - GIAO LAI)"
            "WORKER_LOG_FILE"       = $w2Log
        }
        $procs += $w2

        [void](Wait-LogPattern -LogPath $w2Log -Pattern "Da ACK submission $sid\b" -TimeoutSeconds 25 -Description "W2 Da ACK submission $sid")
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=0, Unacked=0" -TimeoutSeconds 15 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })

        $w2Content = Get-Content $w2Log -Raw
        if ($w2Content -notmatch "GIAO LAI") {
            Write-Host "[CANH BAO] Log W2 khong thay co GIAO LAI cho #$sid." -ForegroundColor Yellow
        }
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Pause-ForScreenshot -FileName "13-bt3-giao-lai.png" -Instructions "Cua so W2 (PID=$($w2.Id)) hien thi cung submissionId=$sid co 'GIAO LAI', 'Da cham' va 'Da ACK'."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc14 {
    Write-Banner "MOC 14 (BT4): Notification.Worker nghe CHUNG hang doi voi Grading.Worker"
    if (-not (Ensure-RabbitMqReady)) { return }
    Ensure-BuiltArtifacts

    $procs = @()
    $gLog = Join-Path $LogDir "bt4-grading.log"
    $nLog = Join-Path $LogDir "bt4-notification.log"
    Remove-Item $gLog, $nLog -Force -ErrorAction SilentlyContinue

    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $pre = Show-QueueStats "edusubmit.grading.jobs"
        if (-not $pre.Reachable) { throw "Khong doc duoc thong ke queue: $($pre.Error)" }

        $gw = Start-DirectProcess -FilePath $GradingWorkerExe -WorkingDirectory $EduDir -Environment @{
            "RabbitMq__HostName" = $RabbitMqHost; "WORKER_NAME" = "W1"; "GRADING_DELAY_SECONDS" = "2"; "WORKER_WINDOW_TITLE" = "BT4 - Grading.Worker (W1)"; "WORKER_LOG_FILE" = $gLog
        }
        $procs += $gw
        $nw = Start-DirectProcess -FilePath $NotificationWorkerExe -WorkingDirectory $NotifDir -Environment @{
            "RabbitMq__HostName" = $RabbitMqHost; "WORKER_WINDOW_TITLE" = "BT4 - Notification.Worker (chung queue)"; "WORKER_LOG_FILE" = $nLog
        }
        $procs += $nw

        Write-Host "Dang cho du 2 consumer tren edusubmit.grading.jobs..." -ForegroundColor Cyan
        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Consumers >= 2" -TimeoutSeconds 20 -Predicate {
            param($q) $q.Exists -and $q.Consumers -eq 2
        })
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        $ids = @()
        for ($i = 1; $i -le 4; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV40{0}" -f $i) -AnswerText ("Bai thu BT4 so $i kiem tra Grading.Worker va Notification.Worker nghe chung hang doi.") -Priority 1
            if (-not $r.Ok) {
                throw "POST bai $i/4 that bai (HTTP $($r.StatusCode)): $($r.Body)"
            }
            $ids += $r.SubmissionId
            Write-Host ("  Da gui bai {0}/4 -> submissionId={1} (HTTP {2})" -f $i, $r.SubmissionId, $r.StatusCode) -ForegroundColor Green
        }

        [void](Wait-QueueCondition -QueueName "edusubmit.grading.jobs" -Description "Ready=0, Unacked=0" -TimeoutSeconds 25 -Predicate {
            param($q) $q.Exists -and $q.Ready -eq 0 -and $q.Unacked -eq 0
        })
        Wait-SubmissionAcks -LogPaths @($gLog, $nLog) -SubmissionIds $ids
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        Write-Host ("=> 4 submissionId da gui: {0}" -f ($ids -join ", ")) -ForegroundColor Yellow
        if (Test-Path $gLog) {
            Write-Host "--- Grading.Worker (W1) ---" -ForegroundColor Cyan
            Get-Content $gLog | Where-Object { $_ -match "Da (cham|ACK)" } | ForEach-Object { Write-Host "  $_" }
        }
        if (Test-Path $nLog) {
            Write-Host "--- Notification.Worker ---" -ForegroundColor Magenta
            Get-Content $nLog | Where-Object { $_ -match "Ghi nhat ky|Da ACK" } | ForEach-Object { Write-Host "  $_" }
        }

        Pause-ForScreenshot -FileName "14-bt4-chung-queue.png" -Instructions "Hai cua so Grading.Worker va Notification.Worker cho thay 4 ID ($($ids -join ', ')) bi chia nhau nhan va ACK (Notification lay mat bai khien bai do khong duoc cham)."
    } finally {
        Write-Host "Dang dung Notification.Worker va Grading.Worker sau thu nghiem..." -ForegroundColor Gray
        Stop-Spawned $procs
    }
}

# ==================== MENU CHINH ====================
if (-not $NoInteractiveMenu) {
    while ($true) {
        Write-Banner "CHUP MINH CHUNG BAI 6 - RABBITMQ & WORKER SERVICE"
        Write-Host "  2  : Moc 02 -> 02-demo-ready5.png        (TaskQueueDemo: Ready=5)"
        Write-Host "  3  : Moc 03 -> 03-demo-worker.png        (TaskQueueDemo: W1/W2, gap 3, tam-thoi, hong)"
        Write-Host "  4  : Moc 04 & 05 -> 04-api-202.png + 05-bt1-priority3.png"
        Write-Host "  8  : Moc 08 & 09 -> 08-edusubmit-ready3.png + 09-cham-het.png"
        Write-Host "  10 : Moc 10 (BT2) -> 10-bt2-ba-worker.png (3 worker chia 10 bai)"
        Write-Host "  11 : Moc 11-13 (BT3) -> 11-bt3-truoc.png, 12-bt3-sau.png, 13-bt3-giao-lai.png"
        Write-Host "  14 : Moc 14 (BT4) -> 14-bt4-chung-queue.png (Notification.Worker chung queue)"
        Write-Host "  ALL: Chay tuan tu tat ca cac moc con thieu (2 -> 3 -> 4/5 -> 8/9 -> 10 -> 11-13 -> 14)"
        Write-Host "  Q  : Thoat"
        Write-Host ""
        $choice = (Read-Host "Chon moc muon chay").Trim().ToUpperInvariant()

        switch ($choice) {
            "2"   { Run-Moc02 }
            "02"  { Run-Moc02 }
            "3"   { Run-Moc03 }
            "03"  { Run-Moc03 }
            "4"   { Run-Moc04And05 }
            "04"  { Run-Moc04And05 }
            "5"   { Run-Moc04And05 }
            "05"  { Run-Moc04And05 }
            "8"   { Run-Moc08And09 }
            "08"  { Run-Moc08And09 }
            "9"   { Run-Moc08And09 }
            "09"  { Run-Moc08And09 }
            "10"  { Run-Moc10 }
            "11"  { Run-Moc11To13 }
            "12"  { Run-Moc11To13 }
            "13"  { Run-Moc11To13 }
            "14"  { Run-Moc14 }
            "ALL" {
                Run-Moc02
                Run-Moc03
                Run-Moc04And05
                Run-Moc08And09
                Run-Moc10
                Run-Moc11To13
                Run-Moc14
            }
            "Q"   { break }
            default { Write-Host "Lua chon khong hop le." -ForegroundColor Red }
        }
        if ($choice -eq "Q") { break }
    }
}
