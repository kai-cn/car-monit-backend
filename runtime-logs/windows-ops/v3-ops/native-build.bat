@echo off
rem Spring Boot 4.1.2 AOT + GraalVM/Mandrel native-image build (Windows x64).
rem Usage: native-build.bat <project-dir> <module> <label>
rem   native-build.bat D:\work\IdeaProjects\car-monit-api-jdk25 pro-business-api api-jdk25
setlocal
if "%~3"=="" (echo usage: native-build.bat ^<project-dir^> ^<module^> ^<label^> & exit /b 2)
set "PROJ=%~1"
set "MOD=%~2"
set "LABEL=%~3"
set "MANDREL=D:\jdk\mandrel-25.0.4.1-Final"
set "JAVA_HOME=%MANDREL%"
set "PATH=%MANDREL%\bin;D:\work\apache-maven\bin;%PATH%"
set "MAVEN_OPTS=-Xmx2g -XX:+UseSerialGC"
set "LOGDIR=D:\work\runtime-logs\v3-ops\evidence"
call "D:\work\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul 2>&1
echo VCINSTALLDIR=%VCINSTALLDIR%
cd /d "%PROJ%" || (echo PROJECT_NOT_FOUND & exit /b 3)

echo ==== [1/2] install reactor modules (JVM jar) ====
call mvn.cmd -B -ntp -DskipTests install -pl "%MOD%" -am
if errorlevel 1 (echo STAGE1_FAIL & exit /b 4)

echo ==== [2/2] AOT + native-image ====
rem "clean" is required: the default JVM build already compiled VehicleTrackFlinkJob.class
rem into target/classes. The native-flink-exclude profile drops that class at compile time
rem because its Flink dependencies are provided and absent from the native classpath.
rem -DbuildArgs is the supported property of native-maven-plugin 1.1.14 (${buildArgs}).
rem A single package-level --initialize-at-run-time avoids comma-splitting issues and
rem defers all grpc-netty-shaded tcnative classes (JNI static refs) to run time.
rem NOTE: META-INF/native-image/.../native-image.properties inside BOOT-INF/classes is
rem NOT picked up by native-image for a Spring Boot fat jar; use buildArgs instead.
rem buildArgs are declared in the module pom (native-maven-plugin configuration),
rem so they apply regardless of Spring Boot parent profile merging and survive CI.
call mvn.cmd -B -ntp -Pnative,native-flink-exclude -DskipTests -pl "%MOD%" clean native:compile
if errorlevel 1 (echo STAGE2_FAIL & exit /b 5)

echo ==== artifacts ====
dir /s /b "%PROJ%\%MOD%\target\*.exe" 2>nul
echo BUILD_OK label=%LABEL%
exit /b 0
