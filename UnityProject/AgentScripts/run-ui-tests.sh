#!/bin/bash
# Usage: bash AgentScripts/run-ui-tests.sh <TestClassName> [playmode|editmode]
cd "$(dirname "$0")/.." || exit 1
mkdir -p Temp
u() { unity command "$@" 2>&1; }
printf '%s\n' 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();' 'return "scenes saved";' > Temp/save-scenes.cs
u script eval --file Temp/save-scenes.cs | grep -q "scenes saved" || echo "warning: couldn't save the open scenes"
# Read only what this run logs: console clear would also delete the user's own entries.
c=$(u console status | grep -oE '"cursor": *[0-9]+' | grep -oE '[0-9]+$')
log() { if [ -n "$c" ]; then u console get -- --since "$c" "$@"; else u console get -- --tail 60 "$@"; fi; }
# Exit 0: compiled. 6: compile errors. 17: the Editor is busy, so retry. 12: no Editor answered.
for i in 1 2 3; do r=$(unity recompile 2>&1); rc=$?; [ "$rc" -ne 17 ] && break; sleep 5; done
if [ "$rc" -eq 6 ]; then echo "COMPILE ERRORS:"; echo "$r" | grep -E 'error CS' | head -10; exit 1; fi
if [ "$rc" -ne 0 ]; then echo "recompile exit $rc: run unity status (Safe Mode, no Editor, or a dialog)"; echo "$r" | tail -5; exit 1; fi
rm -rf Temp/UIStates
u test run -- --mode "${2:-playmode}" --filter "$1" --async-tests true > /dev/null
sleep 3
for i in $(seq 1 20); do
  t=$(u test status --format json | tr '\n' ' ')
  echo "$t" | grep -qE '"status": *"(completed|no_tests)"' && break; sleep 3
done
echo "$t" | grep -oE '"status": *"[a-z_]+"|"(total|passed|failed)": *[0-9]+' | tr -d '" ' | paste -sd' ' -
echo "$t" | grep -qE '"status": *"running"' && echo "still running after 60 s: check the Console errors below"
echo "$t" | grep -oE '"message": *"[^"]*' | cut -c1-300 | head -5
log | grep -oE '\[UI check\][^"]*' | cut -c1-300
log --level error | grep -oE '"message": *"[^"]*' | cut -c1-300 | head -5
ls Temp/UIStates 2>/dev/null || echo "no captures in Temp/UIStates"
