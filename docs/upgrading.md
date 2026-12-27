# Upgrading from 1.x / 2.x

3.0 is a new package: **`Optidada.SearchNavigation.Toolbox`** replaces `EPiServer.Labs.Find.Toolbox` (the
`EPiServer.*` prefix is reserved for Optimizely on nuget.org). Remove the old package, add the new one and rename:

| 2.x | 3.0 |
|---|---|
| package / namespace `EPiServer.Labs.Find.Toolbox` (1.x on CMS 11: `EPiServer.Find.Cms`) | `Optidada.SearchNavigation.Toolbox` |
| `FindToolboxOptions` | `ToolboxOptions` |
| `SynonymLoader` | `Synonyms.FindSynonymProvider` |
| `UsingSynonymService` | `Synonyms.SynonymService` |
| `ISynonymProvider` | `Synonyms.ISynonymProvider` |
| `MinShouldMatchQueryStringQuery` | `Queries.ToolboxQueryStringQuery` |
| `PhraseQuery`, `PhrasePrefixQuery` | `Queries.PhraseQuery`, `Queries.PhrasePrefixQuery` |
| `QueryHelpers`, `SynonymExpander`, `SynonymStemming` | internal (the extensions do this for you) |
| `MinShouldMatchBoolQuery` | removed (unused) |
| search providers `EPiServer.Labs.Find.Toolbox.SearchProviders.*` | `Optidada.SearchNavigation.Toolbox.SearchProviders.*` (same class names) |

The extension methods keep their names (`UsingSynonymsImproved()`, `MinimumShouldMatch()`, ...): with the new
`using` most code compiles unchanged.

## Changed behavior

- **Find versions:** CMS 12 requires Find 17.1+; CMS 11 is built against Find 13.6.1.
- **Ranking changes:** synonyms now rank below the user's own words, single word queries get a title boost, and
  `MinimumShouldMatch` is respected with synonyms. Set `SynonymBoost = 1` and `SynonymVariationBoostFactor = 1`
  to weigh synonyms like 2.x did.
- Replace Find's `.UsingSynonyms()` with `.UsingSynonymsImproved()` (see [the comparison](measurements.md#synonyms-usingsynonymsimproved-and-finds-usingsynonyms)).
- `MinimumShouldMatch()` returns `IQueriedSearch<T, QueryStringQuery>`.
- `SetTimeout(int milliseconds)` (CMS 11): only the parameter name changed (it was called `durationInSeconds` but
  always was milliseconds). On CMS 12 use Find's own `SetTimeout`.
- Prefix boosting now starts at 3 characters (2.x: 2) and relevance phrases use at most 10 words.
- `QueriesForMatch` / `IsSingleClause` moved to `ToolboxQueryStringQuery.Toolbox` (`ToolboxQueryState`).
- `InFieldImproved()` writes boosts with invariant culture (`^0.5`, not `^0,5` on e.g. a Swedish server) and works
  after the other extensions.
- Synonym expansions with boosts are kept within 150 characters (`MaxBoostedQueryLength`): the Find service rejects
  longer ones.
