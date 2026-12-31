#!/usr/bin/env bash
set -euo pipefail
case "${PASSERO_SMOKE_ORM:?}" in Dapper|EF) ;; *) exit 2 ;; esac
directory="$RUNNER_TEMP/f17-diagnostics/$PASSERO_SMOKE_ORM"
mkdir -p "$directory"
export PASSERO_SMOKE_RDLC="$RUNNER_TEMP/ReportViewerCore-NT/ReportViewerCore.Sample.WinForms/Report.rdlc"
export NODE_PATH="$RUNNER_TEMP/f17-browser/node_modules"
(
  cd tests/Passero.Framework.NT.Wisej.RuntimeSmoke
  exec dotnet bin/Release/net10.0/Passero.Framework.NT.Wisej.RuntimeSmoke.dll
) > "$directory/server.log" 2>&1 &
server=$!
cleanup() {
  local status=$?
  trap - EXIT
  kill "$server" 2>/dev/null || true
  wait "$server" 2>/dev/null || true
  cat "$directory/server.log"
  exit "$status"
}
trap cleanup EXIT
ready=0
for i in {1..60}; do
  kill -0 "$server" 2>/dev/null || exit 1
  if curl -fsS http://127.0.0.1:5187/Default.html >/dev/null; then ready=1; break; fi
  sleep 1
done
test "$ready" = 1
RUNNER_TEMP="$directory" node tests/Passero.Framework.NT.Wisej.RuntimeSmoke/browser.cjs
