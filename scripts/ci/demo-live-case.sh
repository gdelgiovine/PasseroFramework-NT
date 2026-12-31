#!/usr/bin/env bash
set -euo pipefail
DB="${1:?database provider required}"
ORM="${2:?ORM required}"
assembly="${3:?built test assembly required}"
case "$DB" in postgresql|mysql|sqlserver|oracle) ;; *) exit 2 ;; esac
case "$ORM" in Dapper|EntityFrameworkCore|Hybrid) ;; *) exit 2 ;; esac
cleanup() {
  local status=$?
  trap - EXIT
  if [[ "$status" != 0 ]]; then docker logs demo || true; fi
  docker rm -f -v demo || true
  exit "$status"
}
trap cleanup EXIT
export PASSERO_DEMO_LIVE_DISPOSABLE=1
set -euo pipefail
script="samples/Passero.Framework.NT.PasseroDemo.Fixtures/Schema/$DB.sql"
password="PasseroAa9$(openssl rand -hex 10)"
echo "::add-mask::$password"
case "$DB" in
  postgresql)
    docker run -d --name demo -p 127.0.0.1:5432:5432 -e POSTGRES_PASSWORD="$password" -e POSTGRES_DB=passerodemo postgres:16
    client() { docker exec -i demo psql -U postgres -d passerodemo -v ON_ERROR_STOP=1 -At; }
    ;;
  mysql)
    docker run -d --name demo -p 127.0.0.1:3306:3306 -e MYSQL_ROOT_PASSWORD="$password" -e MYSQL_DATABASE=passerodemo -e MYSQL_ROOT_HOST=% mysql:8.4
    client() { docker exec -i demo mysql -uroot -p"$password" --batch --skip-column-names passerodemo; }
    ;;
  sqlserver)
    docker run -d --name demo -p 127.0.0.1:1433:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$password" mcr.microsoft.com/mssql/server:2022-latest
    client() { docker exec -i demo /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$password" -C -b -h -1 -W; }
    ;;
  oracle)
    docker run -d --name demo -p 127.0.0.1:1521:1521 -e ORACLE_PASSWORD="$password" -e APP_USER=passerodemo -e APP_USER_PASSWORD="$password" gvenzl/oracle-free:23-slim
    client() { { printf 'WHENEVER SQLERROR EXIT SQL.SQLCODE\nWHENEVER OSERROR EXIT FAILURE\nSET HEADING OFF FEEDBACK OFF PAGESIZE 0\n'; cat; printf '\nCOMMIT;\nEXIT;\n'; } | docker exec -i demo sqlplus -L -S "passerodemo/$password@//localhost:1521/FREEPDB1"; }
    ;;
esac
probe='SELECT 1;'
if [[ "$DB" == oracle ]]; then probe='SELECT 1 FROM dual;'; fi
ready=0
for i in {1..120}; do
  if printf '%s\n' "$probe" | client >/dev/null 2>&1; then ready=1; break; fi
  sleep 5
done
test "$ready" = 1
if [[ "$DB" == sqlserver ]]; then
  printf 'CREATE DATABASE passerodemo;\nGO\n' | client
  client() { docker exec -i demo /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$password" -C -b -h -1 -W -d passerodemo; }
fi
client < "$script"
for entry in publishers:2 authors:2 titles:2 titleauthor:2 roysched:2 stores:2 salesmaster:2 salesdetails:2 pub_info:1 discounts:1 jobs:1 employee:1; do
  table=${entry%:*}
  expected=${entry#*:}
  if [[ "$DB" == oracle ]]; then table="\"$table\""; fi
  output=$(printf 'SELECT COUNT(*) FROM %s;\n' "$table" | client)
  actual=$(printf '%s\n' "$output" | tr -d '\r' | awk '/^[[:space:]]*[0-9]+[[:space:]]*$/ {gsub(/[[:space:]]/,""); print}')
  test "$actual" = "$expected"
  echo "$table: $actual rows OK"
done

case "$DB" in
  postgresql) provider=PostgreSql; connection="Host=127.0.0.1;Port=5432;Database=passerodemo;Username=postgres;Password=$password;Pooling=false" ;;
  mysql) provider=MySql; connection="Server=127.0.0.1;Port=3306;Database=passerodemo;User ID=root;Password=$password;Pooling=false;AllowPublicKeyRetrieval=true;SslMode=Disabled" ;;
  sqlserver) provider=SqlServer; connection="Server=127.0.0.1,1433;Database=passerodemo;User ID=sa;Password=$password;TrustServerCertificate=true;Pooling=false" ;;
  oracle) provider=Oracle; connection="User Id=passerodemo;Password=$password;Data Source=127.0.0.1:1521/FREEPDB1;Pooling=false" ;;
esac
echo "::add-mask::$connection"
export PASSERO_DEMO_LIVE_CONNECTION="$connection"
dotnet "$assembly" --demo-live "$provider" "$ORM"
