@echo off
setlocal DisableDelayedExpansion
cd /d "%~dp0frontend"
set "NEXT_PUBLIC_PIM_MODE=api"
set "PIM_BACKEND_URL=http://localhost:5112"
if not exist node_modules call npm ci
if errorlevel 1 exit /b 1
call npm run dev -- -p 3212
if errorlevel 1 pause
