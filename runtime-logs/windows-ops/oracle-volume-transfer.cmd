@echo off
ssh -p 2222 -o BatchMode=yes -o LogLevel=ERROR root@127.0.0.1 "tar --numeric-owner -cf - -C /var/lib/docker/volumes/c150ce72389024df2edffb02c291c00c4043b66b8f383a27300eaf33afa5bac5/_data ." | wsl -d openEuler-24.03-LTS-SP4 -u root --exec tar --numeric-owner -xf - -C /srv/oracle/oradata > "D:\work\runtime-logs\oracle-volume-transfer.log" 2>&1
echo EXITCODE=%ERRORLEVEL% >> "D:\work\runtime-logs\oracle-volume-transfer.log"
