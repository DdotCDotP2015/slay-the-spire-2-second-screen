#!/bin/bash
# Builds the mod and the DroidDeck companion package, which carries the mod, into dist/.
#   ./build.sh                  both
#   ./build.sh --package-only   only the companion package, with the mod as last built
# Needs the .NET 9 SDK in tools/dotnet (or DOTNET), and sts2.dll and GodotSharp.dll from the installed game in work/ref.
# Libraries of other supported game versions go in work/ref-<version>: the mod must come out the same file for each.
set -euo pipefail

root="$(cd "$(dirname "$0")" && pwd)"
dotnet="${DOTNET:-$root/tools/dotnet/dotnet}"
die() { echo "error: $*" >&2; exit 1; }
[ $# -le 1 ] || die "expected at most one argument"
case "${1:-}" in ""|--package-only) ;; *) die "unknown option: $1" ;; esac

# The version is written in three places.
versions="$(sed -nE 's/.*("version": "|<Version>)([0-9.]+).*/\2/p' "$root/mod/SecondScreen.json" "$root/mod/SecondScreen.csproj" "$root/companion/companion.json" | sort -u)"
[ "$(wc -l <<< "$versions")" -eq 1 ] || die "Versions differ: $(echo $versions)"

mkdir -p "$root/work" "$root/dist"
if [ -z "${1:-}" ]; then
    [ -x "$dotnet" ] || die ".NET SDK not found at $dotnet (see CONTRIBUTING.md)."
    [ -f "$root/work/ref/sts2.dll" ] || die "No game libraries in work/ref (see CONTRIBUTING.md)."
    export DOTNET_CLI_HOME="$root/tools" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
    rm -rf "$root/work/build" "$root/dist/SecondScreen"
    "$dotnet" build "$root/mod" -c Release -o "$root/work/build" -v quiet
    for ref in "$root"/work/ref-*/; do
        [ -f "$ref/sts2.dll" ] || continue
        version="$(basename "$ref")"; version="${version#ref-}"
        "$dotnet" build "$root/mod" -c Release -o "$root/work/build-check" -v quiet --no-incremental -p:GameRef="${ref%/}"
        cmp -s "$root/work/build/SecondScreen.dll" "$root/work/build-check/SecondScreen.dll" || die "The mod does not fit game version $version."
        echo "Public members fit game version $version"
    done
    rm -rf "$root/work/build-check"
    mkdir "$root/dist/SecondScreen"
    cp "$root/work/build/SecondScreen.dll" "$root/mod/SecondScreen.json" "$root/dist/SecondScreen/"
    echo "Built dist/SecondScreen"
    # What Mega Crit's uploader sends to the Steam Workshop.
    rm -rf "$root/workshop/content"
    cp -R "$root/dist/SecondScreen" "$root/workshop/content"
fi

[ -f "$root/dist/SecondScreen/SecondScreen.dll" ] || die "The mod is not built yet; run ./build.sh first."
cmp -s "$root/mod/SecondScreen.json" "$root/dist/SecondScreen/SecondScreen.json" || die "The built mod is out of date; run ./build.sh first."
stage="$(mktemp -d "$root/work/package.XXXXXX")"
trap 'rm -rf "$stage"' EXIT
mkdir "$stage/page" "$stage/game"
cp "$root/companion/companion.json" "$root/LICENSE" "$stage/"
cp "$root/panel/index.html" "$stage/page/"
cp -R "$root/dist/SecondScreen" "$stage/game/"
(cd "$stage" && zip -qXDr new.zip companion.json LICENSE page game)
mv -f "$stage/new.zip" "$root/dist/sts2-second-screen.ddcompanion"
echo "Built dist/sts2-second-screen.ddcompanion"
