# Cach dung: powershell -ExecutionPolicy Bypass -File .\doi-mssv.ps1 dtc245200123
param([Parameter(Mandatory)][ValidatePattern('\d{4}$')][string]$Mssv)
$Mssv = $Mssv.ToLower()
$id = [string]([int]$Mssv.Substring($Mssv.Length - 4) * 100 + 1)
Get-ChildItem $PSScriptRoot -Recurse -File -Force |
  Where-Object { $_.Name -match '(\.cs|\.http|^\.env)$' -and $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
  ForEach-Object {
    $old = Get-Content $_.FullName -Raw -Encoding UTF8
    $new = $old.Replace('dtcmau000457', $Mssv).Replace('@id = 45701', "@id = $id")
    if ($new -ne $old) { Set-Content $_.FullName $new -Encoding UTF8 -NoNewline; Write-Host "Da sua $($_.FullName)" }
  }
