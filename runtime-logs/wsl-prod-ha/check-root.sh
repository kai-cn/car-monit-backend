#!/usr/bin/env bash
set -uo pipefail
sudo -n true && echo SUDO_NOPASS || echo SUDO_NEEDS_PASS
systemctl list-units --state=failed --no-pager 2>&1 | head -20
systemctl is-active docker
ls -la /srv/compose/wsl-services/.env
