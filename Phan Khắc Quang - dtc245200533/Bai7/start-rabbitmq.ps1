# Bật RabbitMQ 3.13.7 portable (dùng khi chưa cài WSL cho Docker Desktop)
$env:ERLANG_HOME = "$env:USERPROFILE\.rabbitmq_portable\erlang"
$env:RABBITMQ_BASE = "$env:USERPROFILE\.rabbitmq_portable\data"
$env:Path = "$env:ERLANG_HOME\bin;$env:USERPROFILE\.rabbitmq_portable\rmq\rabbitmq_server-3.13.7\sbin;$env:Path"

Start-Process -FilePath "$env:ERLANG_HOME\erts-14.2.5\bin\epmd.exe" -ArgumentList "-daemon" -WindowStyle Hidden
Start-Sleep -Seconds 1
Write-Host "Dang khoi dong RabbitMQ 3.13.7 portable (cong 5672, quan tri http://localhost:15672 - guest/guest)..."
& "$env:USERPROFILE\.rabbitmq_portable\rmq\rabbitmq_server-3.13.7\sbin\rabbitmq-server.bat"
