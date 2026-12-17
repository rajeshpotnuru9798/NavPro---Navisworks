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
    $assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath 'C3D\AeccDbMgd.dll'))
    $assembly.FullName
    foreach ($name in @('Alignment', 'AlignmentEntityCollection', 'AlignmentEntity', 'AlignmentCurve', 'AlignmentLine', 'AlignmentArc', 'AlignmentSpiral', 'AlignmentSubEntity', 'AlignmentSubEntityLine', 'AlignmentSubEntityArc', 'AlignmentSubEntitySpiral', 'AlignmentEntityType', 'AlignmentType', 'SpiralDirectionType', 'CivilDocument', 'Pipe', 'Structure', 'PipeEndLocation')) {
        $prefix = if ($name -eq 'CivilDocument') { 'Autodesk.Civil.ApplicationServices.' } else { 'Autodesk.Civil.DatabaseServices.' }
        $type = $assembly.GetType($prefix + $name)
        if (!$type) { continue }
        $type.FullName
        $type.GetMembers([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly') | ForEach-Object { '  ' + $_.ToString() }
    }
}
finally { [AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver) }
