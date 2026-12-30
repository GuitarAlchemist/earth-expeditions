#!/bin/sh
# Takes the official BRUTAL logo from its owner's repository, at a fixed revision, and checks it.
set -eu
sha=59768c2ab60fc835af29b1d686e5a76604e959fb4e84adf2bfb7fd26e7355d0c
to="$(cd "$(dirname "$0")/.." && pwd)/src/EarthExpeditions/branding/LOGO_BRUTAL_WHT.png"
curl -fsSL -o "$to.part" https://raw.githubusercontent.com/ahwootech/brutal-branding/5d38373a24fed6f8afcc8bc803c96b6163ddf4b4/LOGO_BRUTAL_WHT.png
echo "$sha  $to.part" | sha256sum -c - && mv "$to.part" "$to"
