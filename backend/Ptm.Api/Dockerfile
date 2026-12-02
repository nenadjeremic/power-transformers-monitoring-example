# The API, and the import command ("import <path>"), in one image.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, so the packages stay cached while only the source changes.
COPY Ptm.Api.csproj ./
RUN dotnet restore

COPY . ./
RUN dotnet publish --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./

# The aspnet image runs as the unprivileged "app" user and listens on port 8080.
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Ptm.Api.dll"]
