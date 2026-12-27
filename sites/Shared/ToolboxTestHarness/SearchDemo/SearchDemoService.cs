using EPiServer;
using EPiServer.Core;
using EPiServer.DataAccess;
using EPiServer.Find;
using EPiServer.Security;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using ToolboxTestHarness.ProductDemo;
#if NETFRAMEWORK
using AlloyContainer = AlloyCms11.Models.Pages.ContainerPage;
#else
using AlloyContainer = AlloyCms12.Models.Pages.ContainerPage;
#endif

namespace ToolboxTestHarness.SearchDemo
{
    /// <summary>
    /// Runs the search of a <see cref="SearchDemoPage"/>: page settings + query string => <see cref="ProductSearchRequest"/>.
    /// The Find query itself (toolbox chain, facets) is in <see cref="ProductSearchService"/>.
    /// </summary>
    public class SearchDemoService
    {
        public const string PageName = "Search demo";

        private readonly IContentRepository _contentRepository;
        private readonly ProductSearchService _products;

        public SearchDemoService(IContentRepository contentRepository, IClient client)
        {
            _contentRepository = contentRepository;
            _products = new ProductSearchService(contentRepository, client);
        }

        private static CultureInfo Culture => CultureInfo.GetCultureInfo(TestDataset.Language);

        /// <summary>Creates a search demo page below the start page, unless there already is one.</summary>
        public void EnsurePage()
        {
            if (_contentRepository.GetChildren<SearchDemoPage>(ContentReference.StartPage, Culture).Any())
            {
                return;
            }

            var page = _contentRepository.GetDefault<SearchDemoPage>(ContentReference.StartPage, Culture);
            page.Name = PageName;
            _contentRepository.Save(page, SaveAction.Publish, AccessLevel.NoAccess);
        }

        public async Task<SearchDemoViewModel> SearchAsync(SearchDemoPage page, SearchDemoQuery query)
        {
            var request = CreateRequest(page, query);
            var root = GetProductRoot(page, request.Lang);
            if (ContentReference.IsNullOrEmpty(root))
            {
                return new SearchDemoViewModel(page, query, request, new ProductSearchResult { Request = request }) { NeedsSeed = true };
            }

            var model = new SearchDemoViewModel(page, query, request, await _products.SearchAsync(request, root));
            if (page.ShowDemoPanel && !string.IsNullOrWhiteSpace(request.Q))
            {
                model.Comparison = await CompareAsync(model, root);
            }

            return model;
        }

        private static ProductSearchRequest CreateRequest(SearchDemoPage page, SearchDemoQuery query)
        {
            // Visitors can only override the page's settings through the demo panel
            var overrides = page.ShowDemoPanel ? query : new SearchDemoQuery();
            var pageLanguage = page.Language?.Name == ProductDataset.SwedishLanguage ? "sv" : "en";
            var msm = MinimumShouldMatchSelectionFactory.Options.Any(o => o.Key == overrides.Msm) ? overrides.Msm : page.MinimumShouldMatch;

            return new ProductSearchRequest
            {
                Q = query.Q,
                Category = query.Category,
                Brand = query.Brand,
                Color = query.Color,
                // Unknown price ranges in the URL are ignored
                Price = query.Price.Where(ProductDataset.PriceRangeKeys.Contains).ToList(),
                Sort = new[] { "price-asc", "price-desc", "name" }.Contains(query.Sort) ? query.Sort : "relevance",
                P = System.Math.Max(1, System.Math.Min(100, query.P ?? 1)),
                PageSize = page.PageSize > 0 ? System.Math.Min(100, page.PageSize) : 10,
                Engine = new[] { "find", "find-and" }.Contains(overrides.Engine) ? overrides.Engine : "toolbox",
                Lang = new[] { "en", "sv" }.Contains(overrides.Lang) ? overrides.Lang : pageLanguage,
                Msm = msm == MinimumShouldMatchSelectionFactory.AnyWord ? null : msm,
                Synonyms = overrides.Synonyms ?? page.UseSynonyms,
                Relevance = overrides.Relevance ?? page.UseRelevance,
                Fuzzy = overrides.Fuzzy ?? page.UseFuzzy,
                Wildcard = overrides.Wildcard ?? page.UseWildcard,
            };
        }

        private ContentReference GetProductRoot(SearchDemoPage page, string language)
        {
            if (!ContentReference.IsNullOrEmpty(page.ProductRoot))
            {
                return page.ProductRoot;
            }

            var name = language == "sv" ? ProductDataset.SwedishContainerName : ProductDataset.ContainerName;
            return _contentRepository.GetChildren<AlloyContainer>(ContentReference.StartPage, Culture)
                                     .FirstOrDefault(c => c.Name == name)?.ContentLink;
        }

        /// <summary>The same search text and facets with each engine: number of hits and the first three.</summary>
        private async Task<List<DemoComparison>> CompareAsync(SearchDemoViewModel model, ContentReference root)
        {
            var comparison = new List<DemoComparison>();
            foreach (var engine in new[] { "toolbox", "find", "find-and" })
            {
                var current = model.Request;
                var result = await _products.SearchAsync(new ProductSearchRequest
                {
                    Q = current.Q, Category = current.Category, Brand = current.Brand, Color = current.Color, Price = current.Price,
                    Lang = current.Lang, Msm = current.Msm, Synonyms = current.Synonyms, Relevance = current.Relevance,
                    Fuzzy = current.Fuzzy, Wildcard = current.Wildcard, Engine = engine, PageSize = 3,
                }, root);

                comparison.Add(new DemoComparison
                {
                    Label = engine == "toolbox" ? "With the toolbox" : engine == "find" ? "Without it (any word)" : "Without it (all words)",
                    Url = model.EngineUrl(engine),
                    Selected = engine == current.Engine,
                    Total = result.Total,
                    TopHits = result.Hits.Select(h => h.Name).ToList(),
                });
            }

            return comparison;
        }
    }
}
