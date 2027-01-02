# Changelog

## Unreleased

- Measurements repeated with uncached requests, six per search, and reported as ranges. The integration tests and the evaluation
  no longer depend on cached answers.

## 3.0.0-beta.6

- `BoostByFieldValue(x => x.Popularity)`: multiplies the score by the value of a numeric field (`field_value_factor`), with a
  factor and a modifier. Like Find's `BoostMatching()`, but the boost comes from the document.
- Search demo page: "Boost by popularity" setting (off by default). Seed the demo products again to give them a popularity.

## 3.0.0-beta.5

- Settings page in the CMS admin for all `ToolboxOptions` (CMS 11 and CMS 12).
- The edit UI search providers are now called "Search & Navigation Toolbox - Pages / Media / Blocks". Class names are
  unchanged, so enabled providers and their order are kept.
- `FuzzyMatch()` also uses the synonyms of a word that is one typo away: `televisoin` finds "TV" (`FuzzyMatchSynonyms`).
- Fix: `FuzzyMatch()` and `WildcardMatch()` left out short words (`tv`) and words after the third, so with
  `MinimumShouldMatch()` or AND they returned documents without them. These words now count as in the main query,
  with their synonyms.
- `MinimumShouldMatch()` does not count filler words in the search's language: `the northwind tv` found nothing, now it
  finds what `northwind tv` finds (`IgnoreStopWords`).
- Fix (CMS 11): `SetTimeout()` on a `MultiSearch` had no effect; Find 13 ignores timeouts set on the individual searches.
- Fix: the edit UI search providers never returned more than 10 hits; `SearchProviderMaxResults` could only lower it.
- Fix: the edit UI search providers leave out content in the trash when the edit UI asks for it.
- Tests: all extensions inside `MultiSearch()` and `MultiUnifiedSearch()` on CMS 11 and CMS 12.
- README shortened; reference, measurements, upgrading and development are in `docs/`.
- Test sites: "Search demo" page type with facets, sorting, paging and a comparison with plain Find.

## 3.0.0-beta.4

- The CMS 11 build targets `net472` instead of `net48`: CMS 11 sites on .NET Framework 4.7.2 can now install the
  package (4.8 and 4.8.1 still work). CMS 12 (`net8.0`) is unchanged.

## 3.0.0-beta.3

**New package name: `Optidada.SearchNavigation.Toolbox`** (formerly `EPiServer.Labs.Find.Toolbox`). See the
[upgrade guide](docs/upgrading.md) for the renamed types.

- One package for CMS 11 (`net48`, Find 13.6.1) and CMS 12 (`net8.0`, Find 17.1+).
- Fix: the Find service rejects query string queries over 150 characters that contain `^` or `~` (400, the whole
  search fails); synonym expansion could reach that from two words. New `MaxBoostedQueryLength` (150) drops synonyms
  (never the user's words) and fuzzy words until the query fits.
- All extensions work on one shared main query: they can be combined in any order after `For()`;
  `InFieldImproved()` works after `UsingRelevanceImproved()` / `FuzzyMatch()` and writes boosts with invariant culture.
- `services.AddSearchNavigationToolbox(...)` for CMS 12; new `PhraseSlop` option.
- Code organised by feature (`Queries`, `Synonyms`, `SearchProviders`), one public type per file, internals internal,
  nullable reference types, XML documentation in the package.
- CI (build, unit tests, pack) and GitHub releases from `v*` tags; performance benchmark project.

## 3.0.0-beta.2

- Stemmed synonym lookup (Snowball): `notebooks` finds the synonyms of `notebook`, `koppar` those of `kopp`.

## 3.0.0-beta.1

- `MinimumShouldMatch()` works with synonyms: a term and its synonyms count as one term; a single term or synonym
  group sends no minimum_should_match.
- `WithAndAsDefaultOperator()` is kept with synonyms; multi word and quoted synonyms work.
- Synonyms rank below the user's own words (`SynonymBoost`, `SynonymVariationBoostFactor`); phrase and title boosts.
- `FuzzyMatch()` / `WildcardMatch()` also search the language field (stems, compound parts).
- Upper case AND / OR / NOT are ignored by default (`BooleanOperators`); the raw query (search statistics) is never
  changed.
- Configurable limits and boosts (`ToolboxOptions`); synonym loading with cache and retries.
- CMS edit UI search providers for pages, media and blocks fixed for CMS 11 and CMS 12.
- Alloy test sites for CMS 11 and CMS 12, 250+ integration tests against a live index, product search demo with facets.

## 1.x - 2.x

Released as `EPiServer.Labs.Find.Toolbox` from https://github.com/episerver/EPiServer.Labs.Find.Toolbox.
