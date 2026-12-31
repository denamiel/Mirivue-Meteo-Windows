using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
namespace MeteoWindows;
public sealed record Place(string Name,string Ascii,string Country,string Region,double Latitude,double Longitude,int? Altitude,string Zone,int Population,string? InseeCode=null,string? ParentCommune=null,bool IsLocality=false,string? OnlineLabel=null)
{
    public string Label {
        get {
            if(OnlineLabel is not null)return OnlineLabel;
            if(InseeCode is not null||IsLocality) {
                int i=Region.LastIndexOf(" (",StringComparison.Ordinal);
                if(i>0&&Region.EndsWith(")",StringComparison.Ordinal)) {
                    string department=Region[..i], code=Region[(i+2)..^1];
                    return IsLocality?$"{Name} ({code}) – {(string.IsNullOrEmpty(ParentCommune)?"":ParentCommune+", ")}{department}, France":$"{Name} ({code}) – {department}, France";
                }
            }
            return $"{Name} ({Country}{(string.IsNullOrEmpty(Region)?"":", "+Region)})";
        }
    }
}
public sealed class Places
{
    readonly List<Place> entries;
    Places(List<Place> entries){this.entries=entries;}
    public int Count=>entries.Count;
    public static Places Read(TextReader reader) {
        var list=new List<Place>();string? line;
        while((line=reader.ReadLine())!=null){
            var v=line.Split('\t');
            if((v.Length!=9&&v.Length!=10&&v.Length!=11)||!double.TryParse(v[4],NumberStyles.Float,CultureInfo.InvariantCulture,out double lat)||!double.TryParse(v[5],NumberStyles.Float,CultureInfo.InvariantCulture,out double lon)||!double.IsFinite(lat)||!double.IsFinite(lon)||Math.Abs(lat)>90||Math.Abs(lon)>180)continue;
            int? alt=int.TryParse(v[6],NumberStyles.Integer,CultureInfo.InvariantCulture,out int a)&&a>=-400&&a<=9000?a:null;
            int.TryParse(v[8],NumberStyles.Integer,CultureInfo.InvariantCulture,out int pop);
            list.Add(new(v[0],v[1],v[2],v[3],lat,lon,alt,v[7],pop,v.Length>=10&&!string.IsNullOrWhiteSpace(v[9])?v[9]:null,v.Length==11?v[10]:null,v.Length==11));
        }
        return new(list);
    }
    public static Places Open(){
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("MeteoWindows.Places")??throw new IOException("Offline place index is missing");
        using var gz=new GZipStream(stream,CompressionMode.Decompress);
        using var reader=new StreamReader(gz,Encoding.UTF8);
        return Read(reader);
    }
    static string Normalize(string s){
        var b=new StringBuilder();bool space=false;
        foreach(char c in s.Normalize(NormalizationForm.FormD)){
            if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)continue;
            if(!char.IsLetterOrDigit(c)){space=b.Length>0;continue;}
            if(space){b.Append(' ');space=false;}b.Append(char.ToLowerInvariant(c));
        }
        return b.ToString();
    }
    public List<Place> Search(string query){
        query=Normalize(query.Trim());if(query.Length<2||query.Length>120)return new();
        var tokens=query.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        int Rank(Place p){
            var n=Normalize(p.Name);var a=Normalize(p.Ascii);
            if(n==query||a==query)return 0;
            if(n.StartsWith(query,StringComparison.Ordinal)||a.StartsWith(query,StringComparison.Ordinal))return 1;
            if(n.Contains(query,StringComparison.Ordinal)||a.Contains(query,StringComparison.Ordinal))return 2;
            if(tokens.Length>1){
                var label=Normalize(p.Label+" "+p.Ascii);
                if(tokens.All(t=>label.Contains(t,StringComparison.Ordinal)))return 3;
            }
            return 4;
        }
        return entries.Select(p=>(Place:p,Rank:Rank(p))).Where(x=>x.Rank<4)
            .OrderBy(x=>x.Rank).ThenBy(x=>x.Place.IsLocality)
            .ThenByDescending(x=>x.Place.Population).ThenBy(x=>x.Place.Name,StringComparer.Ordinal).Take(20).Select(x=>x.Place).ToList();
    }
    public static double Distance(double lat,double lon,double lat2,double lon2){
        double rad=Math.PI/180;
        double a=Math.Pow(Math.Sin((lat2-lat)*rad/2),2)+Math.Cos(lat*rad)*Math.Cos(lat2*rad)*Math.Pow(Math.Sin((lon2-lon)*rad/2),2);
        return 2*6371*Math.Asin(Math.Sqrt(Math.Clamp(a,0,1)));
    }
    public Place? Nearest(double lat,double lon,double maxKm=25) {
        Place? closest=null;
        foreach(var p in entries){
            if(Math.Abs(p.Latitude-lat)>maxKm/110)continue;
            double d=Distance(lat,lon,p.Latitude,p.Longitude);
            if(d<=maxKm){closest=p;maxKm=d;}
        }
        return closest;
    }
}
