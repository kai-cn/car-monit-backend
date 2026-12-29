@echo off
ssh -p 2222 -o BatchMode=yes -o LogLevel=ERROR root@127.0.0.1 "docker save registry.cn-hangzhou.aliyuncs.com/helowin/oracle_11g:latest" | wsl -d openEuler-24.03-LTS-SP4 --exec docker load > "D:\work\runtime-logs\oracle-image-load.log" 2>&1
echo EXITCODE=%ERRORLEVEL% >> "D:\work\runtime-logs\oracle-image-load.log"
