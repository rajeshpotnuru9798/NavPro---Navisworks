# Review assets only. Does not modify production Assets, ribbon, build scripts or installed bundles.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase,System.Drawing
$out=$PSScriptRoot
$navy='#123E66';$cyan='#18BADD';$green='#20D1A3';$amber='#FFB328';$white='#EAF8FF';$purple='#A500A4'
function S($path,$fill='none',$stroke='none',$width=1.8){@{path=$path;fill=$fill;stroke=$stroke;width=$width}}
$items=@(
 @{key='ContactInfo';name='Contact Info';panel='Help';meaning='Support card + information badge';shapes=@((S 'M3,5 H27 V27 H3 Z' $navy),(S 'M6,9 H17 V11 H6 Z M6,15 H13 V17 H6 Z M6,21 H12 V23 H6 Z' $white),(S 'M17,17 A7,7 0 1 1 17,17.1 Z' $cyan),(S 'M24,21 V27 M24,18 V19' 'none' $navy 2.4))},
 @{key='SearchSetCreater';name='SetCreator';panel='Search Sets';meaning='Organized model layers + add';shapes=@((S 'M3,9 L14,3 25,9 14,15 Z' $cyan $navy 1),(S 'M3,9 V15 L14,21 V15 Z' $navy),(S 'M14,15 L25,9 V15 L14,21 Z' '#158DA9'),(S 'M3,19 L14,25 22,21 V26 L14,30 3,24 Z' $cyan),(S 'M24,16 V28 M18,22 H30' 'none' $green 3))},
 @{key='ClashMatrix';name='Clash Matrix';panel='Clash Matrix';meaning='Discipline grid + conflict cell';shapes=@((S 'M3,3 H29 V29 H3 Z' $navy),(S 'M7,7 H14 V14 H7 Z M18,18 H25 V25 H18 Z' $cyan),(S 'M18,7 H25 V14 H18 Z M7,18 H14 V25 H7 Z' $green),(S 'M18,19 L28,29 M28,19 L18,29' 'none' $amber 3))},
 @{key='ClashRenamer';name='Renamer';panel='Clash Review';meaning='Name tag + editing pencil';shapes=@((S 'M3,7 H19 L28,16 17,28 H3 Z' $cyan $navy 1.3),(S 'M7,11 H13 M7,16 H17 M7,21 H12' 'none' $white 1.8),(S 'M17,24 L26,10 30,13 21,27 16,30 Z' $amber $navy 1),(S 'M26,10 L28,7 32,10 30,13 Z' $green))},
 @{key='ClashTolerance';name='Tolerance Updater';panel='Clash Review';meaning='Two boundaries + adjustable gap';shapes=@((S 'M3,4 H8 V28 H3 Z' $navy),(S 'M24,4 H29 V28 H24 Z' $cyan),(S 'M10,16 H22 M10,16 L14,12 M10,16 L14,20 M22,16 L18,12 M22,16 L18,20' 'none' $amber 2),(S 'M9,26 H23 M13,24 V28 M19,24 V28' 'none' $green 1.7))},
 @{key='ClashApprover';name='Status Updater';panel='Clash Review';meaning='Review checklist + approval';shapes=@((S 'M3,3 H24 V29 H3 Z' $navy),(S 'M6,7 H9 V10 H6 Z M6,14 H9 V17 H6 Z M6,21 H9 V24 H6 Z' $cyan),(S 'M12,8 H20 M12,15 H19' 'none' $white 2),(S 'M15,23 L20,28 30,16' 'none' $green 4))},
 @{key='ClashStatusImport';name='Import Clash Status';panel='Clash Review';meaning='Report sheet + incoming arrow';shapes=@((S 'M4,2 H20 L27,9 V29 H4 Z' $navy),(S 'M20,2 V9 H27' 'none' $cyan 2),(S 'M8,8 H15 M8,13 H19 M8,18 H15 M8,23 H13' 'none' $white 1.8),(S 'M30,22 H18 M23,17 L18,22 23,27' 'none' $green 3))},
 @{key='ClashRefreshModels';name='Refresh Models';panel='Clash Review';meaning='Federated model + reload loop';shapes=@((S 'M8,12 L16,8 24,12 16,17 Z' $cyan),(S 'M8,12 V21 L16,26 V17 Z' $navy),(S 'M16,17 L24,12 V21 L16,26 Z' '#158DA9'),(S 'M3,16 C1,6 15,0 24,6 M20,2 L25,6 20,9' 'none' $green 2.5),(S 'M29,16 C31,26 19,32 9,27 M13,30 L8,27 13,24' 'none' $amber 2.5))},
 @{key='ClashColorizer';name='Colorizer';panel='Clash Review';meaning='Discipline colors + paint brush';shapes=@((S 'M3,4 H13 V14 H3 Z' $cyan $navy 1),(S 'M17,4 H27 V14 H17 Z' $green $navy 1),(S 'M3,18 H13 V28 H3 Z' $purple $navy 1),(S 'M16,26 L25,12 29,15 21,29 Z' $amber $navy 1),(S 'M16,26 C10,26 18,33 21,29 Z' $navy))},
 @{key='SmartClashGrouper';name='Smart Clash Grouper';panel='Clash Review';meaning='Related clash nodes in one group';shapes=@((S 'M2,8 V3 H12 M20,3 H30 V12 M30,22 V29 H20 M12,29 H2 V20' 'none' $navy 2),(S 'M8,9 L22,10 16,23 Z' 'none' $cyan 2),(S 'M4,9 A4,4 0 1 1 4,9.1 Z M18,10 A4,4 0 1 1 18,10.1 Z' $cyan),(S 'M12,23 A4,4 0 1 1 12,23.1 Z' $amber),(S 'M24,18 L26,21 30,16' 'none' $green 2))},
 @{key='ChainageClashLocator';name='Chainage-Based Clash Locator';panel='Smart Review';meaning='Alignment station ticks + location';shapes=@((S 'M4,29 C3,21 20,23 17,15 S24,7 28,3' 'none' $navy 5),(S 'M4,29 C3,21 20,23 17,15 S24,7 28,3' 'none' $cyan 2),(S 'M2,24 L9,27 M10,20 L14,26 M15,13 L21,15' 'none' $green 1.7),(S 'M6,9 C6,1 18,1 18,9 C18,13 12,18 12,18 C12,18 6,13 6,9 Z' $amber $navy 1),(S 'M10,8 A2,2 0 1 1 10,8.1 Z' $white))},
 @{key='AiClashDescription';name='AI Clash Description Assistant';panel='Smart Review';meaning='Editable description + drafting spark';shapes=@((S 'M3,4 H24 V24 H12 L5,29 V24 H3 Z' $navy),(S 'M7,9 H18 M7,14 H20 M7,19 H14' 'none' $white 1.8),(S 'M24,1 L26,7 32,9 26,11 24,17 22,11 16,9 22,7 Z' $cyan),(S 'M25,21 L27,25 31,27 27,28 25,32 23,28 19,27 23,25 Z' $amber))},
 @{key='UtilitySeparationChecker';name='Utility Separation Checker';panel='Smart Review';meaning='Separated utilities + gap dimension';shapes=@((S 'M2,3 H30 V9 H2 Z' $cyan $navy 1),(S 'M2,23 H30 V29 H2 Z' $green $navy 1),(S 'M16,11 V21 M12,14 L16,10 20,14 M12,18 L16,22 20,18' 'none' $amber 2),(S 'M5,3 V9 M26,23 V29' 'none' $white 1.5))},
 @{key='MaintenanceClearanceReview';name='Access and Maintenance Clearance Review';panel='Smart Review';meaning='Equipment + protected service envelope';shapes=@((S 'M3,3 H29 V29 H3 Z' 'none' $cyan 1.8),(S 'M9,11 H23 V26 H9 Z' $navy),(S 'M12,14 H20 M12,18 H20' 'none' $white 1.6),(S 'M16,3 V9 M12,6 L16,10 20,6' 'none' $amber 2),(S 'M19,25 L23,29 31,19' 'none' $green 3))},
 @{key='CoordinationChangeLog';name='Coordination Change Log';panel='Smart Review';meaning='Revision timeline + recorded changes';shapes=@((S 'M8,3 V29' 'none' $navy 2.5),(S 'M4,6 A4,4 0 1 1 4,6.1 Z M4,25 A4,4 0 1 1 4,25.1 Z' $cyan),(S 'M4,16 A4,4 0 1 1 4,16.1 Z' $amber),(S 'M15,4 H29 V11 H15 Z M15,22 H29 V29 H15 Z' $navy),(S 'M15,14 H29 V19 H15 Z' $green),(S 'M18,7 H26 M18,25 H26' 'none' $white 1.5))},
 @{key='VerticalClearanceChecker';name='Vertical Clearance Checker';panel='Smart Review';meaning='Surface to pipe crown: vertical only';shapes=@((S 'M2,8 L8,5 16,8 24,4 30,7' 'none' $green 2.7),(S 'M4,26 A12,5 0 1 1 28,26 A12,5 0 1 1 4,26 Z' $cyan $navy 1.5),(S 'M16,10 V20 M12,14 L16,10 20,14 M12,16 L16,20 20,16' 'none' $amber 2),(S 'M7,26 H25' 'none' $white 1.3))},
 @{key='ClashDashboard';name='Clash Dashboard';panel='Export';meaning='Clash register + reporting charts';shapes=@((S 'M2,3 H30 V25 H2 Z' $navy),(S 'M5,6 H27 V21 H5 Z' $white),(S 'M7,15 H11 V20 H7 Z' $cyan),(S 'M13,11 H17 V20 H13 Z' $green),(S 'M19,8 H23 V20 H19 Z' $amber),(S 'M13,25 V29 H8 V31 H24 V29 H19 V25 Z' $navy))},
 @{key='SmartReviewMenu';name='Smart Review dropdown';panel='Menu header';meaning='Review model + inspection lens';shapes=@((S 'M3,7 L13,2 23,7 13,13 Z' $cyan),(S 'M3,7 V19 L13,25 V13 Z' $navy),(S 'M13,13 L23,7 V19 L13,25 Z' '#158DA9'),(S 'M16,21 A6,6 0 1 1 16,21.1 Z' $white $green 2),(S 'M26,26 L31,31' 'none' $amber 3),(S 'M20,20 L22,23 26,18' 'none' $navy 1.6))}
)
function Brush($value){if($value -eq 'none'){return $null};[Windows.Media.BrushConverter]::new().ConvertFromString($value)}
function Render($item,$size,$file){
 $visual=[Windows.Media.DrawingVisual]::new();$dc=$visual.RenderOpen();$dc.PushTransform([Windows.Media.ScaleTransform]::new($size/32.0,$size/32.0))
 foreach($shape in $item.shapes){$pen=$null;if($shape.stroke -ne 'none'){$pen=[Windows.Media.Pen]::new((Brush $shape.stroke),$shape.width);$pen.StartLineCap=$pen.EndLineCap=[Windows.Media.PenLineCap]::Round;$pen.LineJoin=[Windows.Media.PenLineJoin]::Round};$dc.DrawGeometry((Brush $shape.fill),$pen,[Windows.Media.Geometry]::Parse($shape.path))}
 $dc.Pop();$dc.Close();$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($visual);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$stream=[IO.File]::Create($file);try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
New-Item -ItemType Directory -Path (Join-Path $out 'Proposed') -Force | Out-Null
foreach($item in $items){
 foreach($size in 16,32,128){Render $item $size (Join-Path $out "Proposed/$($item.key)-$size.png")}
 $paths=foreach($shape in $item.shapes){'<path d="'+$shape.path+'" fill="'+$shape.fill+'" stroke="'+$shape.stroke+'" stroke-width="'+$shape.width+'" stroke-linecap="round" stroke-linejoin="round"/>'}
 [IO.File]::WriteAllText((Join-Path $out "Proposed/$($item.key).svg"),'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32">'+($paths -join '')+'</svg>')
}
$canvas=[Drawing.Bitmap]::new(1680,1630);$g=[Drawing.Graphics]::FromImage($canvas);$g.SmoothingMode='AntiAlias';$g.TextRenderingHint='AntiAliasGridFit';$g.Clear([Drawing.ColorTranslator]::FromHtml('#F5F6FA'))
$fonts=@{};foreach($entry in @(@('title',28,'Bold'),@('subtitle',12,'Regular'),@('name',12,'Bold'),@('detail',10,'Regular'),@('tiny',9,'Regular'))){$fonts[$entry[0]]=[Drawing.Font]::new('Segoe UI',[single]$entry[1],[Drawing.FontStyle]$entry[2])}
function Text($value,$font,$color,$x,$y,$w=1500,$h=50){$b=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($color));try{$g.DrawString($value,$fonts[$font],$b,[Drawing.RectangleF]::new($x,$y,$w,$h))}finally{$b.Dispose()}}
$header=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#123E66'));$g.FillRectangle($header,0,0,1680,140);$header.Dispose()
Text 'NAVPRO  /  ICON DESIGN REVIEW' 'title' '#FFFFFF' 34 22
Text 'CivilPro-inspired engineering graphics  |  17 tools + Smart Review menu  |  PROPOSAL ONLY' 'subtitle' '#C7EDF7' 37 79
Text 'Each card: enlarged symbol + actual 32 px and 16 px ribbon samples on light and dark backgrounds.' 'detail' '#516174' 35 153
for($i=0;$i -lt $items.Count;$i++){
 $item=$items[$i];$x=30+($i%3)*550;$y=190+[math]::Floor($i/3)*224
 $g.FillRectangle([Drawing.Brushes]::White,$x,$y,530,208);$border=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#DEE4EC'));$g.DrawRectangle($border,$x,$y,530,208);$border.Dispose()
 $large=[Drawing.Image]::FromFile((Join-Path $out "Proposed/$($item.key)-128.png"));$g.DrawImage($large,$x+17,$y+27,88,88);$large.Dispose()
 Text $item.name 'name' '#123E66' ($x+120) ($y+19) 393 48
 Text $item.panel 'tiny' '#8A0089' ($x+121) ($y+68) 385 23
 Text $item.meaning 'detail' '#526175' ($x+121) ($y+95) 385 43
 $g.FillRectangle([Drawing.Brushes]::White,$x+121,$y+145,160,45);$dark=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#303945'));$g.FillRectangle($dark,$x+301,$y+145,207,45);$dark.Dispose()
 foreach($offset in 0,180){foreach($sz in 32,16){$icon=[Drawing.Image]::FromFile((Join-Path $out "Proposed/$($item.key)-$sz.png"));$g.DrawImageUnscaled($icon,($x+130+$offset+$(if($sz -eq 16){52}else{0})),($y+151+$(if($sz -eq 16){8}else{0})));$icon.Dispose()}}
 Text ('{0:D2}' -f ($i+1)) 'tiny' '#748194' ($x+20) ($y+168) 70 22
}
Text 'Transparent vector masters. Separate 16/32 px PNG samples. Production icons, ribbon and installed bundles are unchanged.' 'detail' '#516174' 35 1560
$canvas.Save((Join-Path $out 'NavPro-Icon-Review.png'),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$canvas.Dispose();foreach($f in $fonts.Values){$f.Dispose()}
$items | ForEach-Object{[pscustomobject]@{Key=$_.key;Tool=$_.name;Panel=$_.panel;Meaning=$_.meaning}} | ConvertTo-Json | Set-Content (Join-Path $out 'proposals.json')
Write-Output "Created 18 review icons, vector masters, native-size samples and preview sheet in $out. No production assets changed."
