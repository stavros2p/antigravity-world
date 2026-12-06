#!/usr/bin/env bash
set -e
cd "$(dirname "$0")"
exec python3 "$PWD/server.py" --relay --port 45888
