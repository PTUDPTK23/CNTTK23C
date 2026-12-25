param([Parameter(Mandatory=$true)][string]$Mssv)
$ErrorActionPreference = "Stop"
if ($Mssv -notmatch '\d{4}$') { throw "MSSV phai ket thuc bang 4 chu so" }
$Mssv = $Mssv.ToLower()
$root = $PSScriptRoot
function Run { dotnet @args; if ($LASTEXITCODE -ne 0) { throw "Loi: dotnet $args" } }
function Put($from, $to) {
  (Get-Content "$root/$from" -Raw).Replace("__MSSV__", $Mssv) | Set-Content "$root/$to" -Encoding UTF8
}

# PubSubDemo
Set-Location $root
Run new sln -n PubSubDemo -o PubSubDemo
Set-Location "$root/PubSubDemo"
Run new classlib -n EventContracts -o src/EventContracts
Run new console -n EventPublisher -o src/EventPublisher
Run new console -n EventSubscriber -o src/EventSubscriber
Run sln add src/EventContracts src/EventPublisher src/EventSubscriber
foreach ($p in "EventPublisher","EventSubscriber") {
  Run add "src/$p" reference src/EventContracts
  Run add "src/$p" package RabbitMQ.Client --version 7.2.2
}
Run new gitignore
Remove-Item src/EventContracts/Class1.cs
Put "src_pub/StudentInfo.cs" "PubSubDemo/src/EventContracts/StudentInfo.cs"
Put "src_pub/EventContracts.cs" "PubSubDemo/src/EventContracts/EventContracts.cs"
Put "src_pub/Publisher.cs" "PubSubDemo/src/EventPublisher/Program.cs"
Put "src_pub/Subscriber.cs" "PubSubDemo/src/EventSubscriber/Program.cs"
Run build

# EduSubmit
Set-Location $root
$e = "EventDrivenNotificationSystem"
Run new sln -n $e -o $e
Set-Location "$root/$e"
Run new classlib -n EduSubmit.Contracts -o src/EduSubmit.Contracts
Run new web -n Submission.Api -o src/Submission.Api
Run new console -n Grading.Worker -o src/Grading.Worker
Run new web -n Notification.Api -o src/Notification.Api
Run new console -n Submission.RealtimeClient -o src/Submission.RealtimeClient
foreach ($p in "EduSubmit.Contracts","Submission.Api","Grading.Worker","Notification.Api","Submission.RealtimeClient") {
  Run sln add "src/$p"
}
foreach ($p in "Submission.Api","Grading.Worker","Notification.Api","Submission.RealtimeClient") {
  Run add "src/$p" reference src/EduSubmit.Contracts
}
foreach ($p in "Submission.Api","Grading.Worker","Notification.Api") {
  Run add "src/$p" package RabbitMQ.Client --version 7.2.2
}
Run add src/Submission.RealtimeClient package Microsoft.AspNetCore.SignalR.Client --version 10.0.15
Run new gitignore
Remove-Item src/EduSubmit.Contracts/Class1.cs
Put "src_edu/StudentInfo.cs" "$e/src/EduSubmit.Contracts/StudentInfo.cs"
Put "src_edu/Messages.cs" "$e/src/EduSubmit.Contracts/Messages.cs"
Put "src_edu/Api.cs" "$e/src/Submission.Api/Program.cs"
Put "src_edu/Worker.cs" "$e/src/Grading.Worker/Program.cs"
Put "src_edu/Notification.cs" "$e/src/Notification.Api/Program.cs"
Put "src_edu/Client.cs" "$e/src/Submission.RealtimeClient/Program.cs"

foreach ($pair in @(@("Submission.Api",5200), @("Notification.Api",5300))) {
  $name = $pair[0]; $port = $pair[1]
  @"
{
  "profiles": {
    "http": {
      "commandName": "Project",
      "launchBrowser": false,
      "applicationUrl": "http://localhost:$port",
      "environmentVariables": { "ASPNETCORE_ENVIRONMENT": "Development" }
    }
  }
}
"@ | Set-Content "src/$name/Properties/launchSettings.json" -Encoding UTF8
  @"
{
  "Logging": { "LogLevel": { "Default": "Information", "Microsoft.AspNetCore": "Warning" } },
  "AllowedHosts": "*",
  "RabbitMq": { "HostName": "localhost" }
}
"@ | Set-Content "src/$name/appsettings.json" -Encoding UTF8
}
$id = [int]$Mssv.Substring($Mssv.Length - 4) * 100 + 1
(Get-Content "$root/requests.http" -Raw).Replace("__MSSV__", $Mssv).Replace("__ID__", "$id") |
  Set-Content "$root/$e/requests.http" -Encoding UTF8
Run build
Set-Location $root
Write-Host "XONG. Ma bai nop dau tien: $id"
