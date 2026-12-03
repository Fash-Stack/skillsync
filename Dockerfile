FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY Directory.Build.props ./
COPY SkillSync.slnx ./

COPY src/SkillSync.SharedKernel ./src/SkillSync.SharedKernel
COPY src/Modules ./src/Modules
COPY src/SkillSync.Worker ./src/SkillSync.Worker
COPY src/SkillSync.Api ./src/SkillSync.Api

RUN dotnet restore src/SkillSync.Api/SkillSync.Api.csproj

RUN dotnet publish src/SkillSync.Api/SkillSync.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish ./

EXPOSE 8080

ENTRYPOINT ["dotnet", "SkillSync.Api.dll"]
