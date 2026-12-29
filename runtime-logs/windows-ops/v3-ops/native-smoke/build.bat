@echo off
setlocal
set "MANDREL=D:\jdk\mandrel-25.0.4.1-Final"
set "JAVA_HOME=%MANDREL%"
set "PATH=%MANDREL%\bin;%PATH%"
call "D:\work\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul 2>&1
echo VCINSTALLDIR=%VCINSTALLDIR%
echo --- javac ---
"%MANDREL%\bin\javac.exe" Hello.java
if errorlevel 1 goto :fail
echo --- native-image ---
"%MANDREL%\bin\native-image.cmd" --no-fallback -cp . Hello hello-smoke
if errorlevel 1 goto :fail
echo --- run ---
hello-smoke.exe
echo BUILD_EXIT=0
goto :eof
:fail
echo BUILD_EXIT=1
exit /b 1
