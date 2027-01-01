using EPiServer;
using EPiServer.Core;
using EPiServer.DataAccess;
using EPiServer.Find;
using EPiServer.Find.Api.Facets;
using EPiServer.Find.Api.Querying;
using EPiServer.Find.Api.Querying.Filters;
using EPiServer.Find.Api.Querying.Queries;
using EPiServer.Find.Cms;
using EPiServer.Find.Json;
using Optidada.SearchNavigation.Toolbox;
using EPiServer.Security;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace ToolboxTestHarness.ProductDemo
{
    /// <summary>
    /// Faceted product search with the Find Toolbox. Facet counts are computed per facet with the filters of all OTHER
    /// facets applied (multi-select facets): selecting a brand keeps the counts of the other brands, while the category,
    /// color and price counts narrow down.
    /// </summary>
    public class ProductSearchService
    {
        private readonly IContentRepository _contentRepository;
        private readonly IClient _client;

        public ProductSearchService(IContentRepository contentRepository, IClient client)
        {
            _contentRepository = contentRepository;
            _client = client;
        }

        private static CultureInfo Culture => CultureInfo.GetCultureInfo(TestDataset.Language);

        /// <summary>Idempotent: products are updated in place (stable IDs); returns the pages to index.</summary>
        public List<DemoProductPage> SeedProducts(ContentReference container) => SeedProducts(container, ProductDataset.Products, Culture);

        public List<DemoProductPage> SeedProducts(ContentReference container, ProductDataset.Product[] wanted, CultureInfo culture)
        {
            var existing = _contentRepository.GetChildren<DemoProductPage>(container, culture).ToList();

            foreach (var obsolete in _contentRepository.GetChildren<IContent>(container)
                                                        .Where(c => !(c is DemoProductPage p && wanted.Any(w => w.Name == p.Name)))
                                                        .ToList())
            {
                ContentIndexer.Instance.Delete(obsolete);
                _contentRepository.Delete(obsolete.ContentLink, true, AccessLevel.NoAccess);
            }

            var pages = new List<DemoProductPage>();
            foreach (var product in wanted)
            {
                var current = existing.FirstOrDefault(p => p.Name == product.Name);
                var page = current != null
                    ? (DemoProductPage)current.CreateWritableClone()
                    : _contentRepository.GetDefault<DemoProductPage>(container, culture);

                page.Name = product.Name;
                page.ProductCategory = product.Category;
                page.Brand = product.Brand;
                page.Color = product.Color;
                page.Price = product.Price;
                page.Popularity = product.Popularity;
                page.Description = product.Description;

                var reference = _contentRepository.Save(page, SaveAction.Publish | SaveAction.ForceCurrentVersion, AccessLevel.NoAccess);
                pages.Add(_contentRepository.Get<DemoProductPage>(reference.ToReferenceWithoutVersion(), culture));
            }

            return pages;
        }

        /// <summary>
        /// As few Find requests as possible:
        /// 1. The query without facet selections: its first <see cref="ProductSearchRequest.WindowSize"/> hits and all facet counts, cached.
        /// 2. When that is every hit there is, selecting facets, sorting and paging only narrow or reorder hits we already
        ///    have: done here, without Find.
        /// 3. Otherwise the hits, and the counts of each facet with a selection (with the filters of the OTHER facets), are
        ///    fetched in one MultiSearch. Find caches its searches separately and only sends those that are not cached.
        /// </summary>
        public async Task<ProductSearchResult> SearchAsync(ProductSearchRequest request, params ContentReference[] containers)
            => (await SearchAndCompareAsync(request, new string[0], 0, containers)).Result;

        /// <summary>
        /// <see cref="SearchAsync"/>, and the total and the first hits of the same search with other engines, in the same Find requests.
        /// </summary>
        public async Task<(ProductSearchResult Result, Dictionary<string, ProductSearchResult> Comparison)> SearchAndCompareAsync(
            ProductSearchRequest request, IReadOnlyCollection<string> engines, int compareHits, params ContentReference[] containers)
        {
            var containerId = containers.Select(c => c.ID.ToString(CultureInfo.InvariantCulture)).ToList();
            var chain = new List<string>();
            var allEngines = engines.Concat(new[] { request.Engine }).Distinct().ToList();
            var baseSearches = allEngines.ToDictionary(e => e, e => BaseSearch(request, e, containerId, e == request.Engine ? chain : new List<string>()));
            var allSelected = SelectedFilter(request, except: null);
            var selected = FacetNames.Where(f => Selected(request, f).Count > 0).ToList();
            var skip = (Math.Max(1, Math.Min(100, request.P)) - 1) * PageSize(request);

            var windowSize = Math.Max(1, Math.Min(1000, request.WindowSize));

            // 1. The first hits of every engine, without facet selections
            var first = new SearchBatch(_client);
            var windowSearches = allEngines.ToDictionary(e => e, e => Project(WithFacets(baseSearches[e], e == request.Engine ? FacetNames : new string[0]).Take(windowSize)));
            var windowIndexes = allEngines.ToDictionary(e => e, e => first.Add(Cache(windowSearches[e], request)));
            var firstResponses = await first.GetResultsAsync();
            var windows = allEngines.ToDictionary(e => e, e => firstResponses[windowIndexes[e]]);

            var window = windows[request.Engine];
            var windowHits = Hits(window);
            bool Complete(string engine) => windows[engine].TotalMatching <= windowSize;
            var countsInMemory = selected.Count == 0 || Complete(request.Engine);
            var hitsInMemory = Complete(request.Engine)
                               || (selected.Count == 0 && request.Sort == "relevance" && skip + PageSize(request) <= windowSize);

            // 3. What the first hits cannot answer
            var second = new SearchBatch(_client);
            int? hitsIndex = null;
            var countIndexes = new Dictionary<string, int>();
            if (!hitsInMemory || !countsInMemory)
            {
                // Facets without a selection have the same filters as the hits: counted in the same search
                hitsIndex = second.Add(Cache(Project(SortAndPage(WithFacets(Filtered(baseSearches[request.Engine], allSelected), countsInMemory ? new string[0] : FacetNames.Except(selected)), request)), request));
            }
            if (!countsInMemory && selected.Count > 1)
            {
                // With one selected facet, that facet's counts are the counts without selections
                foreach (var facet in selected)
                {
                    countIndexes[facet] = second.Add(Cache(Project(WithFacets(Filtered(baseSearches[request.Engine], SelectedFilter(request, except: facet)), new[] { facet }).Take(0)), request));
                }
            }
            var compareIndexes = engines.Where(e => selected.Count > 0 && !Complete(e))
                .ToDictionary(e => e, e => second.Add(Cache(Project(Filtered(baseSearches[e], allSelected).Take(compareHits)), request)));
            var responses = second.Count == 0 ? new List<SearchResults<ProductHit>>() : await second.GetResultsAsync();

            var result = new ProductSearchResult { Request = request, FacetTotals = Counts(window), QueryJson = QueryJson(windowSearches[request.Engine]) };
            if (hitsIndex != null)
            {
                result.Total = responses[hitsIndex.Value].TotalMatching;
                result.Hits = Hits(responses[hitsIndex.Value]);
            }
            else
            {
                var matching = windowHits.Where(h => MatchesSelection(h, request, except: null)).ToList();
                result.Total = selected.Count == 0 ? window.TotalMatching : matching.Count;
                result.Hits = Sorted(matching, request.Sort).Skip(skip).Take(PageSize(request)).ToList();
            }

            foreach (var facet in FacetNames)
            {
                Dictionary<string, int> current;
                if (selected.Count == 0 || (!countsInMemory && selected.Count == 1 && selected[0] == facet))
                {
                    current = result.FacetTotals[facet];
                }
                else if (countsInMemory)
                {
                    current = windowHits.Where(h => MatchesSelection(h, request, except: facet))
                        .GroupBy(h => FacetValue(h, facet)).Where(g => g.Key != null).ToDictionary(g => g.Key, g => g.Count());
                }
                else
                {
                    current = Counts(responses[countIndexes.TryGetValue(facet, out var index) ? index : hitsIndex.Value])[facet];
                }

                // Every value of the query stays listed, and so do selected values without hits
                result.Facets[facet] = result.FacetTotals[facet].Keys.Union(Selected(request, facet))
                    .ToDictionary(v => v, v => current.TryGetValue(v, out var count) ? count : 0);
            }

            chain.Add("// Find: " + Describe(first) + ", cached"
                      + (second.Count > 0 ? "; then " + Describe(second) + ", cached" : selected.Count > 0 || request.Sort != "relevance" || skip > 0 ? "; facets, sorting and paging done on its hits" : ""));
            result.ToolboxChain = string.Join(Environment.NewLine, chain);

            // The main query as sent (first query_string), to show what MinimumShouldMatch counts
            var main = string.IsNullOrEmpty(result.QueryJson) ? null : JObject.Parse(result.QueryJson).SelectTokens("$..query_string").FirstOrDefault();
            result.MainQuery = (string)main?["query"];
            result.MinimumShouldMatchSent = (string)main?["minimum_should_match"];

            return (result, engines.ToDictionary(e => e, e =>
            {
                if (compareIndexes.TryGetValue(e, out var index))
                {
                    return new ProductSearchResult { Request = request, Total = responses[index].TotalMatching, Hits = Hits(responses[index]) };
                }

                var matching = Hits(windows[e]).Where(h => MatchesSelection(h, request, except: null)).ToList();
                return new ProductSearchResult { Request = request, Total = selected.Count == 0 ? windows[e].TotalMatching : matching.Count, Hits = matching.Take(compareHits).ToList() };
            }));
        }

        private static readonly string[] FacetNames = { "category", "brand", "color", "price" };

        private static string Describe(SearchBatch batch) => batch.Count == 1 ? "1 search" : "1 MultiSearch with " + batch.Count + " searches";

        private static int PageSize(ProductSearchRequest request) => Math.Max(1, Math.Min(100, request.PageSize));

        private static string FacetValue(ProductHit hit, string facet)
            => facet == "category" ? hit.Category : facet == "brand" ? hit.Brand : facet == "color" ? hit.Color
             : ProductDataset.PriceRanges.Where(r => (r.From == null || hit.Price >= r.From) && (r.To == null || hit.Price < r.To)).Select(r => r.Key).FirstOrDefault();

        /// <summary>The same as <see cref="SelectedFilter"/>, for a hit that is already fetched.</summary>
        private static bool MatchesSelection(ProductHit hit, ProductSearchRequest request, string except)
            => FacetNames.Where(f => f != except && Selected(request, f).Count > 0).All(f => Selected(request, f).Contains(FacetValue(hit, f)));

        /// <summary>The same as <see cref="SortAndPage"/>; hits come in relevance order and OrderBy keeps that order for ties.</summary>
        private static IEnumerable<ProductHit> Sorted(IEnumerable<ProductHit> hits, string sort)
            => sort == "price-asc" ? hits.OrderBy(h => h.Price)
             : sort == "price-desc" ? hits.OrderByDescending(h => h.Price)
             : sort == "name" ? hits.OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
             : hits;

        /// <summary>Collects searches and sends them together: one as a normal search, several as a MultiSearch.</summary>
        private sealed class SearchBatch
        {
            private readonly IClient _client;
            private readonly List<ISearch<ProductHit>> _searches = new List<ISearch<ProductHit>>();

            public SearchBatch(IClient client) => _client = client;

            public int Count => _searches.Count;

            /// <summary>Returns the index of the search's result.</summary>
            public int Add(ISearch<ProductHit> search)
            {
                _searches.Add(search);
                return _searches.Count - 1;
            }

            public async Task<List<SearchResults<ProductHit>>> GetResultsAsync()
            {
                if (_searches.Count == 1)
                {
                    return new List<SearchResults<ProductHit>> { await GetResultAsync(_searches[0]) };
                }

                var multiSearch = _client.MultiSearch<ProductHit>();
                foreach (var search in _searches)
                {
                    multiSearch.Searches.Add(search);
                }

#if NETFRAMEWORK
                return multiSearch.GetResult().ToList();
#else
                return (await multiSearch.GetResultAsync()).ToList();
#endif
            }
        }

        private static ISearch<ProductHit> Project(ITypeSearch<DemoProductPage> search)
            => search.Select(x => new ProductHit { Name = x.Name, Category = x.ProductCategory, Brand = x.Brand, Color = x.Color, Price = x.Price, Popularity = x.Popularity, Description = x.Description });

        private static ITypeSearch<DemoProductPage> Filtered(ITypeSearch<DemoProductPage> search, Filter filter)
            => filter == null ? search : search.Filter(filter);

        private static ITypeSearch<DemoProductPage> SortAndPage(ITypeSearch<DemoProductPage> search, ProductSearchRequest request)
        {
            switch (request.Sort)
            {
                case "price-asc": search = search.OrderBy(x => x.Price); break;
                case "price-desc": search = search.OrderByDescending(x => x.Price); break;
                case "name": search = search.OrderBy(x => x.Name); break;
            }

            var size = PageSize(request);
            var page = Math.Max(1, Math.Min(100, request.P));
            return search.Skip((page - 1) * size).Take(size);
        }

        private static ITypeSearch<DemoProductPage> WithFacets(ITypeSearch<DemoProductPage> search, IEnumerable<string> facets)
        {
            foreach (var facet in facets)
            {
                switch (facet)
                {
                    case "category": search = search.TermsFacetFor(x => x.ProductCategory, f => f.Size = 20); break;
                    case "brand": search = search.TermsFacetFor(x => x.Brand, f => f.Size = 20); break;
                    case "color": search = search.TermsFacetFor(x => x.Color, f => f.Size = 20); break;
                    default: search = search.RangeFacetFor(x => x.Price, ProductDataset.PriceRanges.Select(r => new NumericRange(r.From, r.To)).ToArray()); break;
                }
            }

            return search;
        }

        /// <summary>Identical searches are served from the cache unless the caller needs fresh results (tests).</summary>
        private static ISearch<T> Cache<T>(ISearch<T> search, ProductSearchRequest request)
            => request.NoCache ? search : search.StaticallyCacheFor(TimeSpan.FromMinutes(1));

        private static List<ProductHit> Hits(SearchResults<ProductHit> response)
            => response.Hits.Select(h => { h.Document.Score = h.Score ?? 0; return h.Document; }).ToList();

        /// <summary>The facet counts in a response; facets that were not asked for are empty.</summary>
        private static Dictionary<string, Dictionary<string, int>> Counts(SearchResults<ProductHit> response)
        {
            var terms = (response.Facets ?? Enumerable.Empty<Facet>()).OfType<TermsFacet>().ToList();
            Dictionary<string, int> Terms(string field) => terms
                .Where(t => t.Name.StartsWith(field, StringComparison.OrdinalIgnoreCase))
                .SelectMany(t => t.Terms)
                .ToDictionary(t => t.Term, t => t.Count);

            return new Dictionary<string, Dictionary<string, int>>
            {
                ["category"] = Terms("ProductCategory"),
                ["brand"] = Terms("Brand"),
                ["color"] = Terms("Color"),
                ["price"] = Ranges(response),
            };
        }

        /// <summary>The selected facet values of all facets except <paramref name="except"/> (null = all), or null if none.</summary>
        private Filter SelectedFilter(ProductSearchRequest request, string except)
        {
            var filters = new List<Filter>();
            foreach (var facet in FacetNames.Where(f => f != except))
            {
                var selected = Selected(request, facet);
                if (selected.Count > 0)
                {
                    filters.Add(new OrFilter(selected.Select(v => ValueFilter(facet, v)).ToArray()));
                }
            }

            return filters.Count == 0 ? null : filters.Count == 1 ? filters[0] : new AndFilter(filters.ToArray());
        }

        private static List<string> Selected(ProductSearchRequest request, string facet)
            => facet == "category" ? request.Category : facet == "brand" ? request.Brand : facet == "color" ? request.Color : request.Price;

        private Filter ValueFilter(string facet, string value)
        {
            var builder = _client.BuildFilter<DemoProductPage>();
            switch (facet)
            {
                case "category": return builder.And(x => x.ProductCategory.Match(value));
                case "brand": return builder.And(x => x.Brand.Match(value));
                case "color": return builder.And(x => x.Color.Match(value));
                default:
                    var range = ProductDataset.PriceRanges.First(r => r.Key == value);
                    if (range.From == null) return builder.And(x => x.Price.LessThan(range.To.Value));
                    if (range.To == null) return builder.And(x => x.Price.GreaterThan(range.From.Value - 0.001));
                    return builder.And(x => x.Price.InRange(range.From.Value, range.To.Value - 0.001));
            }
        }

#if NETFRAMEWORK
        private static Task<SearchResults<T>> GetResultAsync<T>(ISearch<T> search) => Task.FromResult(search.GetResult());
#else
        private static Task<SearchResults<T>> GetResultAsync<T>(ISearch<T> search) => search.GetResultAsync();
#endif

        /// <summary>The query (with the toolbox) and the container filter, without facet filters.</summary>
        private ITypeSearch<DemoProductPage> BaseSearch(ProductSearchRequest request, string engine, List<string> containerId, List<string> chain)
        {
            var language = request.Lang == "sv" ? EPiServer.Find.Language.Swedish
                         : request.Lang == "none" ? EPiServer.Find.Language.None
                         : EPiServer.Find.Language.English;
            var languageName = request.Lang == "sv" ? "Language.Swedish" : request.Lang == "none" ? "Language.None" : "Language.English";

            ITypeSearch<DemoProductPage> search = _client.Search<DemoProductPage>(language);
            chain.Add("client.Search<DemoProductPage>(" + languageName + ")");

            if (!string.IsNullOrWhiteSpace(request.Q))
            {
                IQueriedSearch<DemoProductPage, QueryStringQuery> queried = search.For(request.Q)
                    .InField(x => x.Name, 5)
                    .InField(x => x.ProductCategory, 2)
                    .InField(x => x.Brand, 2)
                    .InField(x => x.Color, 2)
                    .InField(x => x.Description);
                chain.Add($"    .For(\"{request.Q}\")");
                chain.Add("    .InField(x => x.Name, 5).InField(x => x.ProductCategory, 2).InField(x => x.Brand, 2).InField(x => x.Color, 2).InField(x => x.Description)");

                if (engine == "find" || engine == "find-and")
                {
                    // Plain Find for comparison: same fields, built-in synonyms, default operator OR or AND
                    if (engine == "find-and")
                    {
                        queried = queried.WithAndAsDefaultOperator();
                        chain.Add("    .WithAndAsDefaultOperator()");
                    }

                    queried = queried.UsingSynonyms();
                    chain.Add("    .UsingSynonyms()   // Find's built-in synonyms");
                    search = queried;
                    chain.Add("    .Filter(selected facets) .TermsFacetFor(...) .RangeFacetFor(x => x.Price, ...)");
                    return Scope(search, request, containerId);
                }

                if (!string.IsNullOrWhiteSpace(request.Msm))
                {
                    queried = queried.MinimumShouldMatch(request.Msm);
                    chain.Add($"    .MinimumShouldMatch(\"{request.Msm}\")");
                }

                if (request.Synonyms)
                {
                    // Short cache so synonyms just added in the Find UI show up quickly in the demo
                    queried = queried.UsingSynonymsImproved(TimeSpan.FromSeconds(10));
                    chain.Add("    .UsingSynonymsImproved()");
                }

                if (request.Relevance)
                {
                    queried = queried.UsingRelevanceImproved(x => x.Name);
                    chain.Add("    .UsingRelevanceImproved(x => x.Name)");
                }

                if (request.Fuzzy)
                {
                    queried = queried.FuzzyMatch(x => x.Name);
                    chain.Add("    .FuzzyMatch(x => x.Name)");
                }

                if (request.Wildcard)
                {
                    queried = queried.WildcardMatch(x => x.Name);
                    chain.Add("    .WildcardMatch(x => x.Name)");
                }

                search = queried;
            }

            if (request.Popularity && engine == "toolbox")
            {
                search = search.BoostByFieldValue(x => x.Popularity);
                chain.Add("    .BoostByFieldValue(x => x.Popularity)");
            }

            if (Enum.TryParse<FieldValueModifier>(request.PriceBoost, true, out var modifier))
            {
                search = search.BoostByFieldValue(x => x.Price, modifier: modifier);
                chain.Add("    .BoostByFieldValue(x => x.Price, modifier: FieldValueModifier." + modifier + ")");
            }

            chain.Add("    .Filter(selected facets) .TermsFacetFor(...) .RangeFacetFor(x => x.Price, ...)");

            return Scope(search, request, containerId);
        }

        private static Dictionary<string, int> Ranges(IHasFacetResults result)
        {
            var facet = result.Facets?.OfType<NumericRangeFacet>().FirstOrDefault();
            var counts = new Dictionary<string, int>();
            foreach (var range in ProductDataset.PriceRanges)
            {
                var match = facet?.Ranges.FirstOrDefault(r => r.From == range.From && r.To == range.To);
                counts[range.Key] = match?.Count ?? 0;
            }

            return counts;
        }

        private static ITypeSearch<DemoProductPage> Scope(ITypeSearch<DemoProductPage> search, ProductSearchRequest request, List<string> containerIds)
        {
            search = search.Filter(x => x.Ancestors().In(containerIds));

            // Tests need the index as it is right now: the Find service sits behind a CDN, so make the request unique
            return request.NoCache ? search.Filter(x => !x.Name.Match("nocache-" + Guid.NewGuid().ToString("N"))) : search;
        }

        private static string QueryJson(ISearch search)
        {
            var context = new SearchContext();
            search.ApplyActions(context);
            var json = Serializer.Serialize(Serializer.CreateDefault(), context.RequestBody);
            return JObject.Parse(json)["query"]?.ToString(Newtonsoft.Json.Formatting.Indented);
        }
    }
}
