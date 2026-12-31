param(
    [Parameter(Mandatory=$true)]
    [string]$Mssv,

    [string]$HoTen = ""
)

$MssvLower = $Mssv.Trim().ToLower()
if ($MssvLower.Length -lt 4 -or -not ($MssvLower.Substring($MssvLower.Length - 4) -match '^[0-9]{4}$')) {
    Write-Error "MSSV phai ket thuc bang 4 chu so (vi du: dtc245200123)."
    exit 1
}

$OldMssv = "dtcmau000457"
$NewIdBase = ([int]$MssvLower.Substring($MssvLower.Length - 4)) * 100 + 1

$TargetFiles = @(
    "OpsDemo\src\Shared\StudentInfo.cs",
    "OpsDemo\.env",
    "OpsDemo\requests.http",
    "EduSubmitCompose\src\EduSubmit.Contracts\StudentInfo.cs",
    "EduSubmitCompose\.env",
    "EduSubmitCompose\requests.http",
    "README.md"
)

foreach ($f in $TargetFiles) {
    if (Test-Path $f) {
        $content = Get-Content -Path $f -Raw -Encoding UTF8
        $content = $content.Replace($OldMssv, $MssvLower)
        if ($f -eq "EduSubmitCompose\requests.http") {
            $content = $content.Replace("@id = 45701", "@id = $NewIdBase")
        }
        if ($f -eq "README.md" -and -not [string]::IsNullOrWhiteSpace($HoTen)) {
            $content = $content.Replace("<Điền Họ và tên của bạn>", $HoTen)
        }
        [System.IO.File]::WriteAllText((Resolve-Path $f), $content, (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "Da cap nhat: $f"
    }
}

Write-Host ""
Write-Host "Hoan tat! MSSV da doi thanh: $MssvLower (ma job/bai nop bat dau tu $NewIdBase)."
Write-Host "Luu y: Neu ban da chay Docker truoc do, hay chay 'docker compose up -d --build' de build lai image."
