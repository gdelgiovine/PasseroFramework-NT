#!/usr/bin/env bash
set -euo pipefail
out="capture/F18_WinFormsNT_DataNavigator_${PASSERO_SMOKE_ORM}.mp4"
export F18_CAPTURE_DIR="$PWD/capture/screenshots"
openbox >capture/window-manager.log 2>&1 &
wm=$!
rec=""
cleanup() {
  if [[ -n "$rec" ]]; then
    kill -INT "$rec" 2>/dev/null || true
    wait "$rec" || true
  fi
  kill "$wm" 2>/dev/null || true
}
trap cleanup EXIT
sleep 1
ffmpeg -hide_banner -loglevel warning -y -f x11grab -framerate 15 -video_size 1280x800 -i "$DISPLAY" -an -c:v libx264 -preset ultrafast -crf 20 -pix_fmt yuv420p -movflags +faststart "$out" >capture/ffmpeg.log 2>&1 &
rec=$!
sleep 1
kill -0 "$rec"
set +e
dotnet tests/Passero.Framework.NT.WinFormsNT.RuntimeSmoke/bin/Release/net10.0/Passero.Framework.NT.WinFormsNT.RuntimeSmoke.dll 2>&1 | tee capture/runtime.log
result=${PIPESTATUS[0]}
set -e
kill -INT "$rec" 2>/dev/null || true
wait "$rec" || true
rec=""
ffprobe -v error -show_entries stream=codec_name,width,height,nb_frames -show_entries format=duration,size -of json "$out" | tee capture/video-info.json
if (( result != 0 )); then exit "$result"; fi
grep -F 'PASS F18' capture/runtime.log
grep -F 'CAPTURE Native ReportViewer' capture/runtime.log
for stage in QBE_criteria QBE_results QBE_builder QBE_export Native_ReportViewer; do
  test -s "$F18_CAPTURE_DIR/$stage.png"
done
python3 - <<'PY'
import json
with open('capture/video-info.json') as f:
    data = json.load(f)
assert float(data['format']['duration']) >= 12, 'Incomplete video'
assert data['streams'][0]['width'] == 1280 and data['streams'][0]['height'] == 800
PY
