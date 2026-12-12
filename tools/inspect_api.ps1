param(
    [string]$Assembly = 'D:\01Programs\03Games\09SPT\SPT41\EscapeFromTarkov_Data\Managed\Assembly-CSharp.dll',
    [string]$Cecil = 'D:\01Programs\03Games\09SPT\SPT41\BepInEx\core\Mono.Cecil.dll'
)

$ErrorActionPreference = 'Stop'
[void][System.Reflection.Assembly]::LoadFrom($Cecil)

$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Assembly)
$module = $asm.MainModule

function Show-IL($method, [int]$max = 60) {
    if ($null -eq $method -or -not $method.HasBody) { Write-Output '    <no body>'; return }
    $i = 0
    foreach ($ins in $method.Body.Instructions) {
        if ($i -ge $max) { Write-Output '    ...'; break }
        Write-Output ("    {0}" -f $ins.ToString())
        $i++
    }
}

$gw = $module.GetType('EFT.GameWorld')
Write-Output '=== GameWorld fields matching quest/loot ==='
$gw.Fields | Where-Object { $_.Name -match 'quest|loot' } | ForEach-Object {
    Write-Output ("  {0} {1}" -f $_.FieldType.Name, $_.Name)
}

Write-Output ''
Write-Output '=== GameWorld.AllAlivePlayersList ==='
$prop = $gw.Properties | Where-Object { $_.Name -eq 'AllAlivePlayersList' }
if ($prop) {
    Write-Output ("  type: {0}" -f $prop.PropertyType.Name)
    Show-IL $prop.GetMethod 40
} else {
    Write-Output '  <not found>'
}

$player = $module.GetType('EFT.Player')
Write-Output ''
Write-Output '=== Player properties matching health/alive ==='
$player.Properties | Where-Object { $_.Name -match 'Health|Alive' } | ForEach-Object {
    Write-Output ("  {0} {1}" -f $_.PropertyType.Name, $_.Name)
}

Write-Output ''
Write-Output '=== Player.IsAlive? ==='
$pa = $player.Properties | Where-Object { $_.Name -eq 'IsAlive' }
if ($pa) { Write-Output ("  type: {0}" -f $pa.PropertyType.Name); Show-IL $pa.GetMethod 20 } else { Write-Output '  <not found on Player>' }

Write-Output ''
Write-Output '=== Types with IsAlive property (EFT.HealthSystem) ==='
$module.Types | Where-Object { $_.Namespace -like 'EFT.HealthSystem*' } | ForEach-Object {
    $t = $_
    $ip = $t.Properties | Where-Object { $_.Name -eq 'IsAlive' }
    if ($ip) { Write-Output ("  {0}.{1} : {2}" -f $t.FullName, $ip.Name, $ip.PropertyType.Name) }
}

Write-Output ''
Write-Output '=== LootItem members matching Id/Template/Quest ==='
$li = $module.GetType('EFT.Interactive.LootItem')
if ($li) {
    $li.Properties | Where-Object { $_.Name -match 'Id$|Template|Quest' } | ForEach-Object {
        Write-Output ("  prop {0} {1}" -f $_.PropertyType.Name, $_.Name)
    }
    $li.Fields | Where-Object { $_.Name -match 'Id$|Template|Quest' } | ForEach-Object {
        Write-Output ("  field {0} {1}" -f $_.FieldType.Name, $_.Name)
    }
} else { Write-Output '  <LootItem not found>' }

$asm.Dispose()
