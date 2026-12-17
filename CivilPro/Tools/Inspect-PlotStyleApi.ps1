param([string]$InstallPath = 'C:\Program Files\Autodesk\AutoCAD 2024')
# Read-only SDK inspection. Run with Windows PowerShell 5.1; no host initialization.
$ErrorActionPreference = 'Stop'
$folders = @($InstallPath, (Join-Path $InstallPath 'C3D'))
$resolver = [ResolveEventHandler] {
    param($sender, $eventArgs)
    $name = (New-Object Reflection.AssemblyName $eventArgs.Name).Name
    foreach ($folder in $folders) {
        $candidate = Join-Path $folder ($name + '.dll')
        if (Test-Path -LiteralPath $candidate) { return [Reflection.Assembly]::ReflectionOnlyLoadFrom($candidate) }
    }
    return [Reflection.Assembly]::ReflectionOnlyLoad($eventArgs.Name)
}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolver)
try {
    foreach ($file in @('AcDbMgd.dll','AcMgd.dll','AcCoreMgd.dll')) {
        $assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath $file))
        try { $types = $assembly.GetExportedTypes() }
        catch [Reflection.ReflectionTypeLoadException] { throw ('Cannot complete public API inspection: ' + ($_.Exception.LoaderExceptions | ForEach-Object Message)) }
        Write-Output ('Assembly: ' + $assembly.GetName().FullName)
        foreach ($type in $types) {
            if ($type.Name -match 'PlotStyle|PlotConfigManager|PlotConfig$|PlotSettingsValidator') {
                Write-Output ('Public type: ' + $type.FullName)
                $type.GetMembers([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly') | ForEach-Object { Write-Output ('  ' + $_.ToString()) }
            }
            elseif ($type.FullName -in @('Autodesk.AutoCAD.ApplicationServices.Application','Autodesk.AutoCAD.DatabaseServices.LayerTableRecord')) {
                $type.GetMembers([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly') |
                    Where-Object { $_.Name -match 'PlotStyle|Color|LineWeight|Linetype|Plottable|PlotStyleTableEditor' } |
                    ForEach-Object { Write-Output ($type.FullName + ' :: ' + $_.ToString()) }
            }
        }
    }
    Write-Output 'Metadata inspection only. This does not validate a CTB file or prove native plot behavior.'
}
finally { [AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver) }
