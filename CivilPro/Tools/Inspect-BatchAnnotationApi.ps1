param([string]$InstallPath='C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference='Stop'
$paths=@($InstallPath,(Join-Path $InstallPath 'C3D'))
$resolve=[ResolveEventHandler]{param($s,$e)$name=(New-Object Reflection.AssemblyName $e.Name).Name;foreach($folder in $paths){$file=Join-Path $folder ($name+'.dll');if(Test-Path -LiteralPath $file){return [Reflection.Assembly]::ReflectionOnlyLoadFrom($file)}};[Reflection.Assembly]::ReflectionOnlyLoad($e.Name)}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolve)
try {
 foreach($assembly in @('AeccDbMgd','AeccPressurePipesMgd')) {
  $api=[Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $paths[1] ($assembly+'.dll')))
  $api.GetName().ToString()
  $label=$api.GetType('Autodesk.Civil.DatabaseServices.Label');if($label){$label.GetProperties()|Where-Object{$_.Name -match 'LabelLocation|Dragged|Pinned|Leader|Allows'}|ForEach-Object{'{0} writable={1} {2}' -f $_.Name,$_.CanWrite,$_.PropertyType.FullName};$label.GetMethods()|Where-Object{$_.Name -match '^ResetLocation$|^Reset$'}|ForEach-Object{$_.ToString()}}
  foreach($name in @('Autodesk.Civil.DatabaseServices.GeneralSegmentLabel','Autodesk.Civil.DatabaseServices.FeatureLine','Autodesk.Civil.DatabaseServices.Styles.LabelStylesRootPressurePipesExtension','Autodesk.Civil.DatabaseServices.Styles.LabelStyle')){
   $t=$api.GetType($name);if($t){$t.FullName;$t.GetMethods([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly')|Where-Object{$_.Name -notmatch '^set_'}|ForEach-Object{$_.ToString()}}
  }
  foreach($name in @('Autodesk.Civil.DatabaseServices.Styles.LabelStylesRootPressurePipesExtension','Autodesk.Civil.DatabaseServices.Styles.StylesRoot','Autodesk.Civil.DatabaseServices.SurfaceElevationLabel','Autodesk.Civil.DatabaseServices.Label','Autodesk.Civil.DatabaseServices.Styles.LabelStyle','Autodesk.Civil.DatabaseServices.Corridor','Autodesk.Civil.DatabaseServices.Styles.LabelStylesPipeRoot','Autodesk.Civil.DatabaseServices.Styles.LabelStylesSurfaceRoot','Autodesk.Civil.DatabaseServices.PressurePart')) {
   $t=$api.GetType($name);if($t){$t.FullName;$t.GetMethods()|Where-Object{$_.Name -match 'Get.*LabelStyles|Get.*Ids|^get_(MarkerStyles|GeneralMarkerStyles|CorridorSurfaces|Location|FeatureId|PlanProfileLabelStyles|LabelStyles|SpotElevationLabelStyles|SlopeLabelStyles)$'}|ForEach-Object{$_.ToString()}}
  }
  foreach($t in $api.GetExportedTypes()|Where-Object{$_.Name -match '^(PipeLabel|StructureLabel|PressurePipeLabel|PressureFittingLabel|PressureAppurtenanceLabel|SurfaceElevationLabel|SurfaceSlopeLabel|CorridorPointLabel|Grading|GradingGroup|CorridorSurface|LabelStyles.*Pressure.*|LabelStyleCollection)$'}) {
   $t.FullName
   $t.GetMethods()|Where-Object{$_.Name -match '^Create$|^GetAvailableLabelIds$|^get_(FeatureId|LabelLocation|Ratio|SurfaceId|Surface|GradingGroups|Location|AnchorInfo|StyleId|PlanProfileLabelStyles|PlanLabelStyles)$'}|ForEach-Object{$_.ToString()}
   if($t.Name -match 'Grading|CorridorSurface'){$t.GetProperties()|ForEach-Object{$_.ToString()}}
  }
  foreach($t in $api.GetExportedTypes()|Where-Object{$_.Name -match '^(LabelStylesRoot|LabelStylesPressure.*|LabelStylesSurface|LabelStylesPipe|LabelStylesStructure)$'}){$t.FullName;$t.GetProperties()|ForEach-Object{$_.ToString()}}
 }
}finally{[AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolve)}
