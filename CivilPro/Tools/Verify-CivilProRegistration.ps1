param([string]$InstallPath = 'C:\Program Files\Autodesk\AutoCAD 2024')
$ErrorActionPreference = 'Stop'
# Run with Windows PowerShell: reflection-only reads avoid native host startup.
$root = Split-Path -Parent $PSScriptRoot
$assemblyPaths = @($InstallPath, (Join-Path $InstallPath 'C3D'), (Join-Path $root 'bin\Release\net48'))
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
    $assembly = [Reflection.Assembly]::ReflectionOnlyLoadFrom((Join-Path $root 'bin\Release\net48\CivilPro.dll'))
    [xml]$manifest = Get-Content -LiteralPath (Join-Path $root 'PackageContents.xml') -Raw
    foreach($attribute in @('ProductCode','UpgradeCode')) {
        $parsed=[guid]::Empty
        if(-not [guid]::TryParse([string]$manifest.ApplicationPackage.GetAttribute($attribute),[ref]$parsed) -or $parsed -eq [guid]::Empty){throw "Missing/invalid bundle $attribute"}
    }
    $registered = @()
    $attributes = $assembly.GetCustomAttributesData()
    $expectedPublisher='Rajesh Potnuru - Jacobs'
    $company=@($attributes|Where-Object{$_.AttributeType.Name -eq 'AssemblyCompanyAttribute'})
    $publisher=@($attributes|Where-Object{$_.AttributeType.Name -eq 'AssemblyMetadataAttribute' -and $_.ConstructorArguments[0].Value -eq 'Publisher'})
    if($manifest.ApplicationPackage.Author -ne $expectedPublisher -or $company.Count -ne 1 -or $company[0].ConstructorArguments[0].Value -ne $expectedPublisher -or $publisher.Count -ne 1 -or $publisher[0].ConstructorArguments[1].Value -ne $expectedPublisher){throw 'Publisher metadata mismatch.'}
    if (-not ($attributes | Where-Object { $_.AttributeType.Name -eq 'ExtensionApplicationAttribute' })) { throw 'ExtensionApplication registration missing.' }
    foreach ($attribute in $attributes | Where-Object { $_.AttributeType.Name -eq 'CommandClassAttribute' }) {
        $type = $attribute.ConstructorArguments[0].Value
        foreach ($method in $type.GetMethods()) {
            foreach ($command in $method.GetCustomAttributesData() | Where-Object { $_.AttributeType.Name -eq 'CommandMethodAttribute' }) {
                $registered += [string]$command.ConstructorArguments[0].Value
            }
        }
    }
    $declared = @($manifest.ApplicationPackage.Components.ComponentEntry.Commands.Command | ForEach-Object { [string]$_.Global })
    if ($registered.Count -ne $declared.Count -or (Compare-Object ($declared | Sort-Object) ($registered | Sort-Object))) { throw 'Manifest and compiled command registrations differ.' }
    if ($assembly.GetName().Version.ToString(3) -ne $manifest.ApplicationPackage.AppVersion) { throw 'Assembly/manifest version mismatch.' }
    $resources = @($assembly.GetManifestResourceNames())
    if($resources -notcontains 'CivilPro.Frontend.Assets.NwcExport.xaml'){throw 'Missing NWC Export icon.'}
    foreach($icon in (Get-Content -LiteralPath (Join-Path $root 'Tests\Artifacts\WorkflowIcons\items.json') -Raw | ConvertFrom-Json)) {
        if($resources -notcontains ('CivilPro.Frontend.Assets.'+$icon.key+'.xaml')){throw ('Missing workflow icon: '+$icon.key)}
    }
    if($resources -notcontains 'CivilPro.Frontend.Assets.PressurePipeGenerator.xaml'){throw 'Missing Pressure Generator icon.'}
    if($resources -notcontains 'CivilPro.Frontend.Assets.ReviztoClashLocator.xaml'){throw 'Missing Revizto Clash Locator icon.'}
    if($resources -notcontains 'CivilPro.Frontend.Assets.LabelOverlapper.xaml'){throw 'Missing Label Overlapper icon.'}
    if($resources -notcontains 'CivilPro.Frontend.Assets.BatchAnnotation.xaml'){throw 'Missing Batch Annotation embedded icon.'}
    foreach ($icon in @('BindXref.png','BindXref_16.png','Solid-Export_Icon.png','Solid-Export_Icon_16.png','DwgPdfExport.png','DwgPdfExport_16.png','ContactInfo.png','ContactInfo_16.png','MergePipeNetworks.xaml','MergePressureNetworks.xaml','MergeAlignments.xaml','SplitPressureNetworks.xaml','ConnectStructure.xaml','CtbCreator.xaml','ManholeAlign.xaml','AnnotationAssist.xaml','DesignReviewAssistant.xaml','SmartQuantityTakeoff.xaml')) {
        if ($resources -notcontains ('CivilPro.Frontend.Assets.' + $icon)) { throw ('Missing embedded icon: ' + $icon) }
    }
    foreach ($notice in @('LICENSE.txt','ORIGIN.txt')) {
        if ($resources -notcontains ('CivilPro.ThirdParty.AcadCtb.' + $notice)) { throw ('Missing embedded third-party notice: ' + $notice) }
    }
    'Verified version ' + $assembly.GetName().Version + ': ' + $registered.Count + ' manifest/CommandClass/CommandMethod registrations, ExtensionApplication and required embedded resources. Metadata only; no Autodesk execution.'
    $registered
}
finally { [AppDomain]::CurrentDomain.remove_ReflectionOnlyAssemblyResolve($resolver) }




