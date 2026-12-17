using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;

namespace CivilPro.ManholeAlign
{
    public sealed class ManholePreviewGraphics:IDisposable
    {
        private readonly List<Autodesk.AutoCAD.DatabaseServices.Entity> owned=new List<Autodesk.AutoCAD.DatabaseServices.Entity>();
        private readonly IntegerCollection viewports=new IntegerCollection();
        private void Add(Autodesk.AutoCAD.DatabaseServices.Entity entity,short color)
        {
            entity.ColorIndex=color;
            try{if(!TransientManager.CurrentTransientManager.AddTransient(entity,TransientDrawingMode.DirectShortTerm,128,viewports))throw new InvalidOperationException("Temporary preview graphics could not be displayed.");owned.Add(entity);}
            catch{entity.Dispose();throw;}
        }
        public void Show(IEnumerable<ManholeProposal> rows,double height)
        {
            foreach(var row in rows)
            {
                var s=row.Snapshot;short color=(short)(row.Difference>0?3:30);var point=new Point3d(s.X,s.Y,row.GradingLevel.Value);
                Add(new Circle(point,Vector3d.ZAxis,height*1.5),color);
                Add(new Line(new Point3d(s.X,s.Y,s.Rim),point),color);
                string label=(row.Number??"").Replace('\r',' ').Replace('\n',' ')+string.Format(System.Globalization.CultureInfo.CurrentCulture," | {0:F4} -> {1:F4} ({2:+0.0000;-0.0000;0.0000})",s.Rim,row.GradingLevel.Value,row.Difference);
                Add(new DBText{TextString=label,Height=height,Position=new Point3d(s.X+height*2,s.Y+height*2,point.Z)},color);
            }
        }
        public void Dispose()
        {
            foreach(var entity in owned){try{TransientManager.CurrentTransientManager.EraseTransient(entity,viewports);}catch{}finally{entity.Dispose();}}
            owned.Clear();
        }
    }
}
