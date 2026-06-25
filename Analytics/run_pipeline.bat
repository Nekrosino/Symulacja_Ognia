@echo off
REM One-click analytics pipeline. Pulls newest Unity CSV from LocalLow,
REM processes it, regenerates plots in output\. Pass a CSV path to override.
cd /d "%~dp0"
"%~dp0venv\Scripts\python.exe" "%~dp0run_pipeline.py" %*
pause
