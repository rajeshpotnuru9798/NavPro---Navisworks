param([string]$InstallPath = 'C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference = 'Stop'
$assemblyPaths = @($InstallPath, (Join-Path $InstallPath 'C3D'))
$resolver = [System.ResolveEventHandler]{ param($sender, $eventArgs)
    $name = (New-Object System.Reflection.AssemblyName $eventArgs.Name).Name
    foreach ($folder in $assemblyPaths) {
        $candidate = Join-Path $folder ($name + '.dll')
        if (Test-Path -LiteralPath $candidate) { return [Reflection.Assembly]::ReflectionOnlyLoadFrom($candidate) }
    }
    return [Reflection.Assembly]::ReflectionOnlyLoad($eventArgs.Name)
}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolver)
try {
    foreach ($filename in @('AcDbMgd.dll', 'AcMgd.dll', 'AcCoreMgd.dll', 'AcExportLayout.dll')) {
        $assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath $filename))
        try { $types = $assembly.GetExportedTypes() }
        catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | Where-Object { $_ } }
        foreach ($type in $types | Where-Object { $_.Name -match 'ExportLayout|DsdData|DsdEntry|Publisher|PlotSettingsValidator|PlotConfigManager|PlotConfigInfo|PlotProgress|LayoutManager' }) {
            $type.FullName
            $type.GetMembers([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly') | ForEach-Object { '  ' + $_.ToString() }
        }
    }
}
finally { [AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver) }
