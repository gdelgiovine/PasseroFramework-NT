#!/usr/bin/env bash
set -euo pipefail
# Credentials are generated for this disposable localhost-only container.
password="PasseroAa9$(openssl rand -hex 10)"
echo "::add-mask::$password"
case "${1:?database provider required}" in
  SqlServer)
    docker run -d --name passero-live -p 127.0.0.1:1433:1433 \
      -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD="$password" \
      mcr.microsoft.com/mssql/server:2022-latest
    ready=0
    for attempt in {1..90}; do
      if docker exec -e SQLCMDPASSWORD="$password" passero-live sh -c '
        tool=/opt/mssql-tools18/bin/sqlcmd
        [ -x "$tool" ] || tool=/opt/mssql-tools/bin/sqlcmd
        "$tool" -S localhost -U sa -C -b -l 3 -Q "SELECT 1"' >/dev/null 2>&1; then
        ready=1
        break
      fi
      sleep 3
    done
    [ "$ready" = 1 ] || { echo "SQL Server never became ready"; exit 1; }
    docker exec -e SQLCMDPASSWORD="$password" passero-live sh -c '
      tool=/opt/mssql-tools18/bin/sqlcmd
      [ -x "$tool" ] || tool=/opt/mssql-tools/bin/sqlcmd
      "$tool" -S localhost -U sa -C -b -Q "CREATE DATABASE PasseroLive"'
    connection="Server=127.0.0.1,1433;Database=PasseroLive;User ID=sa;Password=$password;TrustServerCertificate=True;Connect Timeout=5"
    ;;
  Oracle)
    docker run -d --name passero-live -p 127.0.0.1:1521:1521 \
      -e ORACLE_PASSWORD="$password" -e APP_USER=passero -e APP_USER_PASSWORD="$password" \
      gvenzl/oracle-free:23-slim
    connection="User Id=passero;Password=$password;Data Source=127.0.0.1:1521/FREEPDB1;Connection Timeout=5"
    ;;
  MySql)
    docker run -d --name passero-live -p 127.0.0.1:3306:3306 \
      -e MYSQL_ROOT_PASSWORD="$password" -e MYSQL_DATABASE=passero -e MYSQL_USER=passero -e MYSQL_PASSWORD="$password" \
      mysql:8.4 --skip-log-bin
    connection="Server=127.0.0.1;Port=3306;Database=passero;User ID=passero;Password=$password;Connection Timeout=5;AllowPublicKeyRetrieval=True;SslMode=Disabled"
    ;;
  PostgreSql)
    docker run -d --name passero-live -p 127.0.0.1:5432:5432 \
      -e POSTGRES_DB=passero -e POSTGRES_USER=passero -e POSTGRES_PASSWORD="$password" \
      postgres:17
    connection="Host=127.0.0.1;Port=5432;Database=passero;Username=passero;Password=$password;Timeout=5"
    ;;
  *) echo "Unsupported database provider"; exit 2 ;;
esac
echo "::add-mask::$connection"
printf 'PASSERO_LIVE_CONNECTION=%s\n' "$connection" >> "${GITHUB_ENV:?Set GITHUB_ENV to an output file}"
