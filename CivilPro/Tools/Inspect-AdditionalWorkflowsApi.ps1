param([string]$InstallPath='C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference='Stop'
$paths=@($InstallPath,(Join-Path $InstallPath 'C3D'))
$resolver=[ResolveEventHandler]{param($sender,$eventArgs) $name=([Reflection.AssemblyName]::new($eventArgs.Name)).Name;foreach($folder in $paths){$p=Join-Path $folder ($name+'.dll');if(Test-Path -LiteralPath $p){return [Reflection.Assembly]::ReflectionOnlyLoadFrom($p)}};return [Reflection.Assembly]::ReflectionOnlyLoad($eventArgs.Name)}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolver)
try{
 foreach($file in @('AcDbMgd.dll','C3D\AeccDbMgd.dll','C3D\AeccPressurePipesMgd.dll')){
  $assembly=[Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath $file));$assembly.FullName
  foreach($type in $assembly.GetExportedTypes() | Where-Object {$_.Name -match '^(Profile|ProfileView|TinSurface|TinVolumeSurface|Surface|BoundedVolumeInfo|VolumeSurfaceProperties|Pipe|Structure|Network|PartsList|PartFamily|PartSize|ProfileStyleCollection|ProfileLabelSetStyleCollection|TinSurfaceTriangle|TinSurfaceVertex|BlockTableRecord|Viewport|LayoutManager|Layout|PressurePartSize)$'}){
   $type.FullName
   $type.GetMembers([Reflection.BindingFlags]'Public,Instance,Static,DeclaredOnly')|ForEach-Object{'  '+$_.ToString()}
  }
 }
}finally{[AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver)}

