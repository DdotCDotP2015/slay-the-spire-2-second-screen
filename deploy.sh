#!/bin/bash
# Builds the mod and installs it on an Android device running DroidDeck, over ADB.
#   ./deploy.sh             build, install the mod and the panel (the game must be closed)
#   ./deploy.sh --restart   the same, then quit and start the game
#   ./deploy.sh --panel     only the panel; the game can stay open
# Needs USB or wireless debugging, DroidDeck > Setup > Developer > droiddeckctl, and a running Steam session.
set -euo pipefail

root="$(cd "$(dirname "$0")" && pwd)"
app=2868840
ctl="${DROIDDECKCTL:-$root/tools/droiddeck-ctl/droiddeckctl}"
export PATH="$root/tools/android/platform-tools:$PATH"
inbox=/storage/emulated/0/Android/data/com.droiddeck.launcher/files/agent-inbox/sts2-second-screen
game="/root/.local/share/Steam/steamapps/common/Slay the Spire 2"

die() { echo "error: $*" >&2; exit 1; }
# Runs droiddeckctl; prints a guest command's output, or the reason it failed.
dd() {
    python3 "$ctl" "$@" 2>/dev/null | python3 -c '
import json, sys
try: d = json.load(sys.stdin)
except ValueError: sys.exit("no answer from droiddeckctl")
out = d.get("stdout")
if isinstance(out, dict): print(out.get("text", ""), end="")
if not d.get("ok") or d.get("exitCode"):
    err = d.get("stderr")
    sys.exit(d.get("error", {}).get("message") or (err.get("text") if isinstance(err, dict) else "") or "failed")'
}

mode="${1:-}"
[ $# -le 1 ] || die "expected at most one argument"
case "$mode" in ""|--restart|--panel) ;; *) die "unknown option: $mode" ;; esac
[ -f "$ctl" ] || die "droiddeckctl not found at $ctl (see README)."
command -v adb >/dev/null || die "adb not found (see README)."
[ "$(adb get-state 2>/dev/null)" = device ] || die "No device. Connect it and allow debugging."

if [ -z "${DD_LEASE:-}" ]; then
    DD_LEASE="$(python3 "$ctl" reserve --purpose "mod deploy" --minutes 10 2>/dev/null | python3 -c 'import json,sys; print(json.load(sys.stdin).get("lease") or "")' || true)"
    [ -n "$DD_LEASE" ] || die "The device is in use by another droiddeckctl session."
    export DD_LEASE
    trap 'python3 "$ctl" release >/dev/null 2>&1 || true' EXIT
fi

if [ "$mode" = --panel ]; then
    "$root/build.sh" --package-only
else
    running="$(dd guest -- sh -c 'pgrep -x "SlayTheSpire2.e" || pgrep -x "SlayTheSpire2.exe" || true')"
    [ -z "$running" ] || [ "$mode" = --restart ] || die "Slay the Spire 2 is running. Close it, or use --restart."
    "$root/build.sh"
    # Quit first: Windows builds lock the DLLs they have loaded.
    [ -z "$running" ] || dd quit "$app"
    adb shell mkdir -p "$inbox"
    sums=""
    for f in SecondScreen.dll SecondScreen.json; do
        adb push "$root/dist/SecondScreen/$f" "$inbox/$f" >/dev/null
        sums="$sums$(shasum -a 256 "$root/dist/SecondScreen/$f" | cut -d' ' -f1)  $f
"
    done
    # Only this mod's own folder is touched.
    dd guest --timeout 60 -- sh -c "set -e; cd '$inbox'; printf '%s' '$sums' | sha256sum -c - >/dev/null
        mkdir -p '$game/mods/SecondScreen'; cp SecondScreen.dll SecondScreen.json '$game/mods/SecondScreen/'; rm -f SecondScreen.dll SecondScreen.json"
    echo "Installed the mod."
fi
dd companion push "$root/dist/sts2-second-screen.ddcompanion" --app "$app"
echo "Installed the panel."

if [ "$mode" = --restart ]; then
    # DroidDeck may end its session along with the game.
    dd start steam --wait --reuse
    dd launch "$app" --wait
    echo "Slay the Spire 2 is starting."
fi
