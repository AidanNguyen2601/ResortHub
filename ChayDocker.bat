@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"
set LOG=run.log
echo ResortHub %date% %time% > %LOG%
docker info >nul 2>&1
if errorlevel 1 (
  echo Docker Desktop chua chay. Mo Docker Desktop roi chay lai tep nay.
  echo ===FAIL docker >> %LOG%
  goto end
)
powershell -NoProfile -ExecutionPolicy Bypass -File tools\env.ps1 >> %LOG% 2>&1
if errorlevel 1 (
  echo Khong tao duoc .env, xem %LOG%
  echo ===FAIL env >> %LOG%
  goto end
)
for /f "usebackq eol=# tokens=1,2 delims==" %%a in (".env") do set %%a=%%b

rem Sao luu CSDL truoc khi cap nhat, giu trong thu muc backups.
rem Da co du lieu (volume resorthub_resorthub-db) thi bat PostgreSQL neu dang tat, doi san sang roi moi sao luu.
docker volume ls -q -f name=^^resorthub_resorthub-db$ > "%TEMP%\resorthub.vol"
set HASDB=
set /p HASDB=<"%TEMP%\resorthub.vol"
if not defined HASDB goto nobackup
docker compose up -d postgres >> %LOG% 2>&1
if errorlevel 1 (
  echo Khong bat duoc PostgreSQL de sao luu, dung lai de giu an toan du lieu.
  echo ===FAIL backup >> %LOG%
  goto end
)
set /a W=0
:dbwait
docker exec resorthub-postgres pg_isready -U resorthub -d resorthub >nul 2>&1 && goto dbready
set /a W+=1
if %W% geq 60 (
  echo PostgreSQL chua san sang sau 2 phut, dung lai de giu an toan du lieu.
  echo ===FAIL backup >> %LOG%
  goto end
)
ping -n 3 127.0.0.1 >nul
goto dbwait
:dbready
if not exist backups mkdir backups
for /f %%t in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss"') do set STAMP=%%t
docker exec resorthub-postgres pg_dump -U resorthub -Fc resorthub > "backups\resorthub-!STAMP!.dump"
if errorlevel 1 (
  echo Sao luu khong thanh cong, dung lai de giu an toan du lieu.
  echo ===FAIL backup >> %LOG%
  goto end
)
echo Da sao luu backups\resorthub-!STAMP!.dump
:nobackup

echo Dang build va khoi dong. Lan dau mat vai phut...
docker compose up -d --build >> %LOG% 2>&1
if errorlevel 1 (
  echo Loi khi build, xem %LOG%
  echo ===FAIL build >> %LOG%
  goto end
)
echo Dang tao CSDL va du lieu mau...
set /a N=0
:wait
curl -s -f -o nul http://localhost:%WEB_PORT%/health && goto ok
set /a N+=1
if %N% geq 120 (
  echo Chua khoi dong duoc, xem %LOG%
  docker logs --tail 60 resorthub-web >> %LOG% 2>&1
  echo ===FAIL start >> %LOG%
  goto end
)
rem Doi 5 giay. Khong dung timeout vi lenh nay loi khi chay khong co ban phim (goi tu chuong trinh khac).
ping -n 6 127.0.0.1 >nul
goto wait
:ok
echo ===OK http://localhost:%WEB_PORT% >> %LOG%
echo.
echo Website khach:  http://localhost:%WEB_PORT%
echo Trang quan ly:  http://localhost:%WEB_PORT%/admin
echo Mat khau nam trong tep .env (ADMIN_PASSWORD, DEMO_PASSWORD)
:end
echo.
pause
