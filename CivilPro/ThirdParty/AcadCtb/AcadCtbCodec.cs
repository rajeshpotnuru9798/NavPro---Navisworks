// Limited C# adaptation of ezdxf v1.4.3 addons/acadctb.py (MIT).
// Copyright (c) 2010-2023 Manfred Moitzi. See LICENSE.txt and ORIGIN.txt.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CivilPro.PlotStyles;

namespace CivilPro.ThirdParty.AcadCtb
{
    public static class AcadCtbCodec
    {
        public const string Header = "PIAFILEVERSION_2.0,CTBVER1,compress\r\npmzlibcodec";
        private static readonly int[] DefaultWeights = {0,5,9,10,13,15,18,20,25,30,35,40,45,50,53,60,65,70,80,90,100,106,120,140,158,200,211};
        public static string BuildBody(IList<CtbStyle> styles)
        {
            if (styles == null || styles.Count != 255 || !styles.Select(s => s.Aci).OrderBy(a => a).SequenceEqual(Enumerable.Range(1,255))) throw new ArgumentException("Exactly one entry for each ACI 1–255 is required.");
            foreach (var style in styles) CtbStandardRules.Validate(style);
            var weights = DefaultWeights.ToList();
            var text = new StringBuilder("description=\"CivilPro CTB Creator - reviewed layer standard\naci_table_available=TRUE\nscale_factor=1.0\napply_factor=FALSE\ncustom_lineweight_display_units=0\naci_table{\n");
            for (int i=0;i<255;i++) text.Append(" ").Append(i).Append("=\"Color_").Append(i+1).Append('\n');
            text.Append("}\nplot_style{\n");
            foreach (var style in styles.OrderBy(s=>s.Aci))
            {
                int weight = 0;
                if (style.LineweightHundredths.HasValue)
                {
                    // Entry zero means Use object. Explicit 0.00mm requires a different index.
                    weight = weights.FindIndex(1,w=>w==style.LineweightHundredths.Value);
                    if (weight < 0) { weight=weights.Count; weights.Add(style.LineweightHundredths.Value); }
                }
                text.Append(' ').Append(style.Aci-1).Append("{\n  name=\"Color_").Append(style.Aci).Append("\n  localized_name=\"Color_").Append(style.Aci).Append("\n  description=\"\n");
                // Object color=-1; explicit black uses 0xC2000000 (signed Int32 RGB encoding).
                int color = style.OutputColor == CtbOutputColor.Black ? unchecked((int)0xC2000000) : -1;
                text.Append("  color=").Append(color.ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (color != -1) text.Append("  mode_color=").Append(color.ToString(CultureInfo.InvariantCulture)).Append('\n');
                int policy=(style.Dithering?1:0)|(style.OutputColor==CtbOutputColor.Grayscale?2:0);
                text.Append("  color_policy=").Append(policy).Append("\n  physical_pen_number=0\n  virtual_pen_number=0\n  screen=").Append(style.Screening)
                    .Append("\n  linepattern_size=0.5\n  linetype=31\n  adaptive_linetype=TRUE\n  lineweight=").Append(weight).Append("\n  fill_style=73\n  end_style=4\n  join_style=5\n }\n");
            }
            text.Append("}\ncustom_lineweight_table{\n");
            for(int i=0;i<weights.Count;i++) text.Append(' ').Append(i).Append('=').Append((weights[i]/100.0).ToString("0.00",CultureInfo.InvariantCulture)).Append('\n');
            return text.Append("}\n\0").ToString();
        }
        public static byte[] Encode(IList<CtbStyle> styles) => EncodeBody(BuildBody(styles));
        private static byte[] EncodeBody(string text)
        {
            byte[] raw=Encoding.ASCII.GetBytes(text), compressed;
            using(var memory=new MemoryStream())
            {
                memory.WriteByte(0x78); memory.WriteByte(0x9c); // RFC1950, DEFLATE, 32K window.
                using(var deflate=new DeflateStream(memory,CompressionLevel.Optimal,true)) deflate.Write(raw,0,raw.Length);
                uint checksum=Adler32(raw,0,raw.Length);
                for(int shift=24;shift>=0;shift-=8) memory.WriteByte((byte)(checksum>>shift));
                compressed=memory.ToArray();
            }
            using(var output=new MemoryStream()) using(var binary=new BinaryWriter(output,Encoding.ASCII,true))
            {
                binary.Write(Encoding.ASCII.GetBytes(Header));
                // Native Autodesk CTB: outer checksum covers COMPRESSED zlib bytes, not raw body.
                binary.Write(Adler32(compressed,0,compressed.Length)); binary.Write(raw.Length); binary.Write(compressed.Length); binary.Write(compressed); binary.Flush(); return output.ToArray();
            }
        }
        public static string DecodeAndValidate(byte[] bytes)
        {
            if(bytes==null || bytes.Length<66 || Encoding.ASCII.GetString(bytes,0,48)!=Header) throw new InvalidDataException("Invalid CTB signature.");
            int rawLength=BitConverter.ToInt32(bytes,52), zippedLength=BitConverter.ToInt32(bytes,56);
            if(rawLength<1 || rawLength>4*1024*1024 || zippedLength!=bytes.Length-60 || zippedLength<6) throw new InvalidDataException("Invalid CTB sizes.");
            if(BitConverter.ToUInt32(bytes,48)!=Adler32(bytes,60,zippedLength)) throw new InvalidDataException("CTB outer checksum mismatch.");
            int cmf=bytes[60],flg=bytes[61];
            if((cmf&15)!=8 || (cmf>>4)>7 || ((cmf<<8)+flg)%31!=0 || (flg&32)!=0) throw new InvalidDataException("Invalid zlib framing.");
            byte[] raw;
            using(var input=new MemoryStream(bytes,62,zippedLength-6)) using(var deflate=new DeflateStream(input,CompressionMode.Decompress)) using(var output=new MemoryStream())
            {
                var buffer=new byte[4096]; int n;
                while((n=deflate.Read(buffer,0,buffer.Length))>0) { if(output.Length+n>rawLength) throw new InvalidDataException("CTB expands beyond declared size."); output.Write(buffer,0,n); }
                raw=output.ToArray();
            }
            uint trailer=0; for(int i=bytes.Length-4;i<bytes.Length;i++) trailer=(trailer<<8)|bytes[i];
            if(raw.Length!=rawLength || trailer!=Adler32(raw,0,raw.Length) || raw[raw.Length-1]!=0) throw new InvalidDataException("CTB payload checksum, length or terminator mismatch.");
            return Encoding.ASCII.GetString(raw);
        }
        public static uint Adler32(byte[] data,int start,int count)
        {
            uint a=1,b=0; for(int i=start;i<start+count;i++) { a=(a+data[i])%65521; b=(b+a)%65521; } return (b<<16)|a;
        }
    }
}
