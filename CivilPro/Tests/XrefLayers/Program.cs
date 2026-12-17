using System;
using CivilPro.Models;
internal static class Program
{
    private static int count;
    private static void Check(bool value,string message) { if(!value)throw new Exception(message);count++;Console.WriteLine("PASS "+message); }
    private static int Main()
    {
        try
        {
            foreach(bool off in new[]{false,true}) foreach(bool frozen in new[]{false,true})
            {
                var source=new XrefLayerState{IsOff=off,IsFrozen=frozen};
                var keep=XrefLayerPolicy.Desired(XrefLayerMode.KeepLayersIntact,source);
                var reset=XrefLayerPolicy.Desired(XrefLayerMode.ResetAllLayers,source);
                Check(keep.IsOff==off && keep.IsFrozen==frozen,"source on/off and freeze retained: "+off+"/"+frozen);
                Check(!reset.IsOff && !reset.IsFrozen,"reset always turns on and thaws: "+off+"/"+frozen);
                Check(source.IsOff==off && source.IsFrozen==frozen,"source snapshot is unchanged");
            }
            Check(XrefLayerPolicy.MatchesBoundName("Site|Walls","Site$0$Walls"),"normal bind naming");
            Check(XrefLayerPolicy.MatchesBoundName("Site|Walls","SITE$12$WALLS"),"repeat bind numbering and case");
            Check(XrefLayerPolicy.MatchesBoundName("Site|Utilities|Pipe","Site$2$Utilities$10$Pipe"),"nested bind naming");
            Check(XrefLayerPolicy.MatchesBoundName("Site.A|Pipe[1]","Site.A$3$Pipe[1]"),"literal regex characters");
            Check(XrefLayerPolicy.MatchesBoundName("Site|Pipe$0$A","Site$4$Pipe$0$A"),"literal numbered substring in source layer");
            Check(!XrefLayerPolicy.MatchesBoundName("Site|Pipe","Site2$0$Pipe"),"unrelated XREF excluded");
            Check(!XrefLayerPolicy.MatchesBoundName("Site|Pipe","Site$0$PipeExtra"),"partial layer-name match excluded");
            Check(!XrefLayerPolicy.MatchesBoundName("Site|Pipe","Site|Pipe"),"unbound dependent name excluded");
            Check(!XrefLayerPolicy.MatchesBoundName("Site|Pipe","Site$x$Pipe"),"non-numeric bind marker excluded");
            Check(!XrefLayerPolicy.MatchesBoundName(null,"Pipe"),"null name excluded");
            bool rejected=false;try{XrefLayerPolicy.Desired((XrefLayerMode)99,new XrefLayerState());}catch(ArgumentOutOfRangeException){rejected=true;}
            Check(rejected,"unknown mode rejected");
            Console.WriteLine(count+" XREF layer policy checks passed. Native Bind/rollback not exercised.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
