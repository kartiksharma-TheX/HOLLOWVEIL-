#!/usr/bin/env bash
set -euo pipefail

# Intentionally disabled. The supplied FBX provenance points to "DOAX3 - Sayuri";
# the no-ripped-assets rule blocks this model and its textures from every build.
echo "::error::Sayuri download/import is blocked; use a separately licensed Bombay-1998 character only after review and approval."
exit 2
