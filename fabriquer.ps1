# Reconstruit ModeNuit.exe apres une modification des fichiers .cs (outil deja inclus dans Windows).
# Si le mode nuit roule, son .exe est verrouille :  .\fabriquer.ps1 -Sortie ModeNuit-nouveau.exe
param([string]$Sortie = "ModeNuit.exe")
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
if (-not (Test-Path "$net\csc.exe")) { $net = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319" }   # Windows 32 bits
if (-not (Test-Path "$net\csc.exe")) { throw "Compilateur introuvable : il faut .NET Framework 4 (inclus dans Windows 10 et 11)." }
$sources = "ModeNuit", "Son", "Meteo", "Paysage", "Mascotte", "Scene", "Vitre" | ForEach-Object { "$PSScriptRoot\$_.cs" }
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /optimize `
    "/out:$PSScriptRoot\$Sortie" "/win32manifest:$PSScriptRoot\ecrans.manifest" `
    "/r:$net\WPF\PresentationFramework.dll" "/r:$net\WPF\PresentationCore.dll" "/r:$net\WPF\WindowsBase.dll" `
    /r:System.Xaml.dll /r:System.Management.dll $sources
