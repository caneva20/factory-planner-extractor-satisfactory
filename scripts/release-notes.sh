#!/bin/sh
# Prints the CHANGELOG.md notes for a release tag such as v0.3.0.
# A tag without its own section falls back to the Unreleased section.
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
