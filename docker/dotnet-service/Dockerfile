# syntax=docker/dockerfile:1
ARG DOTNET_VERSION=10.0

# ---------------------------------------------------------------- build stage
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
ARG SERVICE
WORKDIR /src

# Layer 1 - project files only. The slow "restore" layer is reused until a .csproj changes.
COPY global.json ./
COPY CommonService/CommonService.csproj CommonService/
COPY ${SERVICE}/${SERVICE}.csproj ${SERVICE}/
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet restore ${SERVICE}/${SERVICE}.csproj

# Layer 2 - source code, then publish (no second compile: --no-restore, no native apphost).
COPY CommonService/ CommonService/
COPY ${SERVICE}/ ${SERVICE}/
# ApiGateway ships a container-specific route file (service DNS names); use it as ocelot.json in the image.
RUN if [ -f ${SERVICE}/ocelot.Docker.json ]; then cp ${SERVICE}/ocelot.Docker.json ${SERVICE}/ocelot.json; fi
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    dotnet publish ${SERVICE}/${SERVICE}.csproj -c Release -o /app/publish --no-restore -p:UseAppHost=false

# -------------------------------------------------------------- runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
ARG SERVICE
ENV ASPNETCORE_HTTP_PORTS=8080 \
    APP_DLL=${SERVICE}.dll
WORKDIR /app
COPY --from=build /app/publish .
USER app
EXPOSE 8080
ENTRYPOINT ["/bin/sh", "-c", "exec dotnet \"$APP_DLL\""]