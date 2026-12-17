using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
namespace CivilPro.Models
{
    public enum ConnectionNetworkKind { Gravity, Pressure }
    public enum GravityConnectionEnd { NearestOpen, Start, End }
    public sealed class ConnectionNetworkOption
    {
        public ObjectId Id; public string Name; public ConnectionNetworkKind Kind; public int Pipes; public bool ReadOnly;
        public override string ToString()=>"["+Kind+"] "+Name+" — "+Pipes+" pipes"+(ReadOnly?" [reference / read-only]":"");
    }
    public sealed class ConnectionStructureOption
    {
        public ObjectId Id, NetworkId; public string Name, NetworkName; public bool ReadOnly;
        public override string ToString()=>Name+" — "+NetworkName+(ReadOnly?" [reference / read-only]":"");
    }
    public sealed class ConnectionPipeOption
    {
        public ObjectId Id; public string Name; public bool StartOpen,EndOpen,ReadOnly;
        public override string ToString()=>Name+" | Start: "+(StartOpen?"open":"occupied")+" | End: "+(EndOpen?"open":"occupied")+(ReadOnly?" [reference / read-only]":"");
    }
    public sealed class StructureConnectionCatalog
    {
        public List<ConnectionNetworkOption> Networks=new List<ConnectionNetworkOption>();
        public List<ConnectionStructureOption> Structures=new List<ConnectionStructureOption>();
    }
    public sealed class StructureConnectionResult
    {
        public int Selected,Connected,AlreadyConnected; public string Network,Structure;
        public TimeSpan Elapsed; public bool DrawingModified=>Connected>0;
    }
}
