using System;
using System.Collections.Generic;
using CivilPro.BatchAnnotation;
namespace CivilPro.LabelOverlap
{
    public static class LabelOffsetSettings
    {
        public static void Validate(bool exact,double x,double y,double radius)
        {
            if(double.IsNaN(x)||double.IsInfinity(x)||double.IsNaN(y)||double.IsInfinity(y))throw new ArgumentException("X and Y offsets must be finite drawing-unit values.");
            if(exact&&x==0&&y==0)throw new ArgumentException("For exact placement, enter a nonzero X or Y offset.");
            if(!exact&&(double.IsNaN(radius)||double.IsInfinity(radius)||radius<=0))throw new ArgumentException("Automatic mode requires a positive finite search radius.");
        }
        public static IEnumerable<Tuple<double,double>> Candidates(bool exact,double x,double y,double radius)
        {
            Validate(exact,x,y,radius);
            if(exact){yield return Tuple.Create(x,y);yield break;}
            foreach(var candidate in LabelCollisionPlanner.Offsets(radius))yield return candidate;
        }
    }
}
