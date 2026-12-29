#!/usr/bin/env bash
# @description Git askpass helper for WSL; reads token from a local protected file without printing it.
# @author Tencent Hunyuan Hy
# @date 2026-11-23 01:07:45
# @usage GIT_ASKPASS=/home/dev/tools/git-askpass.sh git push
# @dependencies /home/dev/.gh_token_wsl.
case "$1" in
  Username*) printf '%s' 'x-access-token' ;;
  Password*) cat /home/dev/.gh_token_wsl ;;
  *) printf '' ;;
esac
