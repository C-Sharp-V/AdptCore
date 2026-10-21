@echo off

setlocal

set TESTPROJECTNAME=AdptCore.Test
set PLATFORM=x64
set CONFIGURATION=Debug
set FRAMEWORK=net10.0
set TESTNAME=CSharpV.Adpt.Core.Test.HttpEndToEndTests.TestSystemCollectionsOverHttp

dotnet build "%~dp0Test\%TESTPROJECTNAME%" /p:Platform=%PLATFORM% -c %CONFIGURATION% -f %FRAMEWORK%
if errorlevel 1 goto end

dotnet test --project "%~dp0Test\%TESTPROJECTNAME%" --no-build /p:Platform=%PLATFORM% -c %CONFIGURATION% -f %FRAMEWORK% --output Detailed --filter "FullyQualifiedName=%TESTNAME%"

:end
