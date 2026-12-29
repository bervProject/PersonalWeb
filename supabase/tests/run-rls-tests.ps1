# Applies supabase/migrations to a throwaway Postgres container and runs rls_verification.sql.
# Requires Docker. Usage: pwsh supabase/tests/run-rls-tests.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$name = "personalweb-rls-test-$([guid]::NewGuid().ToString('N').Substring(0, 8))"

docker run -d --rm --name $name -e POSTGRES_PASSWORD=postgres postgres:17 | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not start Postgres container' }

try {
    $ready = $false
    for ($i = 0; $i -lt 30 -and -not $ready; $i++) {
        docker exec $name pg_isready -U postgres 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { $ready = $true } else { Start-Sleep -Seconds 1 }
    }
    if (-not $ready) { throw 'Postgres did not become ready' }
    Start-Sleep -Seconds 2 # the image restarts once after init

    function Invoke-Sql([string]$file) {
        Get-Content -Raw $file | docker exec -i $name psql -U postgres -v ON_ERROR_STOP=1 -q
        if ($LASTEXITCODE -ne 0) { throw "psql failed for $file" }
    }

    # Roles that Supabase provides and the migrations rely on.
    "create role anon nologin; create role authenticated nologin; create role service_role nologin bypassrls; create schema if not exists api; grant usage on schema api to anon, authenticated, service_role; alter default privileges in schema api grant all on tables to anon, authenticated;" |
        docker exec -i $name psql -U postgres -v ON_ERROR_STOP=1 -q
    if ($LASTEXITCODE -ne 0) { throw 'Role setup failed' }

    Get-ChildItem (Join-Path $root 'migrations') -Filter *.sql | Sort-Object Name |
        ForEach-Object { Invoke-Sql $_.FullName }

    Invoke-Sql (Join-Path $PSScriptRoot 'rls_verification.sql')
}
finally {
    docker rm -f $name 2>&1 | Out-Null
}
