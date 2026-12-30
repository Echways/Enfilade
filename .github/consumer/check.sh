#!/usr/bin/env bash
set -euo pipefail

envdir=$(mktemp -d)
trap 'rm -rf "$envdir"' EXIT
python3 -m venv "$envdir"
"$envdir/bin/python" -m pip install --disable-pip-version-check playwright==1.56.0
"$envdir/bin/python" -m playwright install --only-shell chromium
"$envdir/bin/python" -B .github/consumer/smoke.py
