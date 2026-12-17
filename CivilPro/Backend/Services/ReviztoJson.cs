using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace CivilPro.Revizto
{
    public static class ReviztoJson
    {
        public static JavaScriptSerializer Serializer() => new JavaScriptSerializer { MaxJsonLength=32*1024*1024,RecursionLimit=64 };
        public static Dictionary<string,object> Parse(string json) => Object(Serializer().DeserializeObject(json));
        public static Dictionary<string,object> Object(object value) => value as Dictionary<string,object> ?? throw new FormatException("Unexpected Revizto JSON object.");
        public static object Get(Dictionary<string,object> obj,string name) { object value;return obj.TryGetValue(name,out value)?value:null; }
        public static string Text(Dictionary<string,object> obj,string name) => Convert.ToString(Get(obj,name),CultureInfo.InvariantCulture)??"";
        public static int Int(Dictionary<string,object> obj,string name) { var value=Get(obj,name);if(value==null)throw new FormatException("Missing integer field: "+name);return Convert.ToInt32(value,CultureInfo.InvariantCulture); }
        public static IEnumerable<Dictionary<string,object>> Rows(Dictionary<string,object> obj,string name)
        {
            var values=Get(obj,name) as IEnumerable;
            if(values==null||values is string)throw new FormatException("Missing array field: "+name);
            foreach(var value in values)yield return Object(value);
        }
        private static ClashSide Side(Dictionary<string,object> obj,string suffix)
        {
            var value=Get(obj,"object"+suffix+"ReviztoId");
            if(value!=null && !(value is string))throw new FormatException("Revizto object IDs must arrive as strings to avoid precision loss.");
            return new ClashSide{Model=Text(obj,"source"+suffix),ObjectId=value==null?"":ClashMatchPolicy.ObjectKey((string)value)};
        }
        public static ReviztoClash Clash(Dictionary<string,object> row,string testUuid)
        {
            var clash=new ReviztoClash{Id=Text(row,"number"),Name=Text(row,"clashName"),TestUuid=testUuid,TestName=Text(row,"testName"),Status=Text(row,"status"),Assignee=Text(row,"issueAssignee"),A=Side(row,"A"),B=Side(row,"B")};
            var coordinates=Get(row,"coordinates");
            if(coordinates!=null)
            {
                var point=Object(coordinates);
                foreach(var key in new[]{"x","y","z"})if(Get(point,key)==null)throw new FormatException("Incomplete clash coordinates.");
                clash.Coordinates=new ClashPoint{X=Convert.ToDouble(Get(point,"x"),CultureInfo.InvariantCulture),Y=Convert.ToDouble(Get(point,"y"),CultureInfo.InvariantCulture),Z=Convert.ToDouble(Get(point,"z"),CultureInfo.InvariantCulture),Source=Text(point,"source")};
                if(!CoordinateAlignment.Finite(clash.Coordinates.X)||!CoordinateAlignment.Finite(clash.Coordinates.Y)||!CoordinateAlignment.Finite(clash.Coordinates.Z))throw new FormatException("Invalid clash coordinates.");
            }
            return clash;
        }
    }
}
