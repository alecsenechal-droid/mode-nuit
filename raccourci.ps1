# Ajoute "Mode nuit" au menu Demarrer (pour le bouton etoile). Avec -Annuler : l'enleve.
param([switch]$Annuler)
$lien = "$([Environment]::GetFolderPath('Programs'))\Mode nuit.lnk"
if ($Annuler) { Remove-Item $lien -ErrorAction SilentlyContinue; "Raccourci enleve."; return }
$r = (New-Object -ComObject WScript.Shell).CreateShortcut($lien)
$r.TargetPath = "$PSScriptRoot\ModeNuit.exe"
$r.WorkingDirectory = $PSScriptRoot
$r.Description = "Mode nuit"
$r.Save()
"Raccourci cree : $(Test-Path $lien)"
