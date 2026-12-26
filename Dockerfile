# SmartFlow - single image that serves the Angular client and the ASP.NET Core API.
#   docker build -t smartflow .
#   docker run -p 8080:8080 -e Jwt__Key="<48+ random chars>" -e Database__Provider=InMemory \
#              -e Hangfire__Enabled=false -e Seed__DemoData=true smartflow

# ---- 1. Angular client ----
FROM node:22-bookworm-slim AS client
WORKDIR /client
COPY frontend/smartflow-client/package.json frontend/smartflow-client/package-lock.json ./
RUN npm ci --no-audit --no-fund --include=optional
COPY frontend/smartflow-client/ ./
RUN npm run build -- --configuration production

# ---- 2. ASP.NET Core API ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/ ./
RUN dotnet restore src/SmartFlow.API/SmartFlow.API.csproj
RUN dotnet publish src/SmartFlow.API/SmartFlow.API.csproj -c Release -o /app --no-restore

# ---- 3. Runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./
COPY --from=client /client/dist/smartflow-client/browser ./wwwroot
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartFlow.API.dll"]
