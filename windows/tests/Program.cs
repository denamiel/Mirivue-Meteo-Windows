using MeteoWindows;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
static void Check(bool truth,string tag){if(!truth)throw new Exception(tag);Console.WriteLine("OK "+tag);}
L.Apply("fr");
var now=new DateTimeOffset(2026,12,28,18,0,0,TimeSpan.Zero);
var zone=TimeZoneInfo.CreateCustomTimeZone("CET",TimeSpan.FromHours(1),"CET","CET");
var model=WeatherData.Parse(WeatherData.Fixture(now),now,zone);
Check(model.Daily.Count==6&&model.Hourly.Count==6,"six jours / heures");
Check(model.Condition=="Nuageux"&&model.Temperature==8,"conditions et temperature");
Check(model.Wind.HasValue&&Math.Abs(model.Wind.Value-3.24)<.001&&model.Direction=="O-SO","vent en km/h et direction");
Check(model.Daily[0].Partial&&model.Daily[0].High>=model.Daily[0].Low,"extrema partiels");
Check(WeatherData.DayLabel(new DateTime(2026,12,28))=="lun."&&WeatherData.Number(8.7,1)=="8,7"&&WeatherData.Degrees(8.7,0)=="9°","français et décimales");
Check(WeatherData.Daylight(new DateTime(2026,12,28),45.68)==522,"durée du jour Albertville");
Check(WeatherData.Daylight(new DateTime(2026,6,21),89)==1440&&WeatherData.Daylight(new DateTime(2026,12,21),89)==0,"jour et nuit polaires");
var paris=TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
string Sun(int month,int day,string lat="45,68",string lon="6,39")=>WeatherData.DaylightWithTimes(new DateTime(2026,month,day),lat,lon,paris);
Check(Sun(12,29)=="8 h 43 (de 08:15 à 16:58)","horaires Albertville, parité KDE hiver");
Check(Sun(6,21)=="15 h 43 (de 05:44 à 21:27)","horaires été");
Check(Sun(3,29)=="12 h 35 (de 07:22 à 19:57)"&&Sun(10,25)=="10 h 31 (de 07:03 à 17:34)","changements d’heure");
Check(Sun(12,29,"45.68","-8.61")=="8 h 43 (de 09:15 à 17:58)","longitude ouest");
Check(WeatherData.DaylightWithTimes(new DateTime(2026,12,29),"45.68","6.39",TimeZoneInfo.Utc)=="8 h 43 (de 07:15 à 15:58)","heure UTC");
Check(Sun(12,29,"90")=="0 h 00 (nuit polaire)"&&Sun(6,21,"90")=="24 h 00 (jour polaire)","pas d’horaires fictifs aux pôles");
Check(Sun(12,29,"0","180").Contains("J−1")&&Sun(12,29,"bad")=="—"&&Sun(12,29,"45.68","bad")=="8 h 43","date locale décalée et coordonnées invalides");
Check(WeatherData.Coordinates("45,68","6.39",340)=="lat=45.6800&lon=6.3900&altitude=340","coordonnées");
try{WeatherData.Coordinates("45&lon=0","6.39",340);throw new Exception("injection acceptée");}catch(FormatException){Console.WriteLine("OK injection bloquée");}
Check(WeatherData.Retry(null,403,now)==now.AddHours(6)&&WeatherData.Retry(now.AddHours(4),429,now)==now.AddHours(4),"temporisation erreurs");
Check(L.Pick("auto","fr-CA")=="fr"&&L.Pick("auto","de-DE")=="en"&&L.Pick("fr","en-US")=="fr"&&L.Pick("en","fr-FR")=="en","langue automatique et choix manuel");
L.Apply("en");var english=WeatherData.Parse(WeatherData.Fixture(now),now,zone);
Check(english.Condition=="Cloudy"&&english.Direction=="W-SW"&&WeatherData.Number(8.7,1)=="8.7"&&WeatherData.DayLabel(new DateTime(2026,12,28))=="Mon","English conditions, wind, numbers and dates");
Check(Sun(12,29)=="8 h 43 (08:15 to 16:58)"&&Sun(6,21,"90")=="24 h 00 (polar day)","English daylight");
L.Apply("fr");
Check(WeatherData.Coordinates("45.68","6.39",null)=="lat=45.6800&lon=6.3900","altitude automatique");
var cityData="Albertville\tAlbertville\tFR\tSavoie (73)\t45.68\t6.39\t\tEurope/Paris\t19000\t73011\nSaint-Denis\tSaint-Denis\tRE\tLa Réunion (974)\t-20.88\t55.45\t\tIndian/Reunion\t150000\t97411\nÉvian\tEvian\tFR\tHaute-Savoie (74)\t46.4\t6.59\t\tEurope/Paris\t9000\t74119";
var catalog=Places.Read(new StringReader(cityData));
Check(catalog.Count==3&&catalog.Search("evian").Single().Name=="Évian"&&catalog.Search("saint-denis").Single().Country=="RE","recherche locale accent et ultramarin");
Check(catalog.Search("Albertville").Single().Label=="Albertville (73) – Savoie, France"&&catalog.Search("Albertville").Single().Altitude==null,"code départemental Savoie, altitude automatique");
Check(catalog.Search("Saint-Denis").Single().Label=="Saint-Denis (974) – La Réunion, France","département ultramarin");
var abroad=Places.Read(new StringReader("Albertville\tAlbertville\tUS\tAL\t34.27\t-86.21\t300\tAmerica/Chicago\t22000"));
Check(abroad.Search("albertville").Single().Label=="Albertville (US, AL)","homonymes internationaux préservés");
Check(catalog.Nearest(45.69,6.40)?.Name=="Albertville"&&catalog.Nearest(0,0)==null&&catalog.Nearest(-20.88,55.45)?.Altitude==null,"proximité et altitude facultative");
if(args.Length==1&&args[0]!="--live-geocoding") {
    using var file=File.OpenRead(args[0]);using var zip=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Decompress);using var reader=new StreamReader(zip);
    var actual=Places.Read(reader);
    var albertville=actual.Search("Albertville");
    Check(actual.Count>200000&&albertville.Count(p=>p.Country=="FR")==1&&albertville.Any(p=>p.InseeCode=="73011"&&p.Label=="Albertville (73) – Savoie, France"&&p.Zone=="Europe/Paris"&&p.Altitude==null&&Math.Abs(p.Latitude-45.6647)<0.00001&&Math.Abs(p.Longitude-6.4100)<0.00001)&&albertville.Any(p=>p.Country=="US"&&p.InseeCode==null),"catalogue final : Albertville Savoie et homonymes US");
    Check(actual.Search("Rochefourchat").Any(p=>p.InseeCode=="26274"&&p.Label.Contains("(26)")),"toutes les communes : Rochefourchat");
    Check(actual.Search("saint-aubin").Where(p=>p.Name=="Saint-Aubin"&&p.InseeCode!=null).Select(p=>p.Region).Distinct().Count()>5,"homonymes départementaux");
    Check(actual.Search("sainte clotilde").Any(p=>p.Country=="RE"&&p.IsLocality&&p.ParentCommune=="Saint-Denis"&&p.Label=="Sainte-Clotilde (974) – Saint-Denis, La Réunion, France"),"quartier Sainte-Clotilde : recherche sans trait d’union");
    Check(actual.Search("sainte clotilde reunion").Any(p=>p.Country=="RE"&&p.IsLocality),"recherche avec territoire");
    Check(actual.Search("Saint-Denis").Any(p=>p.InseeCode=="97411"&&p.Zone=="Indian/Reunion"&&p.Label=="Saint-Denis (974) – La Réunion, France"),"catalogue final : La Réunion");
}

// Geocoding is explicit, bounded, and never modifies a saved location.
const string geoFixture="""{"results":[{"name":"Conflans","admin4":"Albertville","admin2":"Savoie","admin1":"Auvergne-Rhône-Alpes","country":"France","country_code":"FR","latitude":45.6669,"longitude":6.3978,"elevation":337,"timezone":"Europe/Paris"},{"name":"Sainte-Clotilde","admin4":"Saint-Denis","country":"Réunion","country_code":"RE","latitude":-20.90429,"longitude":55.47826,"timezone":"Indian/Reunion"},{"name":"Invalid","latitude":91,"longitude":0},{"name":"<Test>","latitude":0,"longitude":0,"timezone":"../invalid","elevation":10000}]}""";
var geoRows=GeocodingClient.Parse(Encoding.UTF8.GetBytes(geoFixture));
Check(geoRows.Count==3&&geoRows[0].Label=="Conflans · Albertville · Savoie · Auvergne-Rhône-Alpes · France"&&geoRows[0].Altitude==337&&geoRows[0].Zone=="Europe/Paris","geocoding Conflans label/coordinates/altitude");
Check(geoRows[1].Zone=="Indian/Reunion"&&geoRows[1].Altitude==null&&geoRows[2].Name=="Test"&&geoRows[2].Zone==""&&geoRows[2].Altitude==null,"geocoding missing elevation and malformed fields");
Check(GeocodingClient.Parse(Encoding.UTF8.GetBytes("{}")).Count==0,"geocoding no results");
try{GeocodingClient.Parse(Encoding.UTF8.GetBytes("{\"results\":{}}"));throw new Exception("malformed accepted");}catch(InvalidDataException){Console.WriteLine("OK malformed geocoding refused");}
var gh=new GeoMock{Body=geoFixture};
using(var geo=new GeocodingClient(gh)){
    Check(gh.Count==0,"no request before user search");
    var a=await geo.SearchAsync("  Conflans  ", "fr", CancellationToken.None);
    var b=await geo.SearchAsync("conflans", "fr", CancellationToken.None);
    Check(gh.Count==1&&a.Count==b.Count&&gh.Url!.Contains("name=Conflans")&&gh.Url.Contains("language=fr"),"explicit search and cache");
    await geo.SearchAsync("Saint-Denis, Réunion","en",CancellationToken.None);
    Check(gh.Count==2&&gh.Url!.Contains("Saint-Denis%2C%20R%C3%A9union")&&gh.Url.Contains("language=en"),"escaped Unicode and language");
    using var cancelled=new CancellationTokenSource();cancelled.Cancel();
    try{await geo.SearchAsync("Paris","fr",cancelled.Token);throw new Exception("cancellation accepted");}catch(OperationCanceledException){}
    Check(gh.Count==2,"cancelled search sends nothing");
}
var limited=new GeoMock{Status=429};
using(var geo=new GeocodingClient(limited)){
    for(int i=0;i<2;i++){try{await geo.SearchAsync("Berlin","en",CancellationToken.None);throw new Exception("429 accepted");}catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.TooManyRequests){}}
    Check(limited.Count==1,"429 blocks another request");
}
if(args.Contains("--live-geocoding")){
    using var live=new GeocodingClient();
    foreach(var (query,lang,latitude,longitude) in new[]{("Albertville","fr",45.67452,6.39061),("Conflans","fr",45.6669,6.3978),("Sainte-Clotilde","en",-20.90429,55.47826)}){
        var rows=await live.SearchAsync(query,lang,CancellationToken.None);
        Check(rows.Any(x=>Math.Abs(x.Latitude-latitude)<.02&&Math.Abs(x.Longitude-longitude)<.02),"LIVE_GEOCODING_OK "+query);
    }
}

var folder=Path.Combine(Path.GetTempPath(),"MeteoWinTests-"+Guid.NewGuid());Directory.CreateDirectory(folder);
try{
  Check(!Preferences.Load(folder).Configured,"premier démarrage demande un lieu");
  var p=new Preferences{TimeZoneId="Indian/Reunion",Language="en",Latitude="45.68",Longitude="6.39",Altitude=340,ShowDecimals=false};p.Save(folder);Check(Preferences.Load(folder).Key==p.Key&&Preferences.Load(folder).Language=="en"&&Preferences.Load(folder).Zone.Id.Contains("Reunion"),"préférences persistées");
  var handler=new Mock();using(var c=new WeatherClient(folder,handler)){
    var a=await c.Refresh(p,CancellationToken.None);var b=await c.Refresh(p,CancellationToken.None);
    Check(a.Forecast!=null&&b.Forecast!=null&&handler.Count==1,"cache bloque requêtes répétées");
  }
  var t=DateTimeOffset.UtcNow;var path=Path.Combine(folder,"forecast.json");
  var data=JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path))!;
  Storage.Write(path,JsonSerializer.Serialize(data with{Expires=t.AddMinutes(-1),Modified=t.AddMinutes(-20)}));
  var conditional=new Mock{Status=304};
  using(var c=new WeatherClient(folder,conditional)){
    var a=await c.Refresh(p,CancellationToken.None);
    Check(a.Forecast!=null&&conditional.Conditional,"304 et If-Modified-Since");
  }
  data=JsonSerializer.Deserialize<CacheEntry>(File.ReadAllText(path))!;
  Storage.Write(path,JsonSerializer.Serialize(data with{Expires=t.AddMinutes(-1)}));
  var tooMany=new Mock{Status=429};
  using(var c=new WeatherClient(folder,tooMany)){
    var a=await c.Refresh(p,CancellationToken.None);var b=await c.Refresh(p,CancellationToken.None);
    Check(a.Forecast!=null&&a.Message.Contains("Dernières")&&b.Forecast!=null&&tooMany.Count==1,"429 : cache stale et temporisation");
  }
}finally{Directory.Delete(folder,true);}
Console.WriteLine("TOUS LES TESTS RÉUSSIS");
sealed class Mock:HttpMessageHandler{
 public int Count,Status=200;public bool Conditional;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
   Count++;Conditional=req.Headers.IfModifiedSince.HasValue;
   if(req.RequestUri!.Host!="api.met.no"||req.RequestUri.Scheme!="https")throw new Exception("URL inattendue");
   var r=new HttpResponseMessage((HttpStatusCode)Status){Content=new StringContent(Status==200?WeatherData.Fixture(DateTimeOffset.UtcNow):"",Encoding.UTF8,"application/json")};
   r.Content.Headers.Expires=DateTimeOffset.UtcNow.AddHours(1);r.Content.Headers.LastModified=DateTimeOffset.UtcNow.AddMinutes(-10);
   if(Status==429)r.Headers.RetryAfter=new RetryConditionHeaderValue(TimeSpan.FromHours(1));return Task.FromResult(r);
 }
}

sealed class GeoMock:HttpMessageHandler{
 public int Count,Status=200; public string Body="{}",Url="";
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
    Count++;Url=req.RequestUri!.AbsoluteUri;
    if(req.Method!=HttpMethod.Get||req.RequestUri.Host!="geocoding-api.open-meteo.com"||req.RequestUri.Scheme!="https")throw new Exception("Unexpected geocoding endpoint");
    var r=new HttpResponseMessage((HttpStatusCode)Status){Content=new StringContent(Body,Encoding.UTF8,"application/json")};
    if(Status==429)r.Headers.RetryAfter=new RetryConditionHeaderValue(TimeSpan.FromMinutes(2));return Task.FromResult(r);
 }
}
