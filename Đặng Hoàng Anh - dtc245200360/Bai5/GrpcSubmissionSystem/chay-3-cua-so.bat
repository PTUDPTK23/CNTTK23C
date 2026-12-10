@echo off
REM Mo 2 cua so chay 2 dich vu (cua so thu 3 la cmd nay: dung de gui bai / chay client)
cd /d "%~dp0"
start "Grading.GrpcService :5101" cmd /k dotnet run --project src\Grading.GrpcService --urls http://localhost:5101
timeout /t 5 >nul
start "Submission.GrpcApi :5000" cmd /k dotnet run --project src\Submission.GrpcApi --urls http://localhost:5000
echo.
echo Cua so 3: thu bang  dotnet run --project src\Submission.GrpcClient
echo hoac  curl -X POST http://localhost:5000/api/submissions -H "Content-Type: application/json" -d "{\"assignmentId\":1,\"studentId\":\"SV001\",\"answerText\":\"gRPC dung hop dong .proto de tao client stub va server stub.\"}"
