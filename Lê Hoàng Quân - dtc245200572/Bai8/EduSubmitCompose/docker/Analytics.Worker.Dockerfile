# ===== Bài 8 – Phần 5 BT4: Dockerfile cho Analytics.Worker (chép từ Grading.Worker.Dockerfile, đổi tên project) =====
# Build context = thư mục EduSubmitCompose (compose.yaml: context: .)
# --- Giai đoạn 1 "build": SDK đầy đủ để restore + biên dịch + publish ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project tham chiếu (hợp đồng dùng chung) + .csproj trước -> restore được cache
COPY src/EventDrivenNotificationSystem.Contracts/ EventDrivenNotificationSystem.Contracts/
COPY src/Analytics.Worker/Analytics.Worker.csproj Analytics.Worker/
RUN dotnet restore Analytics.Worker/Analytics.Worker.csproj
COPY src/Analytics.Worker/ Analytics.Worker/
RUN dotnet publish Analytics.Worker/Analytics.Worker.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false
# --- Giai đoạn 2 "chạy": chỉ runtime ---
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Analytics.Worker.dll"]
