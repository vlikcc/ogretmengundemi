# syntax=docker/dockerfile:1
FROM node:26-slim AS onyuz
WORKDIR /kaynak
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS sunucu
WORKDIR /kaynak
COPY backend/src/OgretmenGundemi/OgretmenGundemi.csproj ./
RUN dotnet restore --use-current-runtime
COPY backend/src/OgretmenGundemi/ ./
RUN dotnet publish -c Release -o /cikti --no-restore --use-current-runtime --self-contained false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /uygulama
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/* \
    && mkdir /veri && chown app:app /veri
COPY --from=sunucu /cikti ./
COPY --from=onyuz /kaynak/dist/frontend/browser ./wwwroot
ENV ASPNETCORE_HTTP_PORTS=8080 Depo__Klasor=/veri
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "OgretmenGundemi.dll"]
