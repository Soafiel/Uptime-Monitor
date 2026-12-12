#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:8080}"

echo "Waiting for the API behind the web proxy"
for i in $(seq 1 60); do
  if curl -fsS "$BASE_URL/api/health" >/dev/null 2>&1; then
    break
  fi
  sleep 2
done
curl -fsS "$BASE_URL/api/health"
echo

echo "Checking that the dashboard is served"
curl -fsS "$BASE_URL/" | grep -q "Uptime Monitor"

echo "Waiting for the first check results"
for i in $(seq 1 60); do
  checked=$(curl -fsS "$BASE_URL/api/monitors" | python3 -c "import sys, json; print(sum(1 for m in json.load(sys.stdin) if m['success'] is not None))")
  if [ "$checked" -ge 1 ]; then
    echo "OK: $checked monitor(s) have results"
    break
  fi
  if [ "$i" -eq 60 ]; then
    echo "No monitor produced a result in time"
    exit 1
  fi
  sleep 5
done

echo "Adding a monitor through the API"
curl -fsS -X POST "$BASE_URL/api/monitors" \
  -H "Content-Type: application/json" \
  -d '{"url":"https://example.org","name":"smoke-test","intervalSeconds":30}' >/dev/null

echo "Waiting for the new monitor to be checked"
for i in $(seq 1 30); do
  state=$(curl -fsS "$BASE_URL/api/monitors" | python3 -c "import sys, json; print(next((str(m['success']) for m in json.load(sys.stdin) if m['monitor'] == 'smoke-test'), 'missing'))")
  if [ "$state" = "True" ] || [ "$state" = "False" ]; then
    echo "OK: smoke-test monitor checked (success=$state)"
    break
  fi
  if [ "$i" -eq 30 ]; then
    echo "The new monitor was never checked, state=$state"
    exit 1
  fi
  sleep 5
done

echo "Checking the Prometheus metrics endpoint"
curl -fsS "$BASE_URL/metrics" | grep -q "uptime_monitor_up"

echo "Checking that private targets are rejected"
status=$(curl -s -o /dev/null -w "%{http_code}" -X POST "$BASE_URL/api/monitors" \
  -H "Content-Type: application/json" \
  -d '{"url":"http://127.0.0.1:8080","name":"ssrf-test"}')
if [ "$status" != "400" ]; then
  echo "Expected 400 for a private target, got $status"
  exit 1
fi

echo "Checking the events endpoint"
curl -fsS "$BASE_URL/api/events" >/dev/null

echo "Deleting the monitor"
curl -fsS -X DELETE "$BASE_URL/api/monitors/smoke-test" >/dev/null

echo "Smoke test passed"
