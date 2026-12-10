# Bộ kiểm thử thay thế tự động cho Bài 5 (khi chưa có KichBanTest.cs của giảng viên)
# Chạy từ thư mục gốc Bai5: powershell -ExecutionPolicy Bypass -File .\KiemThu\TuKiemThu.ps1

$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $PSScriptRoot
$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) { "dotnet" } else { "$env:USERPROFILE\.dotnet\dotnet.exe" }

$passed = 0
$failed = 0

function Assert-Test($name, [scriptblock]$action) {
    try {
        & $action
        Write-Host "[PASS] $name" -ForegroundColor Green
        $script:passed++
    } catch {
        Write-Host "[FAIL] $name -> $($_.Exception.Message)" -ForegroundColor Red
        $script:failed++
    }
}

function Start-DotnetService($projectPath, $url, $port) {
    $argsList = @(
        "run",
        "--no-build",
        "--project", "`"$projectPath`"",
        "--urls", $url
    )
    $proc = Start-Process -FilePath $dotnet -ArgumentList $argsList -WorkingDirectory (Split-Path -Parent $projectPath) -PassThru -WindowStyle Hidden
    $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline) {
        if ($proc.HasExited) {
            throw "Dich vu $projectPath thoat som voi ma $($proc.ExitCode)"
        }
        try {
            $tcp = New-Object System.Net.Sockets.TcpClient
            $iar = $tcp.BeginConnect("127.0.0.1", $port, $null, $null)
            if ($iar.AsyncWaitHandle.WaitOne(250) -and $tcp.Connected) {
                $tcp.Close()
                return $proc
            }
            $tcp.Close()
        } catch {
        }
        Start-Sleep -Milliseconds 200
    }
    if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
    throw "Qua thoi gian cho cong $port cho $projectPath"
}

Write-Host "=== 1. BUILD HAI SOLUTION ==="
Assert-Test "Build CalcGrpc.slnx" {
    & $dotnet build "$root\CalcGrpc\CalcGrpc.slnx" --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Build CalcGrpc that bai" }
}
Assert-Test "Build GrpcSubmissionSystem.slnx" {
    & $dotnet build "$root\GrpcSubmissionSystem\GrpcSubmissionSystem.slnx" --nologo | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Build GrpcSubmissionSystem that bai" }
}

Write-Host "`n=== 2. KIEM THU CalcGrpc (cong 5200) ==="
$pCalc = Start-DotnetService "$root\CalcGrpc\src\CalcGrpcService" "http://localhost:5200" 5200
try {
    $calcOut = (& $dotnet run --no-build --project "$root\CalcGrpc\src\CalcGrpcClient" -- http://localhost:5200) -join "`n"
    Assert-Test "CalcGrpc 4 phep tinh unary" {
        if ($calcOut -notmatch "Add\(10, 20\) = 30" -or $calcOut -notmatch "Subtract\(10, 3\) = 7" -or $calcOut -notmatch "Multiply\(7, 8\) = 56" -or $calcOut -notmatch "Divide\(100, 4\) = 25") {
            throw "Thieu ket qua 4 phep tinh"
        }
    }
    Assert-Test "CalcGrpc chia cho 0 -> InvalidArgument" {
        if ($calcOut -notmatch "InvalidArgument - Khong the chia cho 0\.") { throw "Khong thay loi chia 0" }
    }
    Assert-Test "CalcGrpc deadline va cancellation" {
        if ($calcOut -notmatch "DeadlineExceeded" -or $calcOut -notmatch "Cancelled") { throw "Thieu DeadlineExceeded hoac Cancelled" }
    }
    Assert-Test "CalcGrpc Server Streaming bang 7 du 10 dong" {
        if ($calcOut -notmatch "7 x 1 = 7" -or $calcOut -notmatch "7 x 10 = 70") { throw "Thieu dong bang cuu chuong 7" }
    }
    Assert-Test "CalcGrpc Streaming deadline 700ms bi cat giua chung" {
        if ($calcOut -notmatch "DeadlineExceeded sau \d+ dong") { throw "Khong thay cat stream do deadline" }
    }
} finally {
    if ($pCalc -and !$pCalc.HasExited) { Stop-Process -Id $pCalc.Id -Force }
}

Write-Host "`n=== 3. KIEM THU EduSubmit gRPC & REST (cong 5101 & 5000) ==="
$pGrading = Start-DotnetService "$root\GrpcSubmissionSystem\src\Grading.GrpcService" "http://localhost:5101" 5101
$pApi = Start-DotnetService "$root\GrpcSubmissionSystem\src\Submission.GrpcApi" "http://localhost:5000" 5000

function Invoke-RestRaw($method, $uri, $body = $null) {
    try {
        if ($null -eq $body) {
            $r = Invoke-WebRequest -Method $method -Uri $uri -UseBasicParsing -ErrorAction Stop
        } else {
            $r = Invoke-WebRequest -Method $method -Uri $uri -ContentType "application/json" -Body $body -UseBasicParsing -ErrorAction Stop
        }
        return @{ Code = [int]$r.StatusCode; Body = $r.Content }
    } catch {
        $resp = $_.Exception.Response
        if ($null -eq $resp) { throw }
        $sr = New-Object System.IO.StreamReader($resp.GetResponseStream())
        return @{ Code = [int]$resp.StatusCode; Body = $sr.ReadToEnd() }
    }
}

try {
    Assert-Test "Ca 1: GET http://localhost:5000/ -> 200 OK" {
        $res = Invoke-RestRaw "Get" "http://localhost:5000/"
        if ($res.Code -ne 200 -or $res.Body -notmatch "Submission\.GrpcApi dang chay") { throw "Nhan $($res.Code): $($res.Body)" }
    }
    Assert-Test "Ca 2: POST /api/submissions hop le -> 200 OK, id=1001, score=8" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1,"studentId":"SV001","answerText":"gRPC dung hop dong .proto de tao client stub va server stub."}'
        $obj = $res.Body | ConvertFrom-Json
        if ($res.Code -ne 200 -or $obj.submissionId -ne 1001 -or $obj.score -ne 8 -or $obj.grader -ne "Grading.GrpcService") {
            throw "Nhan $($res.Code): $($res.Body)"
        }
    }
    Assert-Test "Ca 3: POST /api/submissions ngan 'ok' -> 200 OK, id=1002, score=3" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1,"studentId":"SV001","answerText":"ok"}'
        $obj = $res.Body | ConvertFrom-Json
        if ($res.Code -ne 200 -or $obj.submissionId -ne 1002 -or $obj.score -ne 3) {
            throw "Nhan $($res.Code): $($res.Body)"
        }
    }
    Assert-Test "Ca 4: POST thieu answerText -> 400 Bad Request" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1,"studentId":"SV001"}'
        if ($res.Code -ne 400) { throw "Mong doi 400 nhung nhan $($res.Code)" }
    }
    Assert-Test "Ca 5: POST JSON sai dinh dang -> 400 Bad Request" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1, bad}'
        if ($res.Code -ne 400) { throw "Mong doi 400 nhung nhan $($res.Code)" }
    }
    Assert-Test "Ca 7: POST cau tra loi >= 80 ky tu -> score=10" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":2,"studentId":"SV002","answerText":"gRPC su dung giao thuc HTTP/2 va dinh dang nhi phan Protocol Buffers de toi uu giao tiep giua cac dich vu noi bo."}'
        $obj = $res.Body | ConvertFrom-Json
        if ($res.Code -ne 200 -or $obj.score -ne 10) { throw "Nhan $($res.Code): $($res.Body)" }
    }
    Assert-Test "Ca 8: POST studentId rong -> 400 Bad Request" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1,"studentId":"","answerText":"test"}'
        if ($res.Code -ne 400) { throw "Mong doi 400 nhung nhan $($res.Code)" }
    }

    Assert-Test "Submission.GrpcClient goi truc tiep 5101 + benchmark + BT1 GetSubmissionHistory" {
        $cliOut = (& $dotnet run --no-build --project "$root\GrpcSubmissionSystem\src\Submission.GrpcClient" -- http://localhost:5101) -join "`n"
        if ($cliOut -notmatch "JSON 134 byte \| Protobuf 79 byte" -or $cliOut -notmatch "Lich su SV001" -or $cliOut -notmatch "Lich su SV002" -or $cliOut -notmatch "Lich su SV999.*0 bai" -or $cliOut -notmatch "InvalidArgument - Thieu student_id") {
            throw "Thieu ket qua benchmark hoac BT1 trong Submission.GrpcClient"
        }
    }

    # Tat Grading.GrpcService de kiem tra Ca 6 (503 Service Unavailable)
    Stop-Process -Id $pGrading.Id -Force
    Start-Sleep -Seconds 1
    Assert-Test "Ca 6: POST khi tat Grading.GrpcService -> 503 Service Unavailable" {
        $res = Invoke-RestRaw "Post" "http://localhost:5000/api/submissions" '{"assignmentId":1,"studentId":"SV001","answerText":"test"}'
        if ($res.Code -ne 503) { throw "Mong doi 503 nhung nhan $($res.Code): $($res.Body)" }
    }
} finally {
    if ($pGrading -and !$pGrading.HasExited) { Stop-Process -Id $pGrading.Id -Force }
    if ($pApi -and !$pApi.HasExited) { Stop-Process -Id $pApi.Id -Force }
}

Write-Host "`n=== TONG KET TU KIEM THU ==="
Write-Host "Passed: $passed | Failed: $failed"
if ($failed -gt 0) { exit 1 }
