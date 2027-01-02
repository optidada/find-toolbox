"""
Run with both test sites started (see docs/development.md). Writes evaluation.json.

Search quality evaluation on the product demo: plain Find (OR / AND, built-in synonyms) vs the Find Toolbox.
Relevant products per query are judged from the product data.

Every search is sent REPEATS times, uncached. Several copies of the index share the searches, so results can vary
between requests. The report gives the lowest - highest result over the repeats.
"""
import json, os, threading, time, urllib.error, urllib.parse, urllib.request
from concurrent.futures import ThreadPoolExecutor

REPEATS = 6


# name, category, brand
P = [
 ("Contoso UltraBook 14 Laptop","Laptops","Contoso"),("Fabrikam Pro Notebook 16","Laptops","Fabrikam"),("Northwind Air Laptop 13","Laptops","Northwind"),
 ("Litware Gaming Laptop 17","Laptops","Litware"),("Tailspin Student Notebook","Laptops","Tailspin"),("Contoso Business Laptop 15","Laptops","Contoso"),
 ("Fabrikam Convertible Notebook","Laptops","Fabrikam"),("Northwind Creator Notebook","Laptops","Northwind"),
 ("Contoso Smartphone X","Phones","Contoso"),("Fabrikam Mobile Phone Lite","Phones","Fabrikam"),("Northwind Smartphone Pro","Phones","Northwind"),
 ("Litware Rugged Mobile Phone","Phones","Litware"),("Tailspin Smartphone Mini","Phones","Tailspin"),("Contoso Smartphone Max","Phones","Contoso"),
 ("Fabrikam Flip Phone","Phones","Fabrikam"),("Northwind Mobile Phone Classic","Phones","Northwind"),
 ("Contoso Wireless Headphones","Headphones","Contoso"),("Fabrikam Noise Cancelling Headphones","Headphones","Fabrikam"),("Northwind Sport Earbuds","Headphones","Northwind"),
 ("Litware Studio Headphones","Headphones","Litware"),("Tailspin Kids Headphones","Headphones","Tailspin"),("Contoso True Wireless Earbuds","Headphones","Contoso"),
 ("Fabrikam Over Ear Headphones","Headphones","Fabrikam"),("Northwind Gaming Headset","Headphones","Northwind"),
 ("Contoso 55 inch 4K TV","TVs","Contoso"),("Fabrikam OLED Television 65","TVs","Fabrikam"),("Northwind Smart TV 43","TVs","Northwind"),
 ("Litware QLED Television 75","TVs","Litware"),("Tailspin Kitchen TV 24","TVs","Tailspin"),("Contoso 8K Television 85","TVs","Contoso"),
 ("Fabrikam Outdoor TV 50","TVs","Fabrikam"),("Northwind Portable TV 32","TVs","Northwind"),
 ("Contoso Mirrorless Camera","Cameras","Contoso"),("Fabrikam Action Camera 4K","Cameras","Fabrikam"),("Northwind Instant Camera","Cameras","Northwind"),
 ("Litware DSLR Camera","Cameras","Litware"),("Tailspin Kids Camera","Cameras","Tailspin"),("Contoso Compact Camera","Cameras","Contoso"),
 ("Fabrikam Vlogging Camera","Cameras","Fabrikam"),("Northwind 360 Camera","Cameras","Northwind"),
]
cat = lambda c: {n for n, cc, b in P if cc == c}
brandcat = lambda br, c: {n for n, cc, b in P if cc == c and b == br}
one = lambda n: {n}

# (query, relevant set, what kind of query)
QUERIES = [
    ("laptop", cat("Laptops"), "synonym"),
    ("notebook", cat("Laptops"), "synonym"),
    ("tv", cat("TVs"), "synonym"),
    ("television", cat("TVs"), "synonym"),
    ("smartphone", cat("Phones") - one("Fabrikam Flip Phone"), "multi-word synonym"),
    ("mobile phone", cat("Phones") - one("Fabrikam Flip Phone"), "multi-word synonym"),
    ("earbuds", cat("Headphones") - one("Northwind Gaming Headset"), "one-way synonym"),
    ("fabrikam laptop", brandcat("Fabrikam", "Laptops"), "brand + synonym"),
    ("northwind tv", brandcat("Northwind", "TVs"), "brand + synonym"),
    ("fabrikam camera", brandcat("Fabrikam", "Cameras"), "brand + category"),
    ("gaming laptop", one("Litware Gaming Laptop 17"), "specific"),
    ("noise cancelling headphones", one("Fabrikam Noise Cancelling Headphones"), "specific"),
    ("kids camera", one("Tailspin Kids Camera"), "specific"),
    ("air laptop 13", one("Northwind Air Laptop 13"), "specific"),
    ("ait laptop 13", one("Northwind Air Laptop 13"), "typo"),
    ("fabrikam camra", brandcat("Fabrikam", "Cameras"), "typo"),
    ("headphnes", cat("Headphones") - one("Northwind Gaming Headset"), "typo"),
    ("televisoin", cat("TVs"), "typo + synonym"),
    ("cam", cat("Cameras"), "partial word"),
    # Short words, typos next to other words, longer searches
    ("contoso tv", brandcat("Contoso", "TVs"), "brand + synonym"),
    ("fabrikm tv", brandcat("Fabrikam", "TVs"), "typo + synonym"),
    ("8k tv", one("Contoso 8K Television 85"), "short words"),
    ("4k camera", one("Fabrikam Action Camera 4K"), "short words"),
    ("tv 65", one("Fabrikam OLED Television 65"), "short words"),
    ("kitchen television", one("Tailspin Kitchen TV 24"), "specific + synonym"),
    ("litwre laptop", brandcat("Litware", "Laptops"), "typo + synonym"),
    ("northwind notbook", brandcat("Northwind", "Laptops"), "typo + synonym"),
    ("smartphne", cat("Phones") - one("Fabrikam Flip Phone"), "typo + synonym"),
    ("earbud", cat("Headphones") - one("Northwind Gaming Headset"), "one-way synonym"),
    ("wireless headphones", {"Contoso Wireless Headphones", "Contoso True Wireless Earbuds"}, "specific"),
    ("noise canceling headphones", one("Fabrikam Noise Cancelling Headphones"), "typo"),
    ("litware mobile phone", brandcat("Litware", "Phones"), "brand + synonym"),
    ("rugged phone", one("Litware Rugged Mobile Phone"), "specific"),
    ("vlog camera", one("Fabrikam Vlogging Camera"), "partial word"),
    ("contoso business laptop 15 inch", one("Contoso Business Laptop 15"), "long"),
    ("tailspin kids headphones with microphone", one("Tailspin Kids Headphones"), "long"),
    ("northwind 360 degree camera", one("Northwind 360 Camera"), "long"),
]

ENGINES = [("find", "Find, OR"), ("find-and", "Find, AND"), ("toolbox", "Find Toolbox")]

PACE = threading.Lock()

def search(base, q, engine):
    url = base + "/toolbox-test/products?" + urllib.parse.urlencode({"q": q, "engine": engine, "nocache": "true", "pageSize": 100})
    for attempt in range(6):
        try:
            with PACE:
                time.sleep(0.05)  # the Find service rate limits (HTTP 429)
            d = json.load(urllib.request.urlopen(url, timeout=60))
            return [h["name"] for h in d["hits"]], d["total"]
        except urllib.error.HTTPError:
            time.sleep(2 * (attempt + 1))
    raise RuntimeError("failed: " + url)

def evaluate(base):
    """One summary per repeat, and per query and engine every distinct (relevant found, total, first relevant)."""
    jobs = [(r, q, e) for r in range(REPEATS) for q, _, _ in QUERIES for e, _ in ENGINES]
    with ThreadPoolExecutor(4) as pool:
        answers = dict(zip(jobs, pool.map(lambda j: search(base, j[1], j[2]), jobs)))

    summaries = {e: [] for e, _ in ENGINES}
    seen = {(q, e): set() for q, _, _ in QUERIES for e, _ in ENGINES}
    for repeat in range(REPEATS):
        for engine, _ in ENGINES:
            t = {"recall": 0, "precision": 0, "rr": 0, "zero": 0, "perfect": 0}
            for q, relevant, _ in QUERIES:
                hits, total = answers[repeat, q, engine]
                found = [h for h in hits if h in relevant]
                recall = len(found) / len(relevant)
                precision = len(found) / len(hits) if hits else 0
                first = next((i + 1 for i, h in enumerate(hits) if h in relevant), None)
                t["recall"] += recall / len(QUERIES); t["precision"] += precision / len(QUERIES)
                t["rr"] += (1 / first if first else 0) / len(QUERIES)
                t["zero"] += not hits
                t["perfect"] += recall == 1 and precision == 1
                seen[q, engine].add((len(found), total, first))
            summaries[engine].append(t)
    return seen, summaries

def spread(values, form):
    low, high = form % min(values), form % max(values)
    return low if low == high else low + "-" + high

if __name__ == "__main__":
    sites = [("cms12", "http://localhost:5112"), ("cms11", "http://localhost:5111")]
    with ThreadPoolExecutor(len(sites)) as pool:
        evaluated = list(pool.map(lambda s: evaluate(s[1]), sites))

    results = {}
    for (site, _), (seen, summaries) in zip(sites, evaluated):
        print("==", site)
        rows = []
        for q, relevant, kind in QUERIES:
            cells = []
            for e, _ in ENGINES:
                found, totals, firsts = zip(*seen[q, e])
                cells.append("%s: %s/%d rel, %s hits, first %s" % (e, spread(found, "%d"), len(relevant), spread(totals, "%d"),
                                                                  "/".join(sorted({str(f) for f in firsts}))))
            print("%-42s %-20s %s" % (q, kind, "  ".join(cells)))
            rows.append([q, kind, len(relevant)] + [sorted(seen[q, e], key=str) for e, _ in ENGINES])
        for e, label in ENGINES:
            s = {k: [t[k] for t in summaries[e]] for k in summaries[e][0]}
            unstable = sum(len({a[:2] for a in seen[q, e]}) > 1 for q, _, _ in QUERIES)
            print("  %-13s recall %s%%  precision %s%%  MRR %s  zero-hit queries %s  perfect %s/%d  queries whose hits vary %d" % (
                label, spread([100 * v for v in s["recall"]], "%.0f"), spread([100 * v for v in s["precision"]], "%.0f"),
                spread(s["rr"], "%.2f"), spread(s["zero"], "%d"), spread(s["perfect"], "%d"), len(QUERIES), unstable))
        results[site] = {"rows": rows, "summaries": summaries}
    json.dump(results, open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "evaluation.json"), "w"), indent=1)
