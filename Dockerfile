# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src

COPY AiOverviewTracker.sln ./
COPY src/AiOverviewTracker.Domain/AiOverviewTracker.Domain.csproj src/AiOverviewTracker.Domain/
COPY src/AiOverviewTracker.Application/AiOverviewTracker.Application.csproj src/AiOverviewTracker.Application/
COPY src/AiOverviewTracker.Infrastructure/AiOverviewTracker.Infrastructure.csproj src/AiOverviewTracker.Infrastructure/
COPY src/AiOverviewTracker.Api/AiOverviewTracker.Api.csproj src/AiOverviewTracker.Api/
RUN dotnet restore src/AiOverviewTracker.Api/AiOverviewTracker.Api.csproj

COPY src ./src
RUN dotnet publish src/AiOverviewTracker.Api/AiOverviewTracker.Api.csproj -c Release -r linux-x64 --self-contained true -o /app/publish

FROM mcr.microsoft.com/playwright/dotnet:v1.52.0-noble AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
ENV ARTIFACTS_ROOT=/data/artifacts

COPY --from=build /app/publish ./
RUN mkdir -p /data/artifacts /app/logs

EXPOSE 8080
ENTRYPOINT ["./AiOverviewTracker.Api"]
