#!/bin/sh
# Prints the CHANGELOG.md notes for a release tag such as v0.3.0 or v0.3.0-rc.1.
# A tag with its own changelog section uses it. Any other tag falls back to the Unreleased section.
set -e
cd "$(dirname "$0")/.."
version="${1#v}"

section() {
    awk -v heading="## [$1]" '
        index($0, heading) == 1 { found = 1; next }
        found && (/^## / || /^\[[^]]+\]: /) { exit }
        found { print }
    ' CHANGELOG.md
}

notes="$(section "$version")"
[ -n "$notes" ] || notes="$(section "Unreleased")"
printf '%s\n' "$notes" | sed '/./,$!d'
