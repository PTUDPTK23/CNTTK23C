#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'chup-minh-chung.ps1') -NoInteractiveMenu
$defaultRequest = New-SubmissionPayloadJson | ConvertFrom-Json
if ($defaultRequest.PSObject.Properties['priority']) { throw 'Unexpected default priority property' }
foreach ($value in 1, 3, 9) {
    $request = New-SubmissionPayloadJson -Priority $value | ConvertFrom-Json
    if ($request.priority -is [string] -or $request.priority -ne $value) {
        throw "Priority serialization failed for $value"
    }
}
Write-Output "PASS PowerShell $($PSVersionTable.PSVersion) - omitted priority and numeric 1, 3, 9."
