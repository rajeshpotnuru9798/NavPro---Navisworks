using System;
using CivilPro.Models;
namespace CivilPro.Services
{
    // End selection only. Pressure API chooses its own open port; never fake it
    // by temporarily blocking ports or disconnecting fittings/other structures.
    public static class StructureConnectionPlanner
    {
        public static int GravityEnd(bool startOpen,bool endOpen,double startDistance,double endDistance,GravityConnectionEnd end)
        {
            if(!Enum.IsDefined(typeof(GravityConnectionEnd),end))throw new ArgumentException("Invalid gravity end choice.");
            if(end==GravityConnectionEnd.Start){if(!startOpen)throw new InvalidOperationException("Selected start end is occupied.");return 0;}
            if(end==GravityConnectionEnd.End){if(!endOpen)throw new InvalidOperationException("Selected end is occupied.");return 1;}
            if(!startOpen&&!endOpen)throw new InvalidOperationException("Both pipe ends are occupied; existing connections will not be replaced.");
            if(!startOpen)return 1;if(!endOpen)return 0;
            if(double.IsNaN(startDistance)||double.IsNaN(endDistance)||double.IsInfinity(startDistance)||double.IsInfinity(endDistance)||startDistance<0||endDistance<0)throw new ArgumentException("Invalid endpoint distances.");
            return startDistance<=endDistance?0:1;
        }
    }
}
