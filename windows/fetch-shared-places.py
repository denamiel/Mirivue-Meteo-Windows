"""Materialize the exact, immutable Windows/KDE common offline catalogue."""
import argparse, collections, gzip, hashlib, io, pathlib, urllib.request

PIN = "c015412eac734507e6363677f1c3df45fe4bf0c7"
SHA256 = "350a1f5bae71a849ecabbdaee7358ba2b0d4478071ccd0a84b3165795a2991f4"
BASE = f"https://raw.githubusercontent.com/denamiel/Meteo-KDE/{PIN}/location-data/world"
p = argparse.ArgumentParser()
p.add_argument("--output", type=pathlib.Path, default=pathlib.Path("windows/src/Assets/places.tsv.gz"))
p.add_argument("--local-parts", type=pathlib.Path, help="Local copy of the exact snapshot for offline qualification")
args = p.parse_args()
chunks = []
for i in range(10):
    name = f"places.tsv.gz.part-{i:02}"
    if args.local_parts:
        chunk = (args.local_parts/name).read_bytes()
    else:
        with urllib.request.urlopen(urllib.request.Request(f"{BASE}/{name}", headers={"User-Agent":"Mirivue-Meteo-build/1.0"}), timeout=60) as response:
            chunk = response.read(700001)
    if len(chunk) != (700000 if i < 9 else 603576):
        raise ValueError(f"Taille inattendue: {name}")
    chunks.append(chunk)
data = b"".join(chunks)
if hashlib.sha256(data).hexdigest() != SHA256:
    raise ValueError("Empreinte du catalogue commun invalide")
with gzip.GzipFile(fileobj=io.BytesIO(data)) as gz:
    rows = (line.rstrip("\n").split("\t") for line in io.TextIOWrapper(gz, encoding="utf-8"))
    counts = collections.Counter()
    conflans = clotilde = False
    for row in rows:
        counts[len(row)] += 1
        if len(row) == 11:
            conflans |= row[0] == "Conflans" and row[9:] == ["73011", "Albertville"] and row[4:6] == ["45.6669", "6.3978"]
            clotilde |= row[0] == "Sainte-Clotilde" and row[9:] == ["97411", "Saint-Denis"]
    if counts != {9:222646, 10:34969, 11:50663} or not conflans or not clotilde:
        raise ValueError("Catalogue incomplet")
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_bytes(data)
print(f"CATALOGUE_WINDOWS_KDE_IDENTIQUE {sum(counts.values())} lieux SHA256={SHA256}")
