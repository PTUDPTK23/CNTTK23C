# ===== Bai 8 - Ma nguon 8.13 (da chinh): Dockerfile cho Submission.RealtimeClient =====
# Build context = thu muc EduSubmitCompose (compose.yaml: context: .)

# --- Giai doan 1 "build": SDK day du de restore + bien dich + publish ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project tham chieu (hop dong dung chung) + .csproj truoc -> restore duoc cache
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Submission.RealtimeClient/Submission.RealtimeClient.csproj Submission.RealtimeClient/
RUN dotnet restore Submission.RealtimeClient/Submission.RealtimeClient.csproj
COPY src/Submission.RealtimeClient/ Submission.RealtimeClient/
RUN dotnet publish Submission.RealtimeClient/Submission.RealtimeClient.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# --- Giai doan 2 "chay": chi runtime ---
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Submission.RealtimeClient.dll"]
