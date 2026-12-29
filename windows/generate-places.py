"""Generate an offline world + official French communes index for the packaged app."""
import argparse, collections, csv, gzip, hashlib, io, math, pathlib, re, unicodedata, urllib.request, zipfile
parser=argparse.ArgumentParser()
parser.add_argument("--cities",type=pathlib.Path)
parser.add_argument("--localities-dir",type=pathlib.Path,help="Directory of GeoNames country ZIP archives for offline build tests")
parser.add_argument("--communes",type=pathlib.Path,default=pathlib.Path("windows/data/communes-fr.tsv.gz"))
parser.add_argument("--output",type=pathlib.Path,default=pathlib.Path("windows/src/Assets/places.tsv.gz"))
args=parser.parse_args()
if args.cities:
    raw=args.cities.read_bytes()
else:
    req=urllib.request.Request("https://download.geonames.org/export/dump/cities500.zip",headers={"User-Agent":"Mirivue-Meteo-build/0.1.6 (+https://github.com/denamiel/Mirivue-Meteo-Windows)"})
    with urllib.request.urlopen(req,timeout=60) as response:
        raw=response.read(25_000_001)
if len(raw)>25_000_000: raise ValueError("GeoNames archive too large")
print("GeoNames cities500 SHA256:",hashlib.sha256(raw).hexdigest())
communes_raw=args.communes.read_bytes()
expected="1e2ec6c4854796c1f8786a93ae27aeea2922309a791a539755b06e65830f968f"
if hashlib.sha256(communes_raw).hexdigest()!=expected: raise ValueError("French commune index fingerprint mismatch")
with gzip.GzipFile(fileobj=io.BytesIO(communes_raw)) as file:
    communes=[tuple(line.rstrip("\n").split("\t")) for line in io.TextIOWrapper(file,encoding="utf-8")]
if len(communes)!=34969 or any(len(row)!=10 for row in communes) or len({row[9] for row in communes})!=len(communes):
    raise ValueError("French commune index incomplete")
covered={row[2] for row in communes}
if covered!={"FR","GP","MQ","GF","RE","YT"}: raise ValueError("Unexpected coverage")
with zipfile.ZipFile(io.BytesIO(raw)) as z:
    entry=z.getinfo("cities500.txt")
    if entry.file_size>90_000_000: raise ValueError("GeoNames data too large")
    rows=[]
    for row in csv.reader(io.TextIOWrapper(z.open(entry),encoding="utf-8"),delimiter="\t",quoting=csv.QUOTE_NONE):
        if len(row)!=19 or row[6]!="P" or not row[1] or not row[8] or not row[17] or row[8] in covered: continue
        lat,lon=float(row[4]),float(row[5])
        if not (-90<=lat<=90 and -180<=lon<=180): continue
        alt=row[15] or row[16]
        if alt and not -400<=int(alt)<=9000: alt=""
        name=row[1][:120];ascii_name=row[2][:120]; country=row[8];admin=row[10][:24];zone=row[17][:100]
        rows.append((name,ascii_name,country,admin,f"{lat:.4f}",f"{lon:.4f}",alt,zone,row[14] or "0"))
if not 100000<len(rows)<500000: raise ValueError("Unexpected city count")
print(f"Official French communes: {len(communes)}; GeoNames international: {len(rows)}")
rows.extend(communes)

# GeoNames country dumps include hamlets, neighbourhoods and other inhabited places
# omitted from cities500. Attach only verified administrative codes; never guess a commune.
def norm(value):
    return "".join(c for c in unicodedata.normalize("NFKD",value).casefold() if c.isalnum())
def dept(row): return row[3].rsplit(" (",1)[1][:-1]
official={row[9]:row for row in communes}
regions={dept(row):row[3] for row in communes}
dom={"GP":"971","MQ":"972","GF":"973","RE":"974","YT":"976"}
by_name=collections.defaultdict(list)
for row in communes: by_name[(row[2],dept(row),norm(row[0]))].append(row)
seen=set()
localities=[]
for country in sorted(covered):
    archive=f"{country}.zip"
    if args.localities_dir:
        country_raw=(args.localities_dir/archive).read_bytes()
    else:
        req=urllib.request.Request(f"https://download.geonames.org/export/dump/{archive}",headers={"User-Agent":"Mirivue-Meteo-build/0.1.6 (+https://github.com/denamiel/Mirivue-Meteo-Windows)"})
        with urllib.request.urlopen(req,timeout=60) as response:
            country_raw=response.read(25_000_001)
    if len(country_raw)>25_000_000: raise ValueError(f"{archive} too large")
    print(f"{archive} SHA256: {hashlib.sha256(country_raw).hexdigest()}")
    with zipfile.ZipFile(io.BytesIO(country_raw)) as z:
        entry=z.getinfo(f"{country}.txt")
        if entry.file_size>125_000_000: raise ValueError(f"{archive} data too large")
        for r in csv.reader(io.TextIOWrapper(z.open(entry),encoding="utf-8"),delimiter="\t",quoting=csv.QUOTE_NONE):
            if len(r)!=19 or r[6]!="P" or r[7] not in {"PPL","PPLX","PPLL"} or r[8]!=country or not r[1] or not r[17]: continue
            parent=official.get(r[13])
            if parent and parent[2]!=country: parent=None
            d=dept(parent) if parent else dom.get(country,r[11])
            if d not in regions: continue
            name,ascii_name=r[1][:120],r[2][:120]
            if parent and norm(name)==norm(parent[0]): continue
            lat,lon=float(r[4]),float(r[5])
            if not (-90<=lat<=90 and -180<=lon<=180): continue
            if any(math.hypot((lat-float(o[4]))*111,(lon-float(o[5]))*111*math.cos(math.radians(lat)))<10 for o in by_name[(country,d,norm(name))]): continue
            # Collapse exact nearby GeoNames duplicates without dropping distinct homonyms.
            key=(country,d,norm(name),round(lat,3),round(lon,3))
            if key in seen: continue
            seen.add(key)
            alt=r[15] or r[16]
            if alt and not -400<=int(alt)<=9000: alt=""
            locality=(name,ascii_name,country,regions[d],f"{lat:.4f}",f"{lon:.4f}",alt,parent[7] if parent else r[17],r[14] or "0",parent[9] if parent else "",parent[0] if parent else "")
            localities.append(locality)
if len(localities)<10000 or not any(r[0]=="Sainte-Clotilde" and r[2]=="RE" and r[9]=="97411" and r[10]=="Saint-Denis" for r in localities):
    raise ValueError("Missing inhabited places, including Sainte-Clotilde")
print(f"GeoNames French localities: {len(localities)}")
rows.extend(localities)
args.output.parent.mkdir(parents=True,exist_ok=True)
with args.output.open("wb") as target, gzip.GzipFile(filename="",mode="wb",fileobj=target,mtime=0) as compressed:
    compressed.write(("\n".join("\t".join(x) for x in rows)+"\n").encode())
print(f"Total places: {len(rows)}, compressed bytes: {args.output.stat().st_size}")
