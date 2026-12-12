param(
    [string]$Assembly = 'D:\01Programs\03Games\09SPT\SPT41\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll',
    [string]$Cecil = 'D:\01Programs\03Games\09SPT\SPT41\BepInEx\core\Mono.Cecil.dll'
)

$ErrorActionPreference = 'Stop'
[void][System.Reflection.Assembly]::LoadFrom($Cecil)
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Assembly)
$m = $asm.MainModule

foreach ($name in @('EFT.CameraControl.CameraManager', 'EFT.CameraControl.OpticCameraManager', 'EFT.CameraControl.OpticCamera')) {
    $t = $m.GetType($name)
    Write-Output "=== $name ==="
    if (-not $t) { Write-Output '  <not found>'; continue }
    $t.Fields | Where-Object { $_.Name -match 'Camera|Optic|Scope|Fov|FOV' } | ForEach-Object {
        Write-Output ("  field {0} {1}" -f $_.FieldType.Name, $_.Name)
    }
    $t.Properties | Where-Object { $_.Name -match 'Camera|Optic|Scope|Fov|FOV' } | ForEach-Object {
        Write-Output ("  prop  {0} {1}" -f $_.PropertyType.Name, $_.Name)
    }
    $t.Methods | Where-Object { $_.Name -match 'Camera|Optic|Scope|Fov|FOV|Switch|Set' } | ForEach-Object {
        Write-Output ("  meth  {0} {1}" -f $_.ReturnType.Name, $_.Name)
    }
    Write-Output ''
}

$asm.Dispose()
