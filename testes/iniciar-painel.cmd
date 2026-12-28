@echo off
title Painel de Testes - Sistema de Cadastro
node "%~dp0painel.js" --abrir
if errorlevel 1 pause
