#Requires -Version 5.1
<#
.SYNOPSIS
    Script ho tro chay lai tung moc minh chung Bai 6 (RabbitMQ + Worker Service + EduSubmit)
    va dung tai cac moc on dinh de chup bang Win + Shift + S.
.NOTES
    Chay tai thu muc Bai6/: .\chup-minh-chung.ps1
#>

[CmdletBinding()]
param(
    [string]$RabbitMqHost = "localhost",
    [string]$ContainerName = "edusubmit-rabbitmq"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$Bai6Dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$DemoDir = Join-Path $Bai6Dir "TaskQueueDemo"
$EduDir  = Join-Path $Bai6Dir "AsyncQueueSubmissionSystem"
$NotifProj = Join-Path $Bai6Dir "Experiments\Notification.Worker\Notification.Worker.csproj"
$ImgDir  = Join-Path $Bai6Dir "minh-chung"
$LogDir  = Join-Path $ImgDir "logs"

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
    # Uu tien RabbitMQ Management HTTP API (hoat dong voi ca Docker va RabbitMQ cuc bo)
    try {
        $pair = "guest:guest"
        $bytes = [System.Text.Encoding]::ASCII.GetBytes($pair)
        $auth = [Convert]::ToBase64String($bytes)
        $headers = @{ Authorization = "Basic $auth" }
        $uri = "http://${RabbitMqHost}:15672/api/queues/%2F/$([Uri]::EscapeDataString($QueueName))"
        $q = Invoke-RestMethod -Uri $uri -Headers $headers -TimeoutSec 3 -ErrorAction Stop
        return [PSCustomObject]@{
            Exists    = $true
            Name      = $q.name
            Ready     = [int]$q.messages_ready
            Unacked   = [int]$q.messages_unacknowledged
            Consumers = [int]$q.consumers
            Durable   = [bool]$q.durable
        }
    } catch {
        # Fallback docker exec rabbitmqctl neu co Docker
        if (Get-Command docker -ErrorAction SilentlyContinue) {
            try {
                $out = docker exec $ContainerName rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers 2>$null
                foreach ($line in $out) {
                    if ($line -match "^$([Regex]::Escape($QueueName))\s+(\d+)\s+(\d+)\s+(\d+)") {
                        return [PSCustomObject]@{
                            Exists    = $true
                            Name      = $QueueName
                            Ready     = [int]$Matches[1]
                            Unacked   = [int]$Matches[2]
                            Consumers = [int]$Matches[3]
                            Durable   = $true
                        }
                    }
                }
            } catch {}
        }
        return [PSCustomObject]@{ Exists = $false; Name = $QueueName; Ready = 0; Unacked = 0; Consumers = 0; Durable = $false }
    }
}

function Show-QueueStats([string]$QueueName) {
    $st = Get-QueueStats $QueueName
    if ($st.Exists) {
        Write-Host ("[Queue] {0} | Ready={1} | Unacked={2} | Consumers={3}" -f $st.Name, $st.Ready, $st.Unacked, $st.Consumers) -ForegroundColor Magenta
    } else {
        Write-Host ("[Queue] {0} chua duoc tao hoac khong doc duoc API 15672." -f $QueueName) -ForegroundColor DarkYellow
    }
    return $st
}

function Open-QueuesPage {
    if (Test-TcpPort $RabbitMqHost 15672) {
        Write-Host "Dang mo trang quan tri RabbitMQ: http://${RabbitMqHost}:15672/#/queues (guest / guest)" -ForegroundColor Cyan
        Start-Process "http://${RabbitMqHost}:15672/#/queues"
    } else {
        Write-Host "Khong truy cap duoc cong 15672; dung lenh: docker exec $ContainerName rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers" -ForegroundColor DarkYellow
    }
}

function Ensure-SubmissionApi {
    if (Test-TcpPort "127.0.0.1" 5000) {
        Write-Host "[API] Submission.Api dang chay tai http://localhost:5000." -ForegroundColor Green
        return $null
    }
    Write-Host "[API] Dang khoi dong Submission.Api tai http://localhost:5000..." -ForegroundColor Cyan
    $cmd = "Set-Location '$EduDir'; `$env:RabbitMq__HostName='$RabbitMqHost'; dotnet run --project src/Submission.Api"
    $proc = Start-Process powershell.exe -ArgumentList @("-NoExit", "-Command", $cmd) -PassThru
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Milliseconds 500
        if (Test-TcpPort "127.0.0.1" 5000) {
            Write-Host "[API] Submission.Api da san sang tai http://localhost:5000." -ForegroundColor Green
            return $proc
        }
    }
    throw "Khong khoi dong duoc Submission.Api."
}

function Post-Submission {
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
    if ($null -ne $Priority) { $payload.priority = $Priority.Value }
    $json = $payload | ConvertTo-Json -Compress

    $client = New-Object System.Net.Http.HttpClient
    try {
        $req = New-Object System.Net.Http.HttpRequestMessage("POST", "http://localhost:5000/api/submissions")
        $req.Content = New-Object System.Net.Http.StringContent($json, [System.Text.Encoding]::UTF8, "application/json")
        $res = $client.SendAsync($req).GetAwaiter().GetResult()
        $body = $res.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $loc = if ($res.Headers.Location) { $res.Headers.Location.ToString() } else { "" }
        $parsed = $null
        try { $parsed = $body | ConvertFrom-Json } catch {}
        return [PSCustomObject]@{
            StatusCode   = [int]$res.StatusCode
            ReasonPhrase = $res.ReasonPhrase
            Location     = $loc
            Body         = $body
            SubmissionId = if ($parsed -and $parsed.PSObject.Properties["submissionId"]) { [int]$parsed.submissionId } else { $null }
        }
    } finally {
        $client.Dispose()
    }
}

function Start-WorkerWindow {
    param(
        [string]$Title,
        [string]$WorkingDir,
        [string]$Command
    )
    $wrapped = "`$Host.UI.RawUI.WindowTitle='$Title'; Set-Location '$WorkingDir'; $Command"
    return Start-Process powershell.exe -ArgumentList @("-NoExit", "-Command", $wrapped) -PassThru
}

function Stop-Spawned([array]$Procs) {
    foreach ($p in $Procs) {
        if ($p -and -not $p.HasExited) {
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        }
    }
}

# ==================== CAC MOC CHUP ANH ====================

function Run-Moc02 {
    Write-Banner "MOC 02: TaskQueueDemo - Gui 5 viec khi CHUA bat TaskProcessor (Ready=5)"
    if (-not (Ensure-RabbitMqReady)) { return }
    $st = Show-QueueStats "demo.task.queue"
    if ($st.Consumers -gt 0 -or $st.Ready -gt 0) {
        Write-Host "[CANH BAO] Hay dam bao khong co TaskProcessor nao dang chay va demo.task.queue dang trong truoc khi gui." -ForegroundColor Yellow
        [void](Read-Host "Nhan Enter khi da san sang")
    }
    Push-Location $DemoDir
    $env:RabbitMQ__HostName = $RabbitMqHost
    dotnet run --project src/MessageSender -- 5 | Tee-Object -FilePath (Join-Path $LogDir "02-demo-ready5.log")
    Pop-Location
    Start-Sleep -Seconds 1
    Show-QueueStats "demo.task.queue" | Out-Null
    Open-QueuesPage
    Pause-ForScreenshot -FileName "02-demo-ready5.png" -Instructions "Tab Queues hien thi demo.task.queue voi Ready=5, Unacked=0, Consumers=0 (chua bat TaskProcessor)."
}

function Run-Moc03 {
    Write-Banner "MOC 03: TaskQueueDemo - Chay W1, W2; thu 3 gap 3, 1 tam-thoi, hong"
    if (-not (Ensure-RabbitMqReady)) { return }
    $procs = @()
    try {
        $procs += Start-WorkerWindow -Title "TaskProcessor - W1" -WorkingDir $DemoDir -Command "`$env:RabbitMQ__HostName='$RabbitMqHost'; dotnet run --project src/TaskProcessor"
        $procs += Start-WorkerWindow -Title "TaskProcessor - W2" -WorkingDir $DemoDir -Command "`$env:RabbitMQ__HostName='$RabbitMqHost'; dotnet run --project src/TaskProcessor -- --Worker:Name=W2"
        Write-Host "Dang cho W1 va W2 ket noi vao demo.task.queue..." -ForegroundColor Cyan
        Start-Sleep -Seconds 5
        Show-QueueStats "demo.task.queue" | Out-Null

        Write-Host "Cho W1/W2 xu ly xong 5 viec ton (neu co). Nhan Enter de gui tiep: 3 gap 3, 1 tam-thoi, hong." -ForegroundColor Yellow
        [void](Read-Host)

        Push-Location $DemoDir
        $env:RabbitMQ__HostName = $RabbitMqHost
        dotnet run --project src/MessageSender -- 3 gap 3
        Start-Sleep -Seconds 3
        dotnet run --project src/MessageSender -- 1 tam-thoi
        Start-Sleep -Seconds 4
        dotnet run --project src/MessageSender -- hong
        Pop-Location
        Start-Sleep -Seconds 2
        Show-QueueStats "demo.task.queue" | Out-Null

        Pause-ForScreenshot -FileName "03-demo-worker.png" -Instructions "Hai cua so W1 va W2 the hien chia viec, uu tien 3 (1s), ACK, NACK (requeue=true -> GIAO LAI) va loai JSON hong (requeue=false)."
    } finally {
        Write-Host "Luu y: ban co the nhan Ctrl+C trong W1/W2 de xem tong so viec xong va so lan NACK truoc khi dong." -ForegroundColor Gray
        [void](Read-Host "Nhan Enter de dong W1 va W2")
        Stop-Spawned $procs
    }
}

function Run-Moc04And05 {
    Write-Banner "MOC 04 & 05: Submission.Api (202 Accepted, GET 200) & BT1 Priority=3"
    if (-not (Ensure-RabbitMqReady)) { return }
    $procs = @()
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $procs += Start-WorkerWindow -Title "Grading.Worker - W1" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W1'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker"
        Start-Sleep -Seconds 4

        Write-Host "Gui ca 2 (bo priority -> mac dinh 1):" -ForegroundColor Cyan
        $r1 = Post-Submission -StudentId "SV001" -AnswerText "Hang doi RabbitMQ giup tach viec tiep nhan bai nop ra khoi qua trinh cham bai nen."
        Write-Host ("  POST -> {0} {1} | Location: {2}" -f $r1.StatusCode, $r1.ReasonPhrase, $r1.Location) -ForegroundColor Green
        Write-Host ("  Body -> {0}" -f $r1.Body)
        if ($r1.SubmissionId) {
            $getRes = Invoke-WebRequest -Uri "http://localhost:5000/api/submissions/$($r1.SubmissionId)" -UseBasicParsing
            Write-Host ("  GET /api/submissions/{0} -> {1} | {2}" -f $r1.SubmissionId, $getRes.StatusCode, $getRes.Content) -ForegroundColor Green
        }
        Pause-ForScreenshot -FileName "04-api-202.png" -Instructions "Phan hoi POST 202 Accepted (Location, submissionId, Processing, statusUrl) va GET dung ID tra 200 (khuyen nghi chup trong VS Code REST Client voi requests.http)."

        Write-Host "Gui ca 5 (BT1 priority = 3):" -ForegroundColor Cyan
        $r2 = Post-Submission -StudentId "SV001" -AnswerText "Em dùng RabbitMQ để chuyển việc chấm bài sang worker." -Priority 3
        Write-Host ("  POST (priority=3) -> {0} {1} | Location: {2}" -f $r2.StatusCode, $r2.ReasonPhrase, $r2.Location) -ForegroundColor Green
        Write-Host ("  Body -> {0}" -f $r2.Body)
        Start-Sleep -Seconds 3
        Pause-ForScreenshot -FileName "05-bt1-priority3.png" -Instructions "Phan hoi 202 cua ca priority=3 va log 'Da cham submission ... score=8 ... priority=3' cung ID o cua so Grading.Worker (so sanh voi priority=1 o ca truoc)."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc08And09 {
    Write-Banner "MOC 08 & 09: Tat worker -> Gui 3 bai (Ready=3) -> Bat lai worker (Cham het)"
    if (-not (Ensure-RabbitMqReady)) { return }
    $procs = @()
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $st = Show-QueueStats "edusubmit.grading.jobs"
        if ($st.Consumers -gt 0) {
            Write-Host "[CANH BAO] Dang co $($st.Consumers) consumer. Hay tat het Grading.Worker roi nhan Enter!" -ForegroundColor Red
            [void](Read-Host)
        }

        $ids = @()
        for ($i = 1; $i -le 3; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV10{0}" -f $i) -AnswerText ("Bai nop thu $i khi worker dang tat de kiem chung tach roi thoi gian voi RabbitMQ.") -Priority 1
            Write-Host ("  Bai {0}: HTTP {1} -> ID={2} | {3}" -f $i, $r.StatusCode, $r.SubmissionId, $r.Body) -ForegroundColor Green
            $ids += $r.SubmissionId
        }
        Write-Host ("=> 3 submissionId da gui: {0}" -f ($ids -join ", ")) -ForegroundColor Yellow
        Start-Sleep -Seconds 1
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Open-QueuesPage
        Pause-ForScreenshot -FileName "08-edusubmit-ready3.png" -Instructions "Tab Queues co edusubmit.grading.jobs voi Ready=3, Unacked=0, Consumers=0 (chua bat worker)."

        $procs += Start-WorkerWindow -Title "Grading.Worker - W1 (Cham 3 bai ton)" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W1'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker"
        Write-Host "Dang cho Grading.Worker cham xong 3 bai (khoang 7-8 giay)..." -ForegroundColor Cyan
        Start-Sleep -Seconds 9
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Pause-ForScreenshot -FileName "09-cham-het.png" -Instructions "Du 3 dong 'Da cham' khop dung 3 ID ($($ids -join ', ')) va trang thai queue Ready=0, Unacked=0."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc10 {
    Write-Banner "MOC 10 (BT2): 3 Grading.Worker (W1, W2, W3) chia nhau 10 bai"
    if (-not (Ensure-RabbitMqReady)) { return }
    $procs = @()
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $w1Log = Join-Path $LogDir "bt2-w1.log"
        $w2Log = Join-Path $LogDir "bt2-w2.log"
        $w3Log = Join-Path $LogDir "bt2-w3.log"
        Remove-Item $w1Log, $w2Log, $w3Log -Force -ErrorAction SilentlyContinue

        $procs += Start-WorkerWindow -Title "BT2 - W1" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W1'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker | Tee-Object -FilePath '$w1Log'"
        $procs += Start-WorkerWindow -Title "BT2 - W2" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W2'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker | Tee-Object -FilePath '$w2Log'"
        $procs += Start-WorkerWindow -Title "BT2 - W3" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W3'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker | Tee-Object -FilePath '$w3Log'"

        Write-Host "Dang cho du 3 consumer ket noi..." -ForegroundColor Cyan
        for ($t = 0; $t -lt 20; $t++) {
            Start-Sleep -Milliseconds 500
            $st = Get-QueueStats "edusubmit.grading.jobs"
            if ($st.Consumers -ge 3) { break }
        }
        $st = Show-QueueStats "edusubmit.grading.jobs"
        if ($st.Consumers -lt 3) {
            Write-Host "[CANH BAO] Chua du 3 consumer. Hay kiem tra 3 cua so worker roi nhan Enter." -ForegroundColor Yellow
            [void](Read-Host)
        }

        $sentIds = @()
        for ($i = 1; $i -le 10; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV2{0:00}" -f $i) -AnswerText ("Bai thi nghiem BT2 so $i dung 3 worker chia nhau xu ly tren cung hang doi RabbitMQ.") -Priority (($i % 3) + 1)
            $sentIds += $r.SubmissionId
            Write-Host ("  Da gui bai {0,2}/10 -> submissionId={1} (HTTP {2})" -f $i, $r.SubmissionId, $r.StatusCode) -ForegroundColor Green
        }
        Write-Host "Dang cho 3 worker cham het 10 bai (~10 giay)..." -ForegroundColor Cyan
        Start-Sleep -Seconds 11
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        Write-Host ""
        Write-Host "=== TONG HOP BT2 DE GHI VAO README.md ===" -ForegroundColor Yellow
        Write-Host ("10 ID da gui: {0}" -f ($sentIds -join ", "))
        foreach ($pair in @(@("W1", $w1Log), @("W2", $w2Log), @("W3", $w3Log))) {
            $wn = $pair[0]; $lf = $pair[1]
            $matched = @()
            if (Test-Path $lf) {
                $content = Get-Content $lf
                foreach ($line in $content) {
                    if ($line -match "Da cham submission (\d+):") { $matched += [int]$Matches[1] }
                }
            }
            Write-Host ("| {0} | {1} | {2} |" -f $wn, ($matched -join ", "), $matched.Count) -ForegroundColor Cyan
        }

        Pause-ForScreenshot -FileName "10-bt2-ba-worker.png" -Instructions "Log ca 3 cua so W1, W2, W3 sau khi cham xong 10 bai (khong thieu, khong trung)."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc11To13 {
    Write-Banner "MOC 11, 12, 13 (BT3): Tat W1 giua luc cham -> Ready=1 -> W2 GIAO LAI"
    if (-not (Ensure-RabbitMqReady)) { return }
    $delayInput = Read-Host "Nhap GRADING_DELAY_SECONDS cho W1 (mac dinh 10; co the tang len 20 hoac 30 de kip chup 11-bt3-truoc.png)"
    $delay = 10
    if ([int]::TryParse($delayInput, [ref]$delay) -and $delay -ge 5) { } else { $delay = 10 }
    Write-Host "=> Thoi gian cham thuc dung cho W1: $delay giay (hay ghi ro trong README.md neu khac 10s)." -ForegroundColor Yellow

    $procs = @()
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        Open-QueuesPage
        Write-Host "Hay dat san cua so trinh duyet tab Queues de quan sat truoc khi gui bai." -ForegroundColor Cyan
        [void](Read-Host "Nhan Enter de bat W1 (chi 1 worker duy nhat)")

        $w1 = Start-WorkerWindow -Title "BT3 - W1 (delay=${delay}s - se bi tat truoc ACK)" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W1'; `$env:GRADING_DELAY_SECONDS='$delay'; dotnet run --project src/Grading.Worker"
        $procs += $w1
        Start-Sleep -Seconds 4
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        $r = Post-Submission -AssignmentId 1 -StudentId "SV777" -AnswerText "Thi nghiem BT3 tat W1 giua luc cham de quan sat Unacked=1 -> Ready=1 -> GIAO LAI." -Priority 1
        Write-Host ("=> Da gui submissionId={0} (HTTP {1}). W1 dang giu thong diep trong {2} giay!" -f $r.SubmissionId, $r.StatusCode, $delay) -ForegroundColor Green
        Start-Sleep -Seconds 1
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        Pause-ForScreenshot -FileName "11-bt3-truoc.png" -Instructions "Chup NGAY truoc khi het ${delay}s: Tab Queues hien thi Ready=0, Unacked=1, Consumers=1 va W1 dang bao cham #$($r.SubmissionId)."

        Write-Host "Dang dung cuong buc tien trinh W1 (PID=$($w1.Id)) truoc khi ACK..." -ForegroundColor Red
        Stop-Process -Id $w1.Id -Force -ErrorAction SilentlyContinue
        # Dong ca tien trinh con dotnet cua W1 neu con
        Get-CimInstance Win32_Process -Filter "ParentProcessId=$($w1.Id)" -ErrorAction SilentlyContinue | ForEach-Object {
            Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue
        }
        Start-Sleep -Seconds 2
        $afterKill = Show-QueueStats "edusubmit.grading.jobs"
        if ($afterKill.Ready -lt 1) {
            Write-Host "[CANH BAO] Ready=$($afterKill.Ready)! Co the W1 da kip ACK truoc khi tat. Hay chay lai moc 11-13 voi delay lon hon (vd: 25 giay)!" -ForegroundColor Red
            return
        }
        Pause-ForScreenshot -FileName "12-bt3-sau.png" -Instructions "Sau khi W1 tat: Tab Queues hien thi Ready=1, Unacked=0, Consumers=0 (chua bat W2)."

        $w2 = Start-WorkerWindow -Title "BT3 - W2 (delay=2s - GIAO LAI)" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W2'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker"
        $procs += $w2
        Start-Sleep -Seconds 5
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Pause-ForScreenshot -FileName "13-bt3-giao-lai.png" -Instructions "Cua so W2 hien thi cung submissionId=$($r.SubmissionId) co 'GIAO LAI', 'Da cham' va ACK."
    } finally {
        Stop-Spawned $procs
    }
}

function Run-Moc14 {
    Write-Banner "MOC 14 (BT4): Notification.Worker nghe CHUNG hang doi voi Grading.Worker"
    if (-not (Ensure-RabbitMqReady)) { return }
    $procs = @()
    try {
        $api = Ensure-SubmissionApi; if ($api) { $procs += $api }
        $procs += Start-WorkerWindow -Title "BT4 - Grading.Worker (W1)" -WorkingDir $EduDir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; `$env:WORKER_NAME='W1'; `$env:GRADING_DELAY_SECONDS='2'; dotnet run --project src/Grading.Worker"
        $procs += Start-WorkerWindow -Title "BT4 - Notification.Worker (chung queue)" -WorkingDir $Bai6Dir -Command "`$env:RabbitMq__HostName='$RabbitMqHost'; dotnet run --project '$NotifProj'"

        Write-Host "Dang cho du 2 consumer tren edusubmit.grading.jobs..." -ForegroundColor Cyan
        for ($t = 0; $t -lt 20; $t++) {
            Start-Sleep -Milliseconds 500
            $st = Get-QueueStats "edusubmit.grading.jobs"
            if ($st.Consumers -ge 2) { break }
        }
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null

        $ids = @()
        for ($i = 1; $i -le 4; $i++) {
            $r = Post-Submission -AssignmentId 1 -StudentId ("SV40{0}" -f $i) -AnswerText ("Bai thu BT4 so $i kiem tra Grading.Worker va Notification.Worker nghe chung hang doi.") -Priority 1
            $ids += $r.SubmissionId
            Write-Host ("  Da gui bai {0}/4 -> submissionId={1} (HTTP {2})" -f $i, $r.SubmissionId, $r.StatusCode) -ForegroundColor Green
        }
        Start-Sleep -Seconds 6
        Show-QueueStats "edusubmit.grading.jobs" | Out-Null
        Write-Host ("=> 4 submissionId da gui: {0}" -f ($ids -join ", ")) -ForegroundColor Yellow

        Pause-ForScreenshot -FileName "14-bt4-chung-queue.png" -Instructions "Hai cua so Grading.Worker va Notification.Worker cho thay 4 ID ($($ids -join ', ')) bi chia nhau nhan va ACK (Notification lay mat bai khien bai do khong duoc cham)."
    } finally {
        Write-Host "Dang dung Notification.Worker va Grading.Worker sau thu nghiem..." -ForegroundColor Gray
        Stop-Spawned $procs
    }
}

# ==================== MENU CHINH ====================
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
