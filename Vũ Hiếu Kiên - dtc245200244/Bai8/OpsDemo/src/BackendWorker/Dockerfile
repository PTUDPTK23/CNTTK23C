# ===== Bai 8 - Ma nguon 8.4 (da chinh): Dockerfile nhieu giai doan cho BackendWorker =====
# Build context = thu muc OpsDemo (xem compose.yaml: context: .)

# --- Giai doan 1 "build": image SDK (~1,3 GB, co trinh bien dich) ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Chep .csproj (va tep dung chung) TRUOC roi restore: sua code ma khong them goi thi Docker
# dung lai lop cache nay
COPY src/Shared/ Shared/
COPY src/BackendWorker/BackendWorker.csproj BackendWorker/
RUN dotnet restore BackendWorker/BackendWorker.csproj
# Chep phan code con lai roi publish
COPY src/BackendWorker/ BackendWorker/
RUN dotnet publish BackendWorker/BackendWorker.csproj -c Release -o /app --no-restore /p:UseAppHost=false

# --- Giai doan 2 "chay": image aspnet (~340 MB, chi co runtime) ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=3 \
  CMD ["dotnet", "BackendWorker.dll", "--health"]
ENTRYPOINT ["dotnet", "BackendWorker.dll"]
