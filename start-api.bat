@echo off
cd /d "%~dp0"
dotnet run --project src\Przychodnia.Api
echo.
echo API zatrzymane. Okno mozesz zamknac.
pause
