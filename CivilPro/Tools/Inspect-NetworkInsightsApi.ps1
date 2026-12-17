param([string]$InstallPath='C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference='Stop'
$paths=@($InstallPath,(Join-Path $InstallPath 'C3D'))
$resolve=[ResolveEventHandler]{param($s,$e)$name=(New-Object Reflection.AssemblyName $e.Name).Name;foreach($folder in $paths){$file=Join-Path $folder ($name+'.dll');if(Test-Path -LiteralPath $file){return [Reflection.Assembly]::ReflectionOnlyLoadFrom($file)}};[Reflection.Assembly]::ReflectionOnlyLoad($e.Name)}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolve)
try {
 foreach($assembly in @('AeccDbMgd','AeccPressurePipesMgd')) {
  $api=[Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $paths[1] ($assembly+'.dll')))
  $api.GetName().ToString()
  foreach($name in @('Pipe','Structure','Part','PressurePipe','PressurePart','PressurePipeNetwork','Profile','Alignment')) {
   $type=$api.GetType('Autodesk.Civil.DatabaseServices.'+$name)
   if($type){$type.FullName;$type.GetMembers()|Where-Object{$_.Name -match '^get_(MinimumCover|Slope|Length3D|Length3DCenterToCenter|InnerDiameter|InnerDiameterOrWidth|OuterHeight|OuterDiameter|PartSizeName|PartDescription|Material|RuleSetStyleName|StartStructureId|EndStructureId|StartPartId|EndPartId|RefAlignmentId|ReferenceAlignmentId|ReferenceSurfaceId|RefSurfaceId|IsCurve|IsVerticalCurve|AlignmentId|ProfileType|StartingStation|EndingStation)$|^GetProfileIds$|^StationOffset$|^ElevationAt$|^GetPointAtParam$'}|ForEach-Object{$_.ToString()}}
  }
  $settings=$api.GetType('Autodesk.Civil.Settings.SettingsUnitZone');if($settings){$settings.GetProperties()|ForEach-Object{$_.ToString()}}
  $api.GetExportedTypes()|Where-Object{$_.IsEnum -and $_.Name -match 'ImperialToMetric|DrawingUnitType'}|ForEach-Object{$_.FullName;[Enum]::GetNames($_)}
 }
}finally{[AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolve)}
