# Measurements

How the toolbox compares to plain Find in search quality and speed. All of it can be rerun, see [development](development.md).

## Search quality

The product demo (`/product-demo`, 40 products, synonyms `laptop <=> notebook`, `tv <=> television`,
`mobile phone <=> smartphone`, `earbuds => headphones`) was searched with 37 realistic queries, each with a judged set
of relevant products, using three engines on the same fields: plain Find with its built-in `UsingSynonyms()` and OR
or AND, and the Find Toolbox chain from the [README](../README.md#get-started).

| | Find, OR | Find, AND | **Find Toolbox** |
|---|---|---|---|
| Recall (share of relevant products found) | 84-87% | 61-69% | **99%** |
| Precision (share of returned products that are relevant) | 29-30% | 53-58% | **99%** |
| Mean reciprocal rank (is the first hit relevant?) | 0.79-0.83 | 0.65-0.72 | **1.00** |
| Queries with no hits | 4 | 9-11 | **0** |
| Queries answered perfectly (all relevant, nothing else) | 2-5 / 37 | 12-15 / 37 | **34 / 37** |

Every query was sent six times, uncached, to both sites; the ranges are the lowest and highest result.

Search & Navigation is a distributed service: several copies of an index share the searches, and answers are cached briefly. On our
shared test index, searches with the built-in synonyms could give different hits from one request to the next, so we
report a range instead of a single number. This is one small test index and says nothing about other indexes. The toolbox expands
synonyms in the query itself, so its results were the same each time. How we test with this in mind:
[Caches and index copies](development.md#caches-and-index-copies).

The set is small and was used while improving the toolbox. Expect lower figures on real content.

Where the difference comes from:

| Query | Find, OR | Find, AND | Find Toolbox |
|---|---|---|---|
| `fabrikam laptop` | 19 hits (all Fabrikam + all laptops) | 7-16 hits | **the 2 Fabrikam laptops** |
| `gaming laptop` | 9 hits | 4-9 hits | **1 hit** |
| `northwind tv` | 18 hits, first relevant 4th | 5-16 hits | **the 2 Northwind TVs** |
| `mobile phone` | 8 (incl. the flip phone) | 3 of 7 | **7 of 7** |
| `fabrikam camra` (typo) | 13 hits, first relevant 4th | 0 | **the 2 Fabrikam cameras** |
| `televisoin` (typo, also finds "TV") | 0 | 0 | **8 of 8** |
| `headphnes` (typo) | 0 | 0 | **5 of 7** |
| `cam` (partial word) | 0 | 0 | **8 of 8 cameras** |

Simple one word synonyms work in all three. The gains are `MinimumShouldMatch` working together with synonyms
(OR finds too much, AND too little), typos and partial words, and ranking the best match first.

Remaining misses:

- `headphnes` does not find products that are only called "Earbuds": the synonym is one-way (`earbuds => headphones`).
- `earbuds` also finds a gaming headset.
- Words written apart (`note book`) do not find compounds (`notebook`) unless the language analyzer decompounds.

Reproduce: start the test sites and run `python tests/evaluation/evaluate_product_search.py`, or compare single
queries with `/toolbox-test/products?q=...&engine=find|find-and|toolbox`.

## Synonyms: UsingSynonymsImproved() and Find's UsingSynonyms()

Find's built-in `.UsingSynonyms()` sends the query to a server-side synonym analyzer (`synonym_<language>`) that uses
Find's synonym index. `.UsingSynonymsImproved()` loads the same synonym list (the one editors manage in the Find UI)
and expands the query on the client, inside the `query_string` that `MinimumShouldMatch()`, AND and the rest of the
toolbox work with.

Measured on the integration test data with **UnifiedSearch** (synonyms `find => search & navigation`,
`new york <=> nyc`, `Colour => Color`, `car => automobile`; identical on CMS 11 + Find 13.6.1 and CMS 12 + Find 17.1):

| Query | Expected | `UsingSynonyms()` | `UsingSynonymsImproved()` |
|---|---|---|---|
| `car insurance` (AND) | Automobile insurance basics | ✅ | ✅ |
| `find` (OR) | Episerver Find is fast, Search & Navigation from Episerver, Find your way home | ✅ | ✅ |
| `nyc pizza` (AND) | Pizza in New York, Best NYC pizza | ✅ | ✅ |
| `colour palette` (AND) | Color palette guide | ✅ | ✅ |
| `episerver find` (`WithAndAsDefaultOperator()`) | Episerver Find is fast, Search & Navigation from Episerver | ❌ also "Find your way home" and "Episerver CMS editing" (one word is enough) | ✅ |
| `episerver find` (`MinimumShouldMatch("100%")`) | the same two | ❌ the same four | ✅ |
| `episerver find editing fast` (`MinimumShouldMatch("75%")`) | Episerver Find is fast | ❌ four pages | ✅ |
| `new york pizza` (AND) | Pizza in New York, Best NYC pizza | ❌ only "Pizza in New York" | ✅ |
| `"new york" pizza` (AND) | Pizza in New York, Best NYC pizza | ❌ none | ✅ |

In short: simple synonyms work with both. With **AND** or **MinimumShouldMatch** the built-in returns documents that
match only one of the words, and **multi-word phrases** (`new york`) and **quoted phrases** are not expanded. The
improved synonyms also rank synonym matches below the user's own words and have configurable expansion limits.

> Note: the built-in only applies synonyms when the query uses the language analyzer, i.e. with `UnifiedSearch` or
> language specific fields. A typed `Search<T>().For(q).UsingSynonyms()` without language fields uses the generic
> `synonym` analyzer and expanded nothing in the tests. `UsingSynonymsImproved()` works for both.

When comparing, repeat each search a few times, see [Caches and index copies](development.md#caches-and-index-copies).

Compare on the test sites: `/toolbox-test/search?q=episerver find&mode=and&unified=true&builtinSynonyms=true`.

## MinimumShouldMatch with synonyms

From the integration tests, with the synonym `find => search & navigation`:

| Query | Options | Returns |
|---|---|---|
| `episerver find` | `MinimumShouldMatch("100%")` | "Episerver Find is fast", "Search & Navigation from Episerver" |
| `episerver find` | `WithAndAsDefaultOperator()` | the same |
| `episerver find` | OR (default) | also "Find your way home", "Episerver CMS editing"; **not** "Search tips for gardeners" (the synonym needs both words) |
| `find` | `MinimumShouldMatch("100%")` | "Episerver Find is fast", "Search & Navigation from Episerver", "Find your way home" |
| `episerver find editing fast` | `MinimumShouldMatch("75%")` | "Episerver Find is fast" (3 of 4: episerver, find, fast) |

## Search with the content's language: stemming and decompounding

Search & Navigation indexes every text field also into a language specific field (`Name$$string.sv`, `.en`, ...)
whose analyzer stems and, for compounding languages like Swedish, splits compound words at index time. Pass the
language to the search (`client.Search<T>(Language.Swedish)`, `UnifiedSearch(Language.Swedish)`) and `For()` /
`InField()` search those fields; since 3.0 `FuzzyMatch()` and `WildcardMatch()` search them too.

Measured on the Swedish demo products (Swedish language pages, both CMS 11 + Find 13.6.1 and CMS 12 + Find 17.1):

| Query | `Language.Swedish` | `Language.English` |
|---|---|---|
| `kopp` | Kaffekopp | - |
| `väska` | Datorväska | - |
| `maskin` | Diskmaskin, Tvättmaskin | - |
| `lampa` | Skrivbordslampa | - |
| `koppar` (plural) | Kaffekopp | - |

Fuzzy matching on the language field also forgives typos inside compound parts, which the language neutral field
cannot (`FuzzyUseLanguageField`, default on). Measured on 8 Swedish typo/compound queries: 10 of 10 relevant products
found with it, 5 of 10 without; it adds a few unrelated hits (e.g. `kopp` also finds a "Vattenkokare"), ranked below
the relevant ones. The English evaluation is unchanged either way.

| Query (Swedish) | Fuzzy on the language field | Language neutral field only |
|---|---|---|
| `masskin` | Diskmaskin, Tvättmaskin | - |
| `lamap` | Skrivbordslampa | - |
| `kafe` | Kaffebryggare, Kaffekopp | - |
| `väskor` | Datorväska | - |

Use the language of the content: English has no decompounding (`note` does not find "notebook"), and a Swedish
analyzer on English text would not help either.

## Speed

Measured before 3.0.0-beta.5, which added the words without typo matching to the `FuzzyMatch()` and `WildcardMatch()` queries.

Measured with `tests/Optidada.SearchNavigation.Toolbox.Benchmark` against a Find test index with 5 000 documents
(~120 000 distinct terms; title + ~150 word body, English language routing). Server time (`took`) in ms,
median / p95 of 5 runs per query (3-4 queries per column), every request uncached.

| Configuration | 1 word | 2 words | 3 words | 5 words with typos | 10 words |
|---|---:|---:|---:|---:|---:|
| `For()` + `InField` (baseline) | 4 / 25 | 5 / 6 | 5 / 6 | 4 / 11 | 6 / 12 |
| + `UsingSynonymsImproved()` | 4 / 10 | 5 / 8 | 6 / 29 | 4 / 12 | 6 / 49 |
| + synonyms + `MinimumShouldMatch()` | 6 / 105 | 5 / 20 | 5 / 33 | 4 / 5 | 5 / 6 |
| + `UsingRelevanceImproved()` | 4 / 22 | 4 / 7 | 5 / 6 | 4 / 8 | 6 / 25 |
| + `FuzzyMatch()` (defaults) | 8 / 11 | 11 / 14 | 17 / 46 | 14 / 16 | 14 / 20 |
| + `FuzzyMatch()`, `FuzzyPrefixLength = 0` | 12 / 15 | 19 / 24 | 26 / 30 | 27 / 40 | 28 / 75 |
| + `FuzzyMatch()`, `FuzzyPrefixLength = 2` | 6 / 27 | 11 / 14 | 13 / 18 | 12 / 13 | 11 / 14 |
| + `FuzzyMatch()`, no language field | 5 / 8 | 7 / 10 | 10 / 12 | 9 / 13 | 10 / 13 |
| + `FuzzyMatch()`, 10 words | 7 / 11 | 11 / 14 | 14 / 18 | 21 / 35 | 33 / 67 |
| + `WildcardMatch()` (defaults) | 5 / 11 | 5 / 37 | 6 / 8 | 4 / 6 | 6 / 166 |
| + `WildcardMatch()`, double sided | 71 / 98 | 142 / 221 | 210 / 290 | 233 / 261 | 212 / 288 |
| **Full chain (defaults)** | 9 / 23 | 12 / 16 | 17 / 22 | 16 / 28 | 16 / 47 |
| Full chain, no limits | 15 / 61 | 20 / 36 | 30 / 37 | 42 / 45 | 78 / 131 |

- The full chain with the defaults costs ~10 ms more server time than a plain search; the round trip (~30-40 ms
  from a developer machine) is larger than that. Without the limits a 10 word query takes 5x longer.
- Fuzzy is the expensive part: `FuzzyPrefixLength = 0` doubles its cost, 2 saves little but misses typos in the
  second letter, so 1 stays the default. The language field adds ~40 % to fuzzy and finds stems/compound parts.
- A leading wildcard (`WildcardMatch(boost, doubleSided: true, ...)`) is 15-40x slower: avoid it.
- The p95 spikes are noise from the shared service; the medians are stable between runs.
- Terms in the index matter more than documents for fuzzy/wildcard. Re-run the benchmark against an index like
  yours: `cd tests/Optidada.SearchNavigation.Toolbox.Benchmark`, `dotnet run -- index`, `dotnet run -- bench`,
  `dotnet run -- delete` (credentials from `FIND_SERVICEURL` / `FIND_DEFAULTINDEX`; use a test index).

**Query length limit.** The Find service rejects a query string query longer than 150 characters when it contains
`^` or `~` (400 `[query] is too long [max:150]`: the whole search fails). Synonym expansion with boosts can reach
that from two words. `MaxBoostedQueryLength` (150) keeps the toolbox's queries within it.
