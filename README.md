# Optidada.SearchNavigation.Toolbox

[![CI](https://github.com/optidada/find-toolbox/actions/workflows/ci.yml/badge.svg)](https://github.com/optidada/find-toolbox/actions/workflows/ci.yml)

Better search results from **Optimizely Search & Navigation (Find)**, with a few extra lines on the queries you already have:

- Synonyms that work together with "all words" and "most words" searches
- The best match first: exact phrases and titles above loose matches
- Hits despite typos (`episervr`) and partial words (`episerv`)
- The same improvements when editors search in the CMS

Works with **CMS 12** (.NET 8, Find 17.1+) and **CMS 11** (.NET Framework 4.7.2+, Find 13.6.1), in typed search, UnifiedSearch
and MultiSearch.

> A community project, formerly EPiServer.Labs.Find.Toolbox. Not officially supported by Optimizely.

## Does it help?

37 realistic product searches on a demo shop, with the same fields and synonyms:

| | Find, any word | Find, all words | **With the toolbox** |
|---|---|---|---|
| Relevant products found | 84-87% | 61-69% | **99%** |
| Results that are relevant | 29-30% | 53-58% | **99%** |
| Searches without results | 4 | 9-11 | **0** |

For example, `fabrikam laptop` returns the two Fabrikam laptops instead of up to 19 products, and `fabrikam camra` still finds the
cameras. The whole chain below adds roughly 5-12 ms of server time per search. [All measurements](https://github.com/optidada/find-toolbox/blob/main/docs/measurements.md)

## Get started

1. Download the package `Optidada.SearchNavigation.Toolbox` from the
   [releases](https://github.com/optidada/find-toolbox/releases) and install it from a local NuGet source.
2. Add the extensions after `.For()`, and remove Find's own `.UsingSynonyms()`:

```csharp
using Optidada.SearchNavigation.Toolbox;

var results = await client.UnifiedSearch(Language.English)
    .For(query)
    .MinimumShouldMatch("2<-25%")
    .UsingSynonymsImproved()
    .UsingRelevanceImproved(x => x.SearchTitle)
    .FuzzyMatch(x => x.SearchTitle)
    .WildcardMatch(x => x.SearchTitle)
    .GetResultAsync();                   // CMS 11: .GetResult()
```

Synonyms come from the list editors already manage in the Find UI. For typed search, use your own fields, such as `x => x.Name`.

## The extensions

| Extension | What it does |
|---|---|
| `MinimumShouldMatch("2<-25%")` | How many of the words must match. This value: both words of a two-word search, and with more words up to 25% may be missing. Filler words (the, with) do not count. Use `.WithAndAsDefaultOperator()` instead to require all. |
| `UsingSynonymsImproved()` | Adds synonyms. A synonym counts as the word it replaces and ranks below the user's own word. |
| `UsingRelevanceImproved(fields)` | Ranks hits higher when a field contains or starts with the search text. |
| `FuzzyMatch(fields)` | Finds words with typos, and their synonyms. |
| `WildcardMatch(fields)` | Finds words that start with what the user typed. |
| `BoostByFieldValue(field)` | Ranks hits higher the higher a number on them is, such as popularity or rating. For typed search. |
| `InFieldImproved(field)` | Like Find's `InField()`, but can be used after the extensions above. |
| `SetTimeout(milliseconds)` | Gives up on slow searches. Included for CMS 11; Find 17 has its own. |

Good to know:

- **Always call `.For()` first.** The toolbox extensions can follow in any order.
- **Use short fields**, such as titles and names, for relevance, typos and partial words. Long text makes them slow.
- **Pass the content's language** (`Language.Swedish`), so that word forms and parts of compound words match too.
- **New synonyms can take an hour** to show up, because the list is cached. Use `.UsingSynonymsImproved(TimeSpan.FromSeconds(1))` while testing.
- **In a MultiSearch**, use the extensions inside each search, but `SetTimeout()` on the MultiSearch itself.

[Reference: every extension, query syntax and option](https://github.com/optidada/find-toolbox/blob/main/docs/reference.md)

## Settings

The defaults suit most sites. Administrators can change them in the CMS, and changes apply right away:

- **CMS 12:** Settings > Tools > Search & Navigation Toolbox
- **CMS 11:** Admin > Admin > Tools > Search & Navigation Toolbox

Or set them in code (`Startup.cs`, CMS 12; [CMS 11 example](https://github.com/optidada/find-toolbox/blob/main/docs/reference.md#options)).
Values saved in the CMS win over code.

```csharp
services.AddSearchNavigationToolbox(options => options.SynonymCacheDuration = TimeSpan.FromMinutes(10));
```

## Search in the CMS edit UI

The package has search providers for pages, media and blocks. In the CMS admin's search provider settings, enable the three called
**Search & Navigation Toolbox**, drag them to the top, and disable Find's own. Existing blocks and media are
only found once Find's content indexing job has run.

## Try it, or build your own search page

The repository has Alloy test sites for CMS 11 and CMS 12 with a **Search demo** page: product search with facets, sorting, paging
and a comparison with plain Find. Its [code](https://github.com/optidada/find-toolbox/tree/main/sites/Shared/ToolboxTestHarness)
is a good start for your own page. [How to run the sites and tests](https://github.com/optidada/find-toolbox/blob/main/docs/development.md)

## More

- [Upgrading from EPiServer.Labs.Find.Toolbox 1.x / 2.x](https://github.com/optidada/find-toolbox/blob/main/docs/upgrading.md)
- [Changelog](https://github.com/optidada/find-toolbox/blob/main/CHANGELOG.md)
- [License: Apache 2.0](https://github.com/optidada/find-toolbox/blob/main/LICENSE)
