# Tao 10 commit theo tung buoc cua Bai 6.
# Cach dung (mo PowerShell tai thu muc Bai6):
#   .\git-commit-theo-buoc.ps1          # repo da clone san
#   .\git-commit-theo-buoc.ps1 -Init    # tao repo moi ngay tai Bai6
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
        Write-Host "Hay clone repo cua lop, copy thu muc Bai6 vao, roi chay lai." -ForegroundColor Yellow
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

Commit-Step "Bai6 - B1: .gitignore (loai bin, obj)" @(".gitignore")

Commit-Step "Bai6 - B2: tao solution TaskQueueDemo (3 project)" @(
    "TaskQueueDemo/TaskQueueDemo.slnx", "TaskQueueDemo/Directory.Build.props",
    "TaskQueueDemo/src/Messaging.Contracts/Messaging.Contracts.csproj",
    "TaskQueueDemo/src/MessageSender/MessageSender.csproj",
    "TaskQueueDemo/src/TaskProcessor/TaskProcessor.csproj",
    "TaskQueueDemo/src/TaskProcessor/appsettings.json",
    "TaskQueueDemo/src/TaskProcessor/appsettings.Development.json",
    "TaskQueueDemo/src/TaskProcessor/Properties")

Commit-Step "Bai6 - B3: hop dong Messaging.Contracts (QueueNames + TaskMessage)" @(
    "TaskQueueDemo/src/Messaging.Contracts/TaskMessage.cs")

Commit-Step "Bai6 - B4: MessageSender - connection, channel, QueueDeclare, publish JSON + priority" @(
    "TaskQueueDemo/src/MessageSender/Program.cs")

Commit-Step "Bai6 - B5-B8 + PI 6.2: TaskProcessor Worker Service, consumer, ack/nack/prefetch, uu tien 1-3, dem viec/nack" @(
    "TaskQueueDemo/src/TaskProcessor/Program.cs",
    "TaskQueueDemo/src/TaskProcessor/QueueWorker.cs")

Commit-Step "Bai6 - E1-E2: solution AsyncQueueSubmissionSystem + EduSubmit.Contracts" @(
    "AsyncQueueSubmissionSystem/AsyncQueueSubmissionSystem.slnx",
    "AsyncQueueSubmissionSystem/Directory.Build.props",
    "AsyncQueueSubmissionSystem/src/EduSubmit.Contracts")

Commit-Step "Bai6 - E3: Submission.Api tra 202 + RabbitMqPublisher + BT1 priority" @(
    "AsyncQueueSubmissionSystem/src/Submission.Api")

Commit-Step "Bai6 - E4-E5: Grading.Worker cham nen + bao ket qua + BT1 in priority" @(
    "AsyncQueueSubmissionSystem/src/Grading.Worker")

Commit-Step "Bai6 - E6 + BT4: Notification.Worker (cung hang doi + fanout) + su kien" @(
    "AsyncQueueSubmissionSystem/src/Notification.Worker")

Commit-Step "Bai6 - E7: requests.http, README, anh minh chung, VS Code, script commit" @(
    "requests.http", "README.md", "img", ".vscode", "git-commit-theo-buoc.ps1")

Write-Host ""
Write-Host "Xong. Kiem tra bang: git log --oneline" -ForegroundColor Cyan
Write-Host "Sau do: git push -u origin bai6-dtc245200390" -ForegroundColor Cyan
