using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
namespace MeteoWindows;

// Explicit, non-commercial searches only. Source: Open-Meteo Geocoding / GeoNames CC BY 4.0.
public sealed class GeocodingClient : IDisposable
{
    readonly HttpClient http;
    readonly SemaphoreSlim gate=new(1,1);
    readonly Dictionary<(string,string),(DateTimeOffset At,IReadOnlyList<Place> Rows)> cache=new();
    DateTimeOffset lastRequest=DateTimeOffset.MinValue, cooldownUntil=DateTimeOffset.MinValue;
    public GeocodingClient(HttpMessageHandler? handler=null){
        http=handler is null?new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}):new HttpClient(handler);
        http.Timeout=TimeSpan.FromSeconds(12);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mirivue-Meteo/0.1.7 (+https://github.com/denamiel/Mirivue-Meteo)");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }
    public static string Query(string text)=>System.Text.RegularExpressions.Regex.Replace(text.Trim(),@"\s+"," ");
    public async Task<IReadOnlyList<Place>> SearchAsync(string text,string language,CancellationToken cancel){
        string query=Query(text);
        if(query.Length<2||query.Length>100)throw new ArgumentException("Query length");
        language=language=="fr"?"fr":"en";
        await gate.WaitAsync(cancel).ConfigureAwait(false);
        try{
            var key=(query.ToUpperInvariant(),language);
            var now=DateTimeOffset.UtcNow;
            foreach(var expired in cache.Where(e=>now-e.Value.At>=TimeSpan.FromDays(1)).Select(e=>e.Key).ToArray())cache.Remove(expired);
            if(cache.TryGetValue(key,out var found))return found.Rows;
            if(now<cooldownUntil)throw new HttpRequestException("Geocoding temporarily limited",null,HttpStatusCode.TooManyRequests);
            var delay=lastRequest.AddSeconds(1)-now;
            if(delay>TimeSpan.Zero)await Task.Delay(delay,cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            lastRequest=DateTimeOffset.UtcNow;
            var url="https://geocoding-api.open-meteo.com/v1/search?name="+Uri.EscapeDataString(query)+"&count=100&language="+language;
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            using var response=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timeout.Token).ConfigureAwait(false);
            if(response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.Forbidden){
                var after=response.Headers.RetryAfter;
                now=DateTimeOffset.UtcNow;
                var floor=now.AddMinutes(response.StatusCode==HttpStatusCode.Forbidden?60:1);
                var retry=after?.Date??(after?.Delta is TimeSpan d?now+d:floor);
                cooldownUntil=retry>floor?retry:floor;
            }
            response.EnsureSuccessStatusCode();
            const int limit=1024*1024;
            if(response.Content.Headers.ContentLength>limit)throw new InvalidDataException("Geocoding response too large");
            using var input=await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var buffer=new MemoryStream();
            byte[] chunk=new byte[8192];
            int len;
            while((len=await input.ReadAsync(chunk.AsMemory(),timeout.Token).ConfigureAwait(false))!=0){
                if(buffer.Length+len>limit)throw new InvalidDataException("Geocoding response too large");
                buffer.Write(chunk,0,len);
            }
            cancel.ThrowIfCancellationRequested();
            var rows=Parse(buffer.ToArray());
            if(cache.Count>=32&&!cache.ContainsKey(key))cache.Remove(cache.Keys.First());
            cache[key]=(DateTimeOffset.UtcNow,rows);
            return rows;
        }finally{gate.Release();}
    }
    static string Safe(JsonElement p,string key,int max){
        if(!p.TryGetProperty(key,out var v)||v.ValueKind!=JsonValueKind.String)return "";
        string s=new string((v.GetString()??"").Where(c=>!char.IsControl(c)&&c!='<'&&c!='>').ToArray()).Trim();
        return s.Length<=max?s:s[..max];
    }
    static bool Number(JsonElement p,string key,out double n){
        n=0;return p.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out n)&&double.IsFinite(n);
    }
    public static IReadOnlyList<Place> Parse(byte[] data){
        using var doc=JsonDocument.Parse(data,new JsonDocumentOptions{MaxDepth=20});
        var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||root.TryGetProperty("error",out var error)&&error.ValueKind!=JsonValueKind.False)
            throw new InvalidDataException("Invalid geocoding response");
        if(!root.TryGetProperty("results",out var entries))return Array.Empty<Place>();
        if(entries.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Invalid geocoding results");
        var rows=new List<Place>();
        foreach(var p in entries.EnumerateArray().Take(100)){
            if(p.ValueKind!=JsonValueKind.Object||!Number(p,"latitude",out var lat)||!Number(p,"longitude",out var lon)||Math.Abs(lat)>90||Math.Abs(lon)>180)continue;
            var name=Safe(p,"name",80);
            if(name.Length==0)continue;
            var country=Safe(p,"country",100);var code=Safe(p,"country_code",2);
            if(country.Length==0)country=code;
            var parent=Safe(p,"admin4",100);var area=Safe(p,"admin2",100);var region=Safe(p,"admin1",100);
            var label=string.Join(" · ",new[]{name,parent,area,region,country}.Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase));
            var zone=Safe(p,"timezone",100);
            if(!System.Text.RegularExpressions.Regex.IsMatch(zone,@"^[A-Za-z0-9_+/-]+$"))zone="";
            if(zone.Length>0){try{_=TimeZoneInfo.FindSystemTimeZoneById(zone);}catch(TimeZoneNotFoundException){zone="";}catch(InvalidTimeZoneException){zone="";}}
            int? altitude=Number(p,"elevation",out var a)&&a>=-400&&a<=9000?(int)Math.Floor(a+0.5):null;
            rows.Add(new(name,name,code,region,lat,lon,altitude,zone,0,OnlineLabel:label));
        }
        return rows.AsReadOnly();
    }
    public void Dispose(){http.Dispose();gate.Dispose();}
}
