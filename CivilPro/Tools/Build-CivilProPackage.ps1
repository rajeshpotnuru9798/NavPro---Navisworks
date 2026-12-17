param([string]$Civil3DInstallDir = 'C:\Program Files\Autodesk\AutoCAD 2024', [switch]$SkipTests)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    dotnet build CivilPro.sln -c Release "-p:Civil3DInstallDir=$Civil3DInstallDir"
    if ($LASTEXITCODE -ne 0) { throw 'Release build failed; package not updated.' }
    if (-not $SkipTests) {
        dotnet build Tests/LengthCalculator/CivilPro.LengthCalculator.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Length Calculator test build failed; package not updated.' }
        & './Tests/LengthCalculator/bin/Release/net48/CivilPro.LengthCalculator.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Length Calculator checks failed; package not updated.' }
        dotnet build Tests/NwcExport/CivilPro.NwcExport.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'NWC test build failed; package not updated.' }
        & './Tests/NwcExport/bin/Release/net48/CivilPro.NwcExport.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'NWC checks failed; package not updated.' }
        dotnet build Tests/Workflows/CivilPro.Workflows.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Workflow test build failed; package not updated.' }
        & './Tests/Workflows/bin/Release/net48/CivilPro.Workflows.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Workflow checks failed; package not updated.' }
        dotnet build Tests/PressureGenerator/CivilPro.PressureGenerator.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Pressure Generator test build failed; package not updated.' }
        & './Tests/PressureGenerator/bin/Release/net48/CivilPro.PressureGenerator.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Pressure Generator checks failed; package not updated.' }
        dotnet build Tests/Revizto/CivilPro.Revizto.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Revizto test build failed; package not updated.' }
        & './Tests/Revizto/bin/Release/net48/CivilPro.Revizto.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Revizto checks failed; package not updated.' }
        dotnet build Tests/XrefLayers/CivilPro.XrefLayers.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'XREF layer policy build failed; package not updated.' }
        & './Tests/XrefLayers/bin/Release/net48/CivilPro.XrefLayers.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'XREF layer policy checks failed; package not updated.' }
        dotnet build Tests/LabelOverlapper/CivilPro.LabelOverlapper.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Label Overlapper scope test build failed; package not updated.' }
        & './Tests/LabelOverlapper/bin/Release/net48/CivilPro.LabelOverlapper.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Label Overlapper scope tests failed; package not updated.' }
        dotnet build Tests/CtbCreator/CivilPro.CtbCreator.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'CTB test build failed; package not updated.' }
        & './Tests/CtbCreator/bin/Release/net48/CivilPro.CtbCreator.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'CTB tests failed; package not updated.' }
        dotnet build Tests/ManholeAlign/CivilPro.ManholeAlign.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Manhole Align test build failed; package not updated.' }
        & './Tests/ManholeAlign/bin/Release/net48/CivilPro.ManholeAlign.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Manhole Align tests failed; package not updated.' }
        dotnet build Tests/NetworkInsights/CivilPro.NetworkInsights.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Network Insights test build failed; package not updated.' }
        & './Tests/NetworkInsights/bin/Release/net48/CivilPro.NetworkInsights.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Network Insights tests failed; package not updated.' }
        dotnet build Tests/AnnotationAssist/CivilPro.AnnotationAssist.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Annotation Assist test build failed; package not updated.' }
        & './Tests/AnnotationAssist/bin/Release/net48/CivilPro.AnnotationAssist.Tests.exe' 'Tests/Artifacts/AnnotationAssist'
        if ($LASTEXITCODE -ne 0) { throw 'Annotation Assist checks failed; package not updated.' }
        dotnet build Tests/BatchAnnotation/CivilPro.BatchAnnotation.Tests.csproj -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Batch Annotation test build failed; package not updated.' }
        & './Tests/BatchAnnotation/bin/Release/net48/CivilPro.BatchAnnotation.Tests.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Batch Annotation checks failed; package not updated.' }
    }
    $bundle = Join-Path $projectRoot 'dist\CivilPro.bundle'
    $windows = Join-Path $bundle 'Contents\Windows'
    $assets = Join-Path $windows 'Assets'
    New-Item -ItemType Directory -Force -Path $assets | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectRoot 'bin\Release\net48\CivilPro.dll') -Destination $windows -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'PackageContents.xml') -Destination $bundle -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination $bundle -Force
    $docs = Join-Path $bundle 'Docs'
    New-Item -ItemType Directory -Force -Path $docs | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Smart-Renamer-and-Parts-Swapper.md') -Destination $docs -Force
    $samplePath=Join-Path $bundle 'Samples\NetworkImport'
    New-Item -ItemType Directory -Force -Path $samplePath | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Samples\NetworkImport\CivilPro-Network-Import-Test.xlsx') -Destination $samplePath -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\NWC-Export.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Pressure-Pipe-Generator.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Revizto-Clash-Locator.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Jacobs-Branding.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Network-Insights.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Annotation-Assist.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Batch-Annotation.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Label-Overlapper.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Smart-DWG-Export.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Bind-Xref-Layers.md') -Destination $docs -Force
    Copy-Item -LiteralPath (Join-Path $projectRoot 'Docs\Workflow-Tools-2.8.md') -Destination $docs -Force
    Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Frontend\Assets') -File | Copy-Item -Destination $assets -Force
    $zip = Join-Path $projectRoot 'CivilPro.bundle.zip'
    $notices = Join-Path $bundle 'ThirdParty\AcadCtb'
    New-Item -ItemType Directory -Force -Path $notices | Out-Null
    Copy-Item -LiteralPath (Join-Path $projectRoot 'ThirdParty\AcadCtb\LICENSE.txt'),(Join-Path $projectRoot 'ThirdParty\AcadCtb\ORIGIN.txt') -Destination $notices -Force
    Compress-Archive -LiteralPath $bundle -DestinationPath $zip -Force
    Get-Item -LiteralPath $zip
}
finally { Pop-Location }





