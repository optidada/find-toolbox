# Reference

Every extension, the query syntax and all options. New here? Start with the [README](../README.md).

## MinimumShouldMatch()

How many of the query's terms a document must contain. A middle ground between OR (too many hits) and AND (no hits).

| Value | Meaning |
|---|---|
| `"2"` | At least 2 terms (all terms if the query has fewer). |
| `"100%"` | All terms (same as AND). |
| `"75%"` | 75% of the terms, rounded **down**: 3 of 4, 2 of 3, 1 of 2. |
| `"-25%"` | All but 25% may be missing (rounded down): 3 of 4, 3 of 3, 2 of 2. |
| `"2<75%"` | Up to 2 terms: all required. More than 2: 75%. |
| `"2<-25%"` | Up to 2 terms: all required. More than 2: all but 25%. A good default. |

> **Percentages round down.** `"2<60%"` on a 3 term query requires only **1** term (60% of 3 = 1.8 → 1).
> Use negative percentages (`"2<-40%"`) or several conditions (`"2<-1 5<75%"`) if that is not what you want.

Filler words (the, with, for) in the search's language do not count: `the northwind tv` finds what `northwind tv` finds.
They are left out of the query, except when it has nothing else, inside quotes, in a synonym, or as a single letter at the end
(`vitamin a`). The phrase boosts of `UsingRelevanceImproved()` still use the whole text. There are lists for English, Swedish,
Danish, Norwegian, Finnish, German, Dutch, French, Spanish, Italian and Portuguese; a search without a language, or with
`WithAndAsDefaultOperator()`, keeps every word. Turn it off with `IgnoreStopWords`.

`MinimumShouldMatch()` overrides `WithAndAsDefaultOperator()`. It requires a Find "v3" index; ask Optimizely support if unsure.

## UsingSynonymsImproved()

Expands the query with the synonyms editors manage in the Find UI, on the client side.

```
Query:     episerver find              Synonym: find => search & navigation
Becomes:   episerver (find OR (search AND navigation)^0.05)
```

What that gives you:

- **A synonym group counts as one term.** With `MinimumShouldMatch("100%")` the query above requires
  `episerver` **and** (`find` **or** `search navigation`). Upstream 2.x sent the synonyms as a separate OR'ed
  clause, which let documents through that only matched the synonym.
- **AND stays AND.** `.WithAndAsDefaultOperator()` is kept (1.x turned it into OR when used with synonyms).
- **Plurals and inflections find the synonyms too**: synonyms are also looked up by word stem (Snowball stemmer for
  the search's language), so `notebooks` uses the synonyms of `notebook` and Swedish `koppar` those of `kopp`
  (`StemSynonymLookup`, default on; needs a language on the search).
- **Multi-word synonyms require all their words** (`search AND navigation`), in any order.
- **Bidirectional** synonyms and **multi-word phrases** work (`new york <=> nyc`), longest phrase first, no
  overlapping expansions, case-insensitive (`Colour` in the Find UI matches `colour`).
- **Synonyms rank below the user's own words.** Synonym alternatives get a low boost (`SynonymBoost`, normalized by
  length so a longer synonym does not score higher just by having more words).
- **No dependency on the synonym index** being up to date; no unwanted built-in synonyms.

Synonyms are cached per language (default 1 hour). While testing, pass a short duration:

```csharp
.UsingSynonymsImproved(TimeSpan.FromSeconds(1))
```

If loading synonyms from Find fails, the (partial) list is only cached for 1 minute (`SynonymFailureCacheDuration`).

## UsingRelevanceImproved()

Adds optional clauses on the fields you pass, for the user's query and up to 2 synonym variations. They mostly
re-rank: the phrase clauses only match documents containing all the words. The prefix clause also finds fields that
start with a partial word (`epis` finds "Episerver ...").

| Clause | Boost | Ranks higher when |
|---|---|---|
| `match_phrase` | 10 | the field contains the phrase (or, for one word queries, the word) |
| `match_phrase_prefix` (lowercase field) | 5 | the field **starts with** the phrase |
| `prefix` (one word queries, 3+ chars) | 0.5 | the field starts with the word |

Synonym variations get `SynonymVariationBoostFactor` (0.2) of these boosts, normalized by length.

```csharp
.UsingRelevanceImproved(x => x.SearchTitle)                 // UnifiedSearch
.UsingRelevanceImproved(x => x.Name, x => x.MetaTitle)      // typed search
```

Use short fields (titles, names). Phrase prefix on long text fields is costly and rarely useful.

## FuzzyMatch() and WildcardMatch()

- `FuzzyMatch()` finds words with typos (`episervr` → `episerver`, `ait` → `air`). Edit distance is
  Elasticsearch's AUTO (1 edit for 3-5 characters, 2 above); the first character must match (`FuzzyPrefixLength`,
  default 1; upstream used 3, which never corrected a typo in the first three letters).
- `WildcardMatch()` finds partial words (`episerv` → `episerver`), right side only.
- When the search has a language (`Search<T>(Language.Swedish)`, `UnifiedSearch(Language.English)`), both search the
  language field (`.sv`, `.en`) as well as the language neutral one, so they get the language analyzer's stemming and
  index-time decompounding (e.g. Swedish compounds), like `For()`/`InField()` do.
- Only words of 3-16 characters and at most the first 3 of them are matched this way. With `MinimumShouldMatch()` or AND the other
  words still count, with their synonyms: `northwnd tv` is sent as `northwnd~ (tv OR television^0.1)`.
- `FuzzyMatch()` also uses the synonyms of a word that is one typo away in the synonym list: `televisoin` finds "TV" when
  `tv <=> television` is a synonym (`FuzzyMatchSynonyms`; words of 5 characters or more, and only when one word is that close).
- Both inherit `MinimumShouldMatch` and get a low boost (0.4 and 0.2), so exact matches rank first.
- `WildcardMatch(boost, doubleSided: true, ...)` adds a leading wildcard (`*term*`). **Very expensive** (it scans
  every term of the field); only use it on small fields.

Both are heavier than normal queries: use them on few, short fields.

## BoostByFieldValue()

Multiplies the score of each hit by a numeric field, such as popularity, rating or sales. Like Find's `BoostMatching()`, but
the boost comes from the document instead of being the same for every match. It does not change which documents match.

```csharp
client.Search<ProductPage>(Language.English)
    .For(query)
    .UsingRelevanceImproved(x => x.Name)
    .BoostByFieldValue(x => x.Popularity)                                          // score * ln(popularity + 2)
    .BoostByFieldValue(x => x.Rating, factor: 2, modifier: FieldValueModifier.Sqrt) // ... * sqrt(2 * rating)
```

The boost is `modifier(factor * value)`:

| Modifier | Boost for 0 / 10 / 1000 | |
|---|---|---|
| `Ln2p` (default) | 0.7 / 2.5 / 6.9 | High values help without drowning the text relevance |
| `Log2p` | 0.3 / 1.1 / 3.0 | Weaker |
| `Ln1p`, `Log1p` | 0 / 2.4 / 6.9, 0 / 1.0 / 3.0 | Value 0 gives score 0 |
| `Sqrt` | 0 / 3.2 / 32 | Stronger |
| `None`, `Square` | 0 / 10 / 1000, 0 / 100 / 1000000 | The value decides the order almost alone |
| `Ln`, `Log`, `Reciprocal` | - / 2.3 / 6.9, - / 1 / 3, - / 0.1 / 0.001 | Values must be above 0 |

- A document without a value keeps its score (boost 1).
- Values the modifier cannot handle (negative, or 0 for `Ln`, `Log` and `Reciprocal`) can make Find reject the whole search.
- Several calls multiply. It can be called before or after the other toolbox extensions, and works without `.For()`.
- Numbers only, not dates.

> **The field must exist in every index that is searched.** Find keeps one index per language, plus one for content without a
> language, such as media. Where no document has the field, the search fails for that index: its hits are **left out without an
> error**, and when it fails in all of them Find returns an error (400). A typed search on the type that has the property is
> safe when the property always has a value (`int`, `double`). With a nullable property, at least one document per language
> needs a value. Do not use it in `UnifiedSearch` or on a base type
> for a property that only some content types have.

## SetTimeout()

Sets the request timeout, in **milliseconds**:

```csharp
.SetTimeout(10000) // 10 seconds
```

- **CMS 11 / Find 13:** provided by the toolbox, for single searches and `MultiSearch`.
- **CMS 12 / Find 17:** Find has its own `SetTimeout`, so the toolbox does not add one (two would make every call
  ambiguous). The same code compiles against both.

## Query syntax

Find's `.For()` escapes almost all query syntax, so `-`, `+`, `*`, `~`, `:`, parentheses etc. are literal characters
(`e-mail`, `c++`, `covid-19` and `cats -dogs` are just words). Real syntax is limited to:

- **Quoted phrases** (`"new york" pizza`): kept, and phrases can have synonyms too.
- **Upper case `AND`, `OR`, `NOT`** (outside quotes): `ToolboxOptions.BooleanOperators`
  - `Ignore` (default, also in the CMS UI search providers): removed, so the query is searched as words with all
    toolbox features. Typically pasted upper case text: `TERMS AND CONDITIONS` is searched as `terms conditions`.
    (`RawQuery`, what statistics record, keeps the user's text.)
  - `Respect`: Find treats them as operators and the toolbox leaves such queries exactly as Find sends them, without
    synonyms, relevance, fuzzy or wildcard clauses (those optional clauses could match documents `NOT` excludes).

## Call order

The extensions rewrite the query created by `.For()`, so the order matters:

```
.For(query)                         1. always first: creates the query_string query
.InField(...)                       2. fields
.WithAndAsDefaultOperator()         3. operator (or MinimumShouldMatch)
.MinimumShouldMatch("...")          4. before or after UsingSynonymsImproved, both work
.UsingSynonymsImproved()            5.
.UsingRelevanceImproved(...)        6. after synonyms: boosts the synonym variations too
.FuzzyMatch(...) / .WildcardMatch() 7.
.Filter(...) / .Take(...) / ...     8. anything else
```

- Without `.For()` the extensions do nothing (a trace message is logged).
- `BoostByFieldValue()` can go anywhere after `.For()`. Find's own `BoostMatching()` goes after the toolbox extensions.
- Steps 4-7 work in any order after `.For()`: every toolbox extension finds and rewrites the same main query, also
  when another extension has already wrapped it. The order above just reads best.
- Use `.InFieldImproved()` (not Find's `.InField()`) if you add fields after `UsingRelevanceImproved()`,
  `FuzzyMatch()` or `WildcardMatch()`: Find's `.InField()` only sees a query that has not been wrapped yet.

## Examples

### Typed search on specific fields

```csharp
var result = _client.Search<ArticlePage>()
    .For(query)
    .InField(x => x.Name, 5)
    .InField(x => x.MainIntro)
    .InField(x => x.SearchText())
    .MinimumShouldMatch("2<-25%")
    .UsingSynonymsImproved()
    .UsingRelevanceImproved(x => x.Name)
    .Filter(x => x.Ancestors().Match(startPage.ID.ToString()))
    .Take(20)
    .GetContentResult();
```

### MultiSearch

Every extension works on each search inside `MultiSearch()` and `MultiUnifiedSearch()`, typed or unified:

```csharp
var results = _client.MultiUnifiedSearch()
    .UnifiedSearch(Language.English, s => s.For(query)
        .MinimumShouldMatch("2<-25%")
        .UsingSynonymsImproved()
        .UsingRelevanceImproved(x => x.SearchTitle)
        .FuzzyMatch(x => x.SearchTitle))
    .UnifiedSearch(Language.English, s => s.For(otherQuery).UsingSynonymsImproved())
    .SetTimeout(10000)      // on the multi search, not inside the searches
    .GetResult();           // CMS 12: await ... .GetResultAsync()
```

A multi search is one request, so set the timeout on the multi search itself: Find ignores `SetTimeout()` on the searches
inside it.

## Edit UI search providers

They search the name (boost 10), all text (1) and the content type name (0.5); a numeric query also matches the
content ID, and the page provider matches absolute URLs and publish dates.

## Options

Everything is configurable through `ToolboxOptions`. Defaults are safe for most sites.

**In the CMS admin** (administrators only): CMS 12: Settings > Tools > Search & Navigation Toolbox. CMS 11: Admin > Admin >
Tools > Search & Navigation Toolbox. Changes apply immediately, on all servers if CMS events are set up between them. Only
values that differ from the code or package defaults are saved (in the CMS database), and saved values win over code. The database is read at startup and after a save, never
during a search.

**CMS 12** (`Startup.ConfigureServices`):

```csharp
services.AddSearchNavigationToolbox(options =>
{
    options.MaxSynonymsPerPhrase = 5;
    options.SynonymCacheDuration = TimeSpan.FromMinutes(30);
});
```

(`AddSearchNavigationToolbox()` is optional - the services register themselves - and equal to
`services.Configure<ToolboxOptions>(...)`.)

**CMS 11** (an `IConfigurableModule`):

```csharp
[InitializableModule]
[ModuleDependency(typeof(EPiServer.Web.InitializationModule))]
public class FindToolboxConfiguration : IConfigurableModule
{
    public void ConfigureContainer(ServiceConfigurationContext context)
    {
        context.Services.Configure<ToolboxOptions>(options => options.MaxSynonymsPerPhrase = 5);
    }

    public void Initialize(InitializationEngine context) { }
    public void Uninitialize(InitializationEngine context) { }
}
```

| Option | Default | |
|---|---|---|
| **Limits** | | Keep queries from expanding too much |
| `MaxQueryTerms` | 50 | Terms taken from the user query |
| `IgnoreStopWords` | on | `MinimumShouldMatch()` does not count filler words (the, with) in the search's language |
| `MaxSynonymPhraseTerms` | 10 | Longest synonym phrase looked up (bounded by the longest phrase in your list) |
| `StemSynonymLookup` | on | Also look synonyms up by word stem (Snowball, the search's language): `notebooks` => synonyms of `notebook` |
| `MaxSynonymsPerPhrase` | 10 | Synonyms added for one matched phrase |
| `MaxExpandedPhrases` | 5 | Phrases expanded per query; later matches stay unexpanded |
| `MaxQueriesForMatch` | 3 | Query variations (original + synonyms) used by `UsingRelevanceImproved()` |
| `MaxRelevanceTerms` | 10 | Words in the relevance phrase queries |
| `MinPrefixLength` | 3 | Min length for the single word prefix boost |
| `PhraseSlop` | 2 | Words allowed between/around the words of the relevance phrase queries |
| `MinFuzzyWildcardTermLength` / `Max...` | 3 / 16 | Word length for fuzzy/wildcard |
| `MaxFuzzyWildcardTerms` | 3 | Words that get fuzzy/wildcard |
| `MaxBoostedQueryLength` | 150 | The Find service rejects (400) query strings over 150 characters that contain `^` or `~`: synonyms are dropped (last first, never the user's words) / fewer fuzzy words until the query fits. 0 = off |
| `FuzzyPrefixLength` | 1 | Leading characters that must match exactly in fuzzy matching |
| `BooleanOperators` | `Ignore` | Upper case AND / OR / NOT: `Ignore` = plain words with all toolbox features, `Respect` = Find operators, toolbox leaves the query alone |
| `FuzzyMatchSynonyms` | on | `FuzzyMatch()` also uses the synonyms of a word that is one typo away. Needs `UsingSynonymsImproved()` |
| `FuzzyUseLanguageField` / `WildcardUseLanguageField` | on / on | Also search the language field (stems, compound parts) when the search has a language |
| **Boosts** | | Tuned against a live index, see the relevance tests |
| `PhraseBoost` | 10 | Field contains the phrase/word |
| `PhrasePrefixBoost` | 5 | Field starts with the phrase |
| `PrefixBoost` | 0.5 | Field starts with the word |
| `FuzzyBoost` / `WildcardBoost` | 0.4 / 0.2 | Default boosts of `FuzzyMatch()` / `WildcardMatch()` |
| `SynonymBoost` | 0.1 | Synonym alternatives in the query (normalized by length). 1 = same weight as the user's word |
| `SynonymVariationBoostFactor` | 0.2 | Factor on the relevance boosts for synonym variations |
| **Synonym loading** | | |
| `SynonymCacheDuration` | 1 hour | |
| `SynonymFailureCacheDuration` | 1 minute | Cache time when loading failed |
| `SynonymLoadAttempts` / `SynonymRetryDelay` | 3 / 200 ms | Retries (with backoff) per batch |
| **Edit UI search providers** | | |
| `SearchProviderMinimumShouldMatch` | `"1"` | |
| `SearchProviderMaxResults` | 20 | Hits per provider. The CMS itself shows at most 25 per provider in searches that combine several providers |
| `SearchProviderCacheDuration` | off | Results cache; off so editors find new content immediately |

Use your own synonym source by registering an `ISynonymProvider` (namespace `Optidada.SearchNavigation.Toolbox.Synonyms`) (the default is `FindSynonymProvider`, which reads the
synonyms from Find).
