# Tao 10 commit theo tung buoc cua Bai 5.
# Cach dung (mo PowerShell tai thu muc Bai5):
#   .\git-commit-theo-buoc.ps1          # repo da clone san
#   .\git-commit-theo-buoc.ps1 -Init    # tao repo moi ngay tai Bai5
param([switch]$Init)

$ErrorActionPreference = "Stop"

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Host "Khong tim thay git trong PATH. Cai Git for Windows roi mo lai terminal." -ForegroundColor Red
    exit 1
}

Set-Location $PSScriptRoot

$inside = $false
try { git rev-parse --is-inside-work-tree 2>$null | Out-Null; $inside = $LASTEXITCODE -eq 0 } catch { $inside = $false }

if (-not $inside) {
    if (-not $Init) {
        Write-Host "Thu muc nay chua nam trong git repo." -ForegroundColor Yellow
        Write-Host "Hay clone repo cua lop, copy thu muc Bai5 vao, roi chay lai." -ForegroundColor Yellow
        Write-Host "Hoac chay: .\git-commit-theo-buoc.ps1 -Init" -ForegroundColor Yellow
        exit 1
    }
    git init | Out-Null
}

function Commit-Step {
    param([string]$Message, [string[]]$Paths)

    foreach ($path in $Paths) {
        $full = Join-Path $PSScriptRoot $path
        if (Test-Path $full) { git add -- $full }
    }

    git diff --cached --quiet
    if ($LASTEXITCODE -eq 0) {
        Write-Host "Bo qua (khong co thay doi): $Message" -ForegroundColor DarkGray
        return
    }

    git commit -m $Message | Out-Null
    Write-Host "OK  $Message" -ForegroundColor Green
}

Commit-Step ".gitignore" @(".gitignore")
Commit-Step "Bai5 - B1: tao solution CalcGrpc" @(
    "CalcGrpc/CalcGrpc.slnx", "CalcGrpc/Directory.Build.props", "CalcGrpc/.gitignore",
    "CalcGrpc/src/CalcGrpcService/CalcGrpcService.csproj",
    "CalcGrpc/src/CalcGrpcService/Properties", "CalcGrpc/src/CalcGrpcService/appsettings.json",
    "CalcGrpc/src/CalcGrpcClient/CalcGrpcClient.csproj")
Commit-Step "Bai5 - B2: viet calculator.proto" @("CalcGrpc/src/CalcGrpcService/Protos")
Commit-Step "Bai5 - B3-B4: sinh ma va CalculatorService" @(
    "CalcGrpc/src/CalcGrpcService/Services", "CalcGrpc/src/CalcGrpcService/CalcGrpcService.csproj")
Commit-Step "Bai5 - B5: Program.cs + Kestrel Http2" @(
    "CalcGrpc/src/CalcGrpcService/Program.cs", "CalcGrpc/src/CalcGrpcService/appsettings.json")
Commit-Step "Bai5 - B6-B8: client unary, loi, deadline, streaming" @(
    "CalcGrpc/src/CalcGrpcClient")
Commit-Step "Bai5 - E1-E3: Grading.GrpcService + grading.proto" @(
    "GrpcSubmissionSystem/GrpcSubmissionSystem.slnx", "GrpcSubmissionSystem/Directory.Build.props",
    "GrpcSubmissionSystem/.gitignore", "GrpcSubmissionSystem/src/Grading.GrpcService")
Commit-Step "Bai5 - E4-E5: API nop bai goi gRPC" @("GrpcSubmissionSystem/src/Submission.GrpcApi")
Commit-Step "Bai5 - E7: client, BT1-BT4, bench" @("GrpcSubmissionSystem/src/Submission.GrpcClient")
Commit-Step "Bai5 - E8: requests.http, README, anh minh chung, VS Code" @(
    "requests.http", "README.md", "img", ".vscode",
    "GrpcSubmissionSystem/README.md", "CalcGrpc/README.md", "git-commit-theo-buoc.ps1")

Write-Host ""
Write-Host "Xong. Kiem tra bang: git log --oneline" -ForegroundColor Cyan
Write-Host "Sau do: git push -u origin <ten-nhanh>" -ForegroundColor Cyan
