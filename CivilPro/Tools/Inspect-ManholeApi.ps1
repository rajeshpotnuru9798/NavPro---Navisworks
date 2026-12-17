param([string]$InstallPath='C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference='Stop'
$paths=@($InstallPath,(Join-Path $InstallPath 'C3D'))
$resolver=[ResolveEventHandler]{param($s,$e)$name=(New-Object Reflection.AssemblyName $e.Name).Name;foreach($folder in $paths){$file=Join-Path $folder ($name+'.dll');if(Test-Path -LiteralPath $file){return [Reflection.Assembly]::ReflectionOnlyLoadFrom($file)}};[Reflection.Assembly]::ReflectionOnlyLoad($e.Name)}
[AppDomain]::CurrentDomain.add_ReflectionOnlyAssemblyResolve($resolver)
try {
 $civil=[Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath 'C3D/AeccDbMgd.dll'))
 foreach($name in @('Structure','Part','Surface','Network','Pipe')){
  $type=$civil.GetType('Autodesk.Civil.DatabaseServices.'+$name);$type.FullName
  $type.GetMembers()|Where-Object{$_.Name -match 'Rim|Sump|Surface|Location|Position|Connected|Resize|Control|StartPoint|EndPoint|PartType|PartSubType|StructureType|PartFamily|Rule|Reference|Lock|InnerDiameter|InnerHeight|Height|Rotation|PipeClearance|PartSize|Style|LayerId'}|ForEach-Object{$_.ToString()}
 }
 $civil.GetExportedTypes()|Where-Object{$_.IsEnum -and $_.Name -match 'Sump|StructureType|PartType|PartSubType'}|ForEach-Object{$_.FullName;[Enum]::GetNames($_)}
 $db=[Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $InstallPath 'AcDbMgd.dll'))
 foreach($name in @('Autodesk.AutoCAD.DatabaseServices.Entity','Autodesk.AutoCAD.DatabaseServices.DBObject')){
  $db.GetType($name).GetMembers()|Where-Object{$_.Name -match 'Highlight|Unhighlight|IsErased|IsWriteEnabled'}|ForEach-Object{$_.ToString()}
 }
} finally {[AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver)}
