# ===== Bai 8 - Ma nguon 8.13 (da chinh): Dockerfile cho Notification.Api =====
# Build context = thu muc EduSubmitCompose (compose.yaml: context: .)

# --- Giai doan 1 "build": SDK day du de restore + bien dich + publish ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Project tham chieu (hop dong dung chung) + .csproj truoc -> restore duoc cache
COPY src/EduSubmit.Contracts/ EduSubmit.Contracts/
COPY src/Notification.Api/Notification.Api.csproj Notification.Api/
RUN dotnet restore Notification.Api/Notification.Api.csproj
COPY src/Notification.Api/ Notification.Api/
RUN dotnet publish Notification.Api/Notification.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# --- Giai doan 2 "chay": chi runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=15s --retries=3 \
  CMD ["dotnet", "Notification.Api.dll", "--health"]
ENTRYPOINT ["dotnet", "Notification.Api.dll"]
