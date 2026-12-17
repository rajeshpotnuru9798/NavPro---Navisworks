using System;
namespace CivilPro.ManholeAlign
{
    public static class ManholeAlignPlanner
    {
        public const double VerificationTolerance=0.000001;
        public static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        public static ManholeProposal Plan(ManholeSnapshot source,double? level,double tolerance)
        {
            if(!Finite(tolerance)||tolerance<0)throw new ArgumentException("Mismatch tolerance must be finite and nonnegative, in drawing units.");
            if(source==null)throw new ArgumentNullException(nameof(source));
            if(!string.IsNullOrEmpty(source.Restriction))return new ManholeProposal(source,level,source.Restriction);
            if(!Finite(source.X)||!Finite(source.Y)||!Finite(source.Rim)||!Finite(source.Sump)||!Finite(source.MinimumRim))return new ManholeProposal(source,level,"Invalid structure coordinates/levels");
            if(!level.HasValue)return new ManholeProposal(source,null,"Outside surface / no elevation");
            if(!Finite(level.Value))return new ManholeProposal(source,level,"Invalid surface elevation");
            if(Math.Abs(level.Value-source.Rim)<=tolerance)return new ManholeProposal(source,level,"Within tolerance");
            if(level.Value<=source.Sump+VerificationTolerance)return new ManholeProposal(source,level,"Blocked: rim at/below sump");
            if(level.Value<source.MinimumRim-VerificationTolerance)return new ManholeProposal(source,level,"Blocked: insufficient pipe/rim clearance");
            return new ManholeProposal(source,level,level.Value>source.Rim?"Raise":"Lower");
        }
    }
}
