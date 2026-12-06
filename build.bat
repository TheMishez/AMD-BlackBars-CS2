@echo off
rem Builds CS2BlackBars.exe into .\publish (needs the .NET 8 SDK: https://dotnet.microsoft.com/download)
dotnet publish src\BlackBars\BlackBars.csproj -c Release -o publish || exit /b 1
echo.
echo Done: publish\CS2BlackBars.exe
