using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using CivilPro.PlotStyles;
using CivilPro.ThirdParty.AcadCtb;

internal static class Program
{
    private static int count;
    private static void Check(bool condition,string name){if(!condition)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    private static void Reject(Action action,string name){bool threw=false;try{action();}catch{threw=true;}Check(threw,name);}
    private static LayerPlotInfo Layer(string name,int? aci,int weight,bool plot=true,bool xref=false)=>new LayerPlotInfo{Name=name,Aci=aci,LineweightHundredths=weight,Plottable=plot,Xref=xref,Linetype="Continuous"};
    private static CtbLayerCatalog Catalog(params LayerPlotInfo[] layers){var c=new CtbLayerCatalog{DrawingName="Test.dwg",UsesCtb=true};c.Layers.AddRange(layers);return c;}
    private static List<CtbStyle> Styles()=>Enumerable.Range(1,255).Select(i=>new CtbStyle{Aci=i}).ToList();
    private static string StyleBlock(string body,int zeroBased)=>Regex.Match(body,@"(?m)^ "+zeroBased+@"\{\n(?<body>[\s\S]*?)^ \}").Groups["body"].Value;
    private static int Main(string[] args)
    {
        try
        {
            var input=Catalog(Layer("A",1,25),Layer("B",1,25),Layer("C",2,50));
            var plan=CtbStandardPlanner.Build(input,CtbOutputColor.Object,true,true);
            Check(plan.Rows.Count==255 && plan.Rows[0].Aci==1 && plan.Rows[254].Aci==255,"Complete 1–255 preview");
            Check(plan.Rows[0].Lineweight=="0.25 mm"&&plan.Rows[0].LayerCount==2,"Consistent shared-colour weights derive exactly");
            Check(plan.Rows[2].LayerCount==0&&plan.Rows[2].Lineweight==CtbStandardRules.ObjectWeight,"Unused entries remain object defaults");
            var conflict=CtbStandardPlanner.Build(Catalog(Layer("A",1,25),Layer("B",1,50)),CtbOutputColor.Object,true,true);
            Check(conflict.Rows[0].Lineweight==CtbStandardRules.ObjectWeight&&conflict.Rows[0].Note.Contains("CONFLICT")&&conflict.Warnings.Any(w=>w.Contains("ACI 1")),"Conflict explicitly flagged; no largest-weight guess");
            Check(CtbStandardPlanner.Build(input,CtbOutputColor.Black,false,true).Rows.All(r=>r.Lineweight==CtbStandardRules.ObjectWeight&&r.OutputColor=="Black"),"Preserve object weights and black mode");
            var filtered=CtbStandardPlanner.Build(Catalog(Layer("A",1,25),Layer("NoPlot",1,50,false),Layer("Xref",1,80,true,true)),CtbOutputColor.Object,true,false);
            Check(filtered.Rows[0].Lineweight=="0.25 mm"&&filtered.Rows[0].LayerCount==1,"Nonplot/XREF filter affects derivation only");
            Check(CtbStandardPlanner.Build(Catalog(Layer("A",1,25),Layer("RGB",null,50)),CtbOutputColor.Black,true,true).Warnings.Any(w=>w.Contains("TrueColor")),"TrueColor exclusion prominently reported");
            Reject(()=>CtbStandardPlanner.Build(Catalog(Layer("RGB",null,25)),CtbOutputColor.Object,true,true),"All-TrueColor input rejected");
            Reject(()=>CtbStandardPlanner.Build(Catalog(),CtbOutputColor.Object,true,true),"Empty layer input rejected");
            input.UsesCtb=false;Check(CtbStandardPlanner.Build(input,CtbOutputColor.Object,true,true).Warnings.Any(w=>w.Contains("STB")),"STB drawing warning; no conversion");
            Check(CtbStandardPlanner.Build(Catalog(Layer("Default",1,-3)),CtbOutputColor.Object,true,true).Rows[0].Lineweight==CtbStandardRules.ObjectWeight,"Default layer weight remains object");
            Check(CtbStandardPlanner.Build(Catalog(Layer("Zero",1,0)),CtbOutputColor.Object,true,true).Rows[0].Lineweight=="0.00 mm","Explicit zero layer weight retained in preview");
            Check(CtbStandardRules.ParseWeight("0.25 mm")==25&&CtbStandardRules.ParseWeight("Use object")==null,"UI lineweight parsing");
            Reject(()=>CtbStandardRules.ParseWeight("0.26 mm"),"Unlisted custom input rejected");
            var styles=Styles();styles[0].OutputColor=CtbOutputColor.Black;styles[0].LineweightHundredths=25;styles[1].OutputColor=CtbOutputColor.Grayscale;styles[1].Screening=60;styles[2].LineweightHundredths=0;
            byte[] bytes=AcadCtbCodec.Encode(styles);string body=AcadCtbCodec.DecodeAndValidate(bytes);
            Check(Encoding.ASCII.GetString(bytes,0,48)==AcadCtbCodec.Header&&bytes.Length==60+BitConverter.ToInt32(bytes,56),"Native CTB signature/length framing");
            Check(Regex.Matches(body,@"(?m)^  [a-z_]+=").Count>3000&&Regex.Matches(body,@"(?m)^ [0-9]+\{").Count==255,"255 serialized style records");
            string black=StyleBlock(body,0),gray=StyleBlock(body,1),zero=StyleBlock(body,2);
            Check(black.Contains("color=-1040187392\n")&&black.Contains("mode_color=-1040187392\n"),"Black uses signed 0xC2000000 RGB value");
            Check(black.Contains("lineweight=8\n")&&body.Contains(" 8=0.25\n"),"Plot lineweight uses table index, not millimetres");
            Check(gray.Contains("color=-1\n")&&gray.Contains("color_policy=3\n")&&gray.Contains("screen=60\n"),"Grayscale/dithering/screening bits");
            Check(zero.Contains("lineweight=27\n")&&body.Contains(" 27=0.00\n"),"Explicit 0.00mm not confused with Use object index zero");
            Check(StyleBlock(body,3).Contains("lineweight=0\n")&&StyleBlock(body,3).Contains("linetype=31\n"),"Object lineweight/linetype defaults preserved");
            Check(body.EndsWith("\n\0",StringComparison.Ordinal),"Trailing NUL included in inflated size");
            var culture=CultureInfo.CurrentCulture;
            try{CultureInfo.CurrentCulture=new CultureInfo("fr-FR");Check(AcadCtbCodec.BuildBody(styles)==body,"Culture-invariant decimal points");}finally{CultureInfo.CurrentCulture=culture;}
            try{var custom=(CultureInfo)CultureInfo.InvariantCulture.Clone();custom.NumberFormat.NegativeSign="\u2212";CultureInfo.CurrentCulture=custom;Check(AcadCtbCodec.BuildBody(styles)==body,"Culture-invariant negative colour encoding");}finally{CultureInfo.CurrentCulture=culture;}
            var corrupt=(byte[])bytes.Clone();corrupt[48]^=1;Reject(()=>AcadCtbCodec.DecodeAndValidate(corrupt),"Corrupt outer checksum rejected");
            var bad=Styles();bad[0].Screening=101;Reject(()=>AcadCtbCodec.Encode(bad),"Invalid screening rejected");
            bad=Styles();bad[0].Aci=2;Reject(()=>AcadCtbCodec.Encode(bad),"Duplicate/missing ACI rejected");
            Reject(()=>AcadCtbCodec.Encode(styles.Take(254).ToList()),"Incomplete table rejected");
            string folder=Path.GetFullPath(args.Length>0?args[0]:"Tests/Artifacts/CtbCreator");Directory.CreateDirectory(folder);
            string output=Path.Combine(folder,"automatic-"+Guid.NewGuid().ToString("N")+".ctb");
            CtbFileService.Create(output,styles,CancellationToken.None,null);Check(File.Exists(output)&&AcadCtbCodec.DecodeAndValidate(File.ReadAllBytes(output))==body,"Actual CTB write/read/verification");
            byte[] original=File.ReadAllBytes(output);Reject(()=>CtbFileService.Create(output,Styles(),CancellationToken.None,null),"Existing CTB cannot be overwritten");
            Check(File.ReadAllBytes(output).SequenceEqual(original),"Existing CTB byte-for-byte unchanged");
            string cancelled=Path.Combine(folder,"cancelled-"+Guid.NewGuid().ToString("N")+".ctb");
            using(var cts=new CancellationTokenSource()){Reject(()=>CtbFileService.Create(cancelled,styles,cts.Token,(s,n)=>{if(n==3)cts.Cancel();}),"Cancellation before publish");}
            Check(!File.Exists(cancelled)&&!Directory.GetFiles(folder,".civilpro-ctb-*.tmp").Any(),"Cancelled write leaves no target/temp");
            string collision=Path.Combine(folder,"race-"+Guid.NewGuid().ToString("N")+".ctb");
            Reject(()=>CtbFileService.Create(collision,styles,CancellationToken.None,(s,n)=>{if(n==4)File.WriteAllBytes(collision,new byte[]{1,2,3});}),"Publish-time collision rejected atomically");
            Check(File.ReadAllBytes(collision).SequenceEqual(new byte[]{1,2,3}),"Racing file is not overwritten");
            Reject(()=>CtbFileService.Create(Path.Combine(folder,"invalid.stb"),styles,CancellationToken.None,null),"STB extension rejected");
            string stock=@"C:\Program Files\Autodesk\AutoCAD 2024\PLNT3D\UserDataCache\Plotters\Plot Styles\PID.ctb";
            if(File.Exists(stock))Check(AcadCtbCodec.DecodeAndValidate(File.ReadAllBytes(stock)).Contains("aci_table_available=TRUE"),"Reader/checksums verified against installed Autodesk CTB (read-only)");
            Console.WriteLine(count+" CTB tests passed. Generated file: "+output+". No Civil 3D editor or plot execution.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
