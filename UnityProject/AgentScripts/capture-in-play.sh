#!/bin/bash
# Usage: bash AgentScripts/capture-in-play.sh <first-name> [state-name ...]
cd "$(dirname "$0")/.." || exit 1
u() { unity command "$@" 2>&1; }
CAP() { mkdir -p Temp/UIReview; u capture game_view -- --source screen --width "${GAME_W:-1280}" --height "${GAME_H:-720}" --output-path "Temp/UIReview/$1.png" | grep -oE 'savedPath"?: *"?[^",}]*'; }
# A session that's already playing or paused is the user's: don't change or stop it.
if u editor status | grep -qE 'playMode"?: *"?(playing|paused)'; then echo "USER SESSION: the Editor is already in Play mode"; exit 3; fi
# Stop Play mode, put back the project's Run In Background value, and turn auto tick off: both persist.
finish() { u editor.playmode stop > /dev/null; u editor.playmode set_run_in_background -- --enabled false > /dev/null; u editor set_auto_tick -- --enabled false > /dev/null; }
u editor set_auto_tick > /dev/null
# Without Run In Background an unfocused Editor stays on frame 1, even with auto tick.
u editor.playmode set_run_in_background > /dev/null
u editor.playmode start > /dev/null
# Entering Play mode reloads the domain and drops the connection: wait for the Editor, don't poll.
unity status --until-ready > /dev/null 2>&1
# met: true proves frames advance; timedOut: true means the game is frozen at frame 1.
if ! u job wait -- --condition '{"member":"UnityEngine.Time.frameCount","op":"changed"}' --timeout 10 | grep -qE 'met"?: *true'; then
  echo "FROZEN: frames didn't advance"; finish; exit 2
fi
sleep 2; echo "playing"
CAP "$1"
shift
for name in "$@"; do
  u script eval --file "AgentScripts/state-$name.cs" --result-only | tr -d "\r" | grep -vE "^\s*$" | cut -c1-400
  sleep "${STATE_WAIT:-1}"; CAP "$name"
done
u console status | grep -oE '"consoleErrors": *[0-9]+'
finish
