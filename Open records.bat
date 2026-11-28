@echo off
rem Refreshes the records data and opens the comparison page
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0update_records.ps1"
