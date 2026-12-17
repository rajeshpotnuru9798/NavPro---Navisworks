using System;
using System.Collections.Generic;
using System.Linq;
using CivilPro.LabelOverlap;
internal static class Program
{
    private static int count;
    private static void Check(bool condition,string name){if(!condition)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
    private static void Reject(Action action,string name){try{action();}catch(InvalidOperationException){Check(true,name);return;}catch(ArgumentException){Check(true,name);return;}throw new Exception(name);}
    private static int Main()
    {
        try
        {
            var pipeOnly=new HashSet<string>{"pipe-1"};
            Check(LabelMoveScope.Includes(pipeOnly,"pipe-label-1","pipe-1"),"Pipe alone permits its own label");
            Check(!LabelMoveScope.Includes(pipeOnly,"structure-label-1","structure-1"),"Pipe selection does not move adjacent structure label");
            Check(!LabelMoveScope.Includes(pipeOnly,"pipe-label-2","pipe-2"),"Pipe selection does not expand to another pipe in same network");
            var structureOnly=new HashSet<string>{"structure-1"};
            Check(LabelMoveScope.Includes(structureOnly,"structure-label-1","structure-1"),"Structure alone permits its own label");
            Check(!LabelMoveScope.Includes(structureOnly,"pipe-label-1","pipe-1"),"Structure selection does not move connected pipe labels");
            var labelOnly=new HashSet<string>{"pipe-label-1"};
            Check(LabelMoveScope.Includes(labelOnly,"pipe-label-1","pipe-1"),"Directly selected label permitted");
            Check(!LabelMoveScope.Includes(labelOnly,"pipe-label-1b","pipe-1"),"Direct label selection does not expand to sibling labels on same source");
            var mixed=new HashSet<string>{"pipe-1","structure-1"};
            Check(LabelMoveScope.Includes(mixed,"pipe-label-1","pipe-1")&&LabelMoveScope.Includes(mixed,"structure-label-1","structure-1"),"Mixed selection permits both selected sources");
            Check(!LabelMoveScope.Includes(mixed,"other-label","other-source"),"Mixed selection still excludes other items");
            Check(!LabelMoveScope.Includes(new HashSet<string>(),"a","b"),"Empty selection never means whole drawing");
            Check(!LabelMoveScope.Includes<string>(null,"a","b"),"Missing selection never means whole drawing");
            var catalog=new[]{new OverlapElement{Key="p1",Category="Pipe Networks",LabelCount=2},new OverlapElement{Key="p2",Category="Pipe Networks",LabelCount=1},new OverlapElement{Key="s1",Category="Structures",LabelCount=3}};
            Check(OverlapCategories.CheckedEntries("Pipe Networks",new[]{"p1"},catalog).Count==1,"Checked pipe catalog entry excludes unchecked pipes");
            Check(OverlapCategories.CheckedEntries("Structures",new[]{"s1"},catalog)[0].Key=="s1","Structures independently selectable in dialog");
            Reject(()=>OverlapCategories.CheckedEntries("Pipe Networks",new[]{"s1"},catalog),"Cross-category keys rejected");
            Reject(()=>OverlapCategories.CheckedEntries("Pipe Networks",new string[0],catalog),"Empty dialog selection cannot move whole category");
            Reject(()=>OverlapCategories.CheckedEntries("Pipe Networks",new[]{"missing"},catalog),"Stale catalog keys rejected");
            Reject(()=>OverlapCategories.CheckedEntries("Pipe Networks",new[]{"p1","p1"},catalog),"Duplicate catalog keys rejected");
            Reject(()=>OverlapCategories.CheckedEntries("Invented",new[]{"p1"},catalog),"Unknown category rejected");
            var exact=LabelOffsetSettings.Candidates(true,5,-2,25).ToList();
            Check(exact.Count==1&&exact[0].Item1==5&&exact[0].Item2==-2,"Exact mode preserves signed X/Y without automatic alternatives");
            Check(LabelOffsetSettings.Candidates(true,0,-2,0).Single().Item1==0,"One-axis exact offset allowed; search radius ignored");
            Check(LabelOffsetSettings.Candidates(false,0,0,25).Count()==48,"Automatic mode retains bounded search");
            Reject(()=>LabelOffsetSettings.Validate(true,0,0,25),"Exact zero displacement rejected");
            Reject(()=>LabelOffsetSettings.Validate(true,double.NaN,2,25),"NaN offset rejected");
            Reject(()=>LabelOffsetSettings.Validate(true,2,double.PositiveInfinity,25),"Infinite offset rejected");
            Reject(()=>LabelOffsetSettings.Validate(false,0,0,0),"Automatic zero radius rejected");
            Check(LabelOffsetSettings.Candidates(false,99,-99,25).SequenceEqual(LabelOffsetSettings.Candidates(false,0,0,25)),"Inactive manual fields cannot affect automatic placements");
            Console.WriteLine(count+" selection/category/offset tests passed. Detached policy only; native label operations untested.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
