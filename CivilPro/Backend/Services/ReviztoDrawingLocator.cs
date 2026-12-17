using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using CadApplication=Autodesk.AutoCAD.ApplicationServices.Application;
using CadEntity=Autodesk.AutoCAD.DatabaseServices.Entity;

namespace CivilPro.Revizto
{
    internal sealed class ReviztoDrawingLocator : IDisposable
    {
        private Timer highlightTimer;
        private Document highlightedDocument;
        private ObjectId[] highlighted;
        public DrawingIdentity Identity()
        {
            var doc=CadApplication.DocumentManager.MdiActiveDocument;if(doc==null)throw new InvalidOperationException("Open a Civil 3D drawing to locate clashes.");
            var db=doc.Database;double factor=0;
            // UnitsConverter is Autodesk's public conversion API. Unitless drawings
            // require an explicit user scale; never silently infer metres or feet.
            if(db.Insunits!=UnitsValue.Undefined)try{factor=UnitsConverter.GetConversionFactor(UnitsValue.Feet,db.Insunits);}catch{factor=0;}
            return new DrawingIdentity{Name=doc.Name,Fingerprint=db.FingerprintGuid.ToString(),Version=db.VersionGuid.ToString(),Units=db.Insunits.ToString(),FeetToDrawingUnits=factor};
        }
        private Document Require(DrawingIdentity expected)
        {
            var doc=CadApplication.DocumentManager.MdiActiveDocument;var actual=Identity();
            if(actual.Fingerprint!=expected.Fingerprint||actual.Version!=expected.Version)throw new InvalidOperationException("The active drawing/version changed. Review mapping and retry in the intended drawing.");return doc;
        }
        public string Locate(DrawingIdentity expected,string[] handles,ClashPoint point)
        {
            var doc=Require(expected);ClearHighlight();
            using(doc.LockDocument())
            {
                // Navigation is explicitly requested in model space. No geometry
                // is changed or saved; this may switch the current layout tab.
                if(Convert.ToInt16(CadApplication.GetSystemVariable("TILEMODE"),CultureInfo.InvariantCulture)==0)CadApplication.SetSystemVariable("TILEMODE",1);
                var ids=new List<ObjectId>();Extents3d? bounds=null;
                using(var tr=doc.Database.TransactionManager.StartTransaction())
                {
                    if(point!=null)
                    {
                        if(!CoordinateAlignment.Finite(point.X)||!CoordinateAlignment.Finite(point.Y)||!CoordinateAlignment.Finite(point.Z))throw new ArgumentException("Invalid coordinate location.");
                        double radius=Math.Max(1,Math.Min(100,Math.Abs(Identity().FeetToDrawingUnits)*30));
                        var center=new Point3d(point.X,point.Y,point.Z);bounds=new Extents3d(center-new Vector3d(radius,radius,radius),center+new Vector3d(radius,radius,radius));
                    }
                    else
                    {
                        if(handles==null||handles.Length==0)throw new InvalidOperationException("No matching object in this drawing.");
                        foreach(string text in handles.Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            long value;if(!long.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value)||value<=0)throw new ArgumentException("Invalid mapping handle.");
                            ObjectId id;if(!doc.Database.TryGetObjectId(new Handle(value),out id)||id.IsNull||id.IsErased||!id.IsValid)throw new InvalidOperationException("Mapped object no longer exists: "+text);
                            var entity=tr.GetObject(id,OpenMode.ForRead) as CadEntity;
                            if(entity==null)throw new InvalidOperationException("Mapped handle is not an entity: "+text);
                            var owner=tr.GetObject(entity.OwnerId,OpenMode.ForRead) as BlockTableRecord;
                            if(owner==null||!owner.IsLayout||owner.Name!=BlockTableRecord.ModelSpace)throw new InvalidOperationException("Only direct model-space entities can be selected; nested/XREF/paper-space mapping is unsupported.");
                            var ext=entity.GeometricExtents;
                            if(bounds==null)bounds=ext;else{var combined=bounds.Value;combined.AddExtents(ext);bounds=combined;}ids.Add(id);
                        }
                    }
                    if(!bounds.HasValue)throw new InvalidOperationException("The selected objects have no usable extents.");
                    using(var view=doc.Editor.GetCurrentView())
                    {
                        var transform=Matrix3d.PlaneToWorld(view.ViewDirection);transform=Matrix3d.Displacement(view.Target-Point3d.Origin)*transform;transform=Matrix3d.Rotation(-view.ViewTwist,view.ViewDirection,view.Target)*transform;
                        var ext=bounds.Value;ext.TransformBy(transform.Inverse());double aspect=view.Width/Math.Max(view.Height,1e-9);
                        view.CenterPoint=new Point2d((ext.MinPoint.X+ext.MaxPoint.X)/2,(ext.MinPoint.Y+ext.MaxPoint.Y)/2);
                        view.Height=Math.Max(.01,Math.Max(ext.MaxPoint.Y-ext.MinPoint.Y,(ext.MaxPoint.X-ext.MinPoint.X)/Math.Max(aspect,1e-6)))*1.3;view.Width=view.Height*aspect;doc.Editor.SetCurrentView(view);
                    }
                    doc.Editor.SetImpliedSelection(ids.ToArray());
                    foreach(var id in ids)((CadEntity)tr.GetObject(id,OpenMode.ForRead)).Highlight();
                }
                if(ids.Count>0)StartHighlight(doc,ids.ToArray());
                return point!=null?"zoomed to saved clash area; no entity selected":"selected "+ids.Count+" mapped model-space object(s)";
            }
        }
        public string PickMapping(DrawingIdentity expected,string model,string reviztoId)
        {
            var doc=Require(expected);
            var result=doc.Editor.GetEntity(new PromptEntityOptions("\nSelect the local model-space entity for Revizto "+model+" / "+reviztoId+" (Esc to cancel): "));
            if(result.Status!=PromptStatus.OK)return null;Require(expected);
            using(var tr=doc.Database.TransactionManager.StartTransaction())
            {
                var entity=tr.GetObject(result.ObjectId,OpenMode.ForRead) as CadEntity;if(entity==null)throw new InvalidOperationException("Select an entity.");
                var owner=tr.GetObject(entity.OwnerId,OpenMode.ForRead) as BlockTableRecord;
                if(owner==null||owner.Name!=BlockTableRecord.ModelSpace)throw new InvalidOperationException("Select a direct model-space entity, not nested/XREF or paper-space content.");
                return entity.Handle.ToString();
            }
        }
        private void StartHighlight(Document doc,ObjectId[] ids)
        {
            highlightedDocument=doc;highlighted=ids;var until=DateTime.UtcNow.AddSeconds(3);highlightTimer=new Timer{Interval=250};
            highlightTimer.Tick+=(_,__)=>{if(DateTime.UtcNow<until)return;if(CadApplication.DocumentManager.MdiActiveDocument!=doc||!string.IsNullOrEmpty(doc.CommandInProgress))return;ClearHighlight();};highlightTimer.Start();
        }
        public void DrawingClosing(Document doc){if(highlightedDocument!=doc)return;highlightTimer?.Stop();highlightTimer?.Dispose();highlightTimer=null;highlighted=null;highlightedDocument=null;}
        private void ClearHighlight()
        {
            highlightTimer?.Stop();highlightTimer?.Dispose();highlightTimer=null;
            try{if(highlightedDocument!=null&&highlighted!=null)using(highlightedDocument.LockDocument())using(var tr=highlightedDocument.Database.TransactionManager.StartTransaction())foreach(var id in highlighted)if(id.IsValid&&!id.IsErased)(tr.GetObject(id,OpenMode.ForRead) as CadEntity)?.Unhighlight();}catch{/* The document may have closed; no model edits are attempted. */}
            finally{highlightedDocument=null;highlighted=null;}
        }
        public void Dispose()=>ClearHighlight();
    }
}
