@echo off
chcp 65001 >nul
cd /d "%~dp0"

echo ============================================================
echo   Suno MCP Proof of Concept v3 - Fase 2 (.NET 10)
echo ============================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERRO] .NET 10 SDK nao encontrado neste computador.
    echo Use o GitHub Actions (.github\workflows\build-poc.yml) para gerar o SunoMcpPoc.exe portatil.
    pause
    exit /b 1
)

echo [1/2] Restaurando ModelContextProtocol.Core...
dotnet restore
if errorlevel 1 (
    echo [ERRO] Falha ao restaurar pacotes.
    pause
    exit /b 1
)

echo.
echo [2/2] Executando PoC...
dotnet run --no-restore
echo.
pause
