#!/bin/bash
# Run the pinned SDK build from the repository root.
set -e
cd "$(dirname "$0")/.."
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/build-generator.ps1 "$@"