@echo off
rem Fast native-image parameter iteration: reuse the exact @argfile produced by
rem native:compile so we skip the ~3min Spring AOT phase during troubleshooting.
rem Usage: native-retry-from-args.bat <args-file> <label>
setlocal
if "%~2"=="" (echo usage: native-retry-from-args.bat ^<args-file^> ^<label^> & exit /b 2)
set "ARGS=%~1"
set "LABEL=%~2"
set "MANDREL=D:\jdk\mandrel-25.0.4.1-Final"
set "JAVA_HOME=%MANDREL%"
set "PATH=%MANDREL%\bin;%PATH%"
call "D:\work\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul 2>&1
echo VCINSTALLDIR=%VCINSTALLDIR%
echo ARGS=%ARGS%
cd /d "D:\work\IdeaProjects\car-monit-api-jdk25"
call "%MANDREL%\bin\native-image.cmd" @"%ARGS%"
if errorlevel 1 (echo NATIVE_FAIL label=%LABEL% & exit /b 5)
echo NATIVE_OK label=%LABEL%
dir /b "D:\work\IdeaProjects\car-monit-api-jdk25\pro-business-api\target\*.exe"
exit /b 0
