# PersonalWeb Admin (Blazor Web App, Interactive Server).
#
# The build context MUST be the repository root, because the admin project
# references src/PersonalWeb.Data. Build and run from the repo root:
#
#   docker build -t personalweb-admin .
#   docker run --rm -p 8080:8080 \
#     -e Supabase__Url=... -e Supabase__ServiceRoleKey=... personalweb-admin
#
# See the README for the full list of required environment variables.
# Elastic Beanstalk (Docker platform) builds a Dockerfile at the repo root as is.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first so the restore layer is cached.
COPY admin/PersonalWeb.Admin/PersonalWeb.Admin.csproj admin/PersonalWeb.Admin/
COPY src/PersonalWeb.Data/PersonalWeb.Data.csproj src/PersonalWeb.Data/
RUN dotnet restore admin/PersonalWeb.Admin/PersonalWeb.Admin.csproj

COPY admin/PersonalWeb.Admin/ admin/PersonalWeb.Admin/
COPY src/PersonalWeb.Data/ src/PersonalWeb.Data/
RUN dotnet publish admin/PersonalWeb.Admin/PersonalWeb.Admin.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0
EXPOSE 8080

# The aspnet image defines a non-root "app" user and the APP_UID variable.
USER $APP_UID
ENTRYPOINT ["dotnet", "PersonalWeb.Admin.dll"]
