using System;
using System.Collections.Generic;
using System.Linq;
using ToolboxTestHarness.ProductDemo;
#if NETFRAMEWORK
using AlloyCms11.Models.ViewModels;
#else
using AlloyCms12.Models.ViewModels;
#endif

namespace ToolboxTestHarness.SearchDemo
{
    /// <summary>
    /// The query string of a search demo page. Settings are null unless the visitor changed them in the demo panel:
    /// the page's own settings apply then.
    /// </summary>
    public class SearchDemoQuery
    {
        public string Q { get; set; }
        public List<string> Category { get; set; } = new List<string>();
        public List<string> Brand { get; set; } = new List<string>();
        public List<string> Color { get; set; } = new List<string>();
        public List<string> Price { get; set; } = new List<string>();
        public string Sort { get; set; }
        public int? P { get; set; }

        public string Engine { get; set; }
        public string Lang { get; set; }
        public string Msm { get; set; }
        public bool? Synonyms { get; set; }
        public bool? Relevance { get; set; }
        public bool? Fuzzy { get; set; }
        public bool? Wildcard { get; set; }
        public bool? Popularity { get; set; }

        /// <summary>Bypass caches (tests). Not kept in the links.</summary>
        public bool NoCache { get; set; }
    }

    public class DemoLink
    {
        public string Label { get; set; }
        public string Url { get; set; }
        public string Hint { get; set; }
        public bool Selected { get; set; }
    }

    public class DemoFacetValue : DemoLink
    {
        public int Count { get; set; }
    }

    public class DemoFacet
    {
        public string Label { get; set; }
        public List<DemoFacetValue> Values { get; set; }
    }

    public class DemoComparison : DemoLink
    {
        public int Total { get; set; }
        public List<string> TopHits { get; set; }
    }

    /// <summary>Everything the view shows, links included, so the CMS 11 and CMS 12 views stay plain markup.</summary>
    public class SearchDemoViewModel : PageViewModel<SearchDemoPage>
    {
        private static readonly string[] FacetNames = { "category", "brand", "color", "price" };
        private readonly List<KeyValuePair<string, string>> _state;

        public SearchDemoViewModel(SearchDemoPage currentPage, SearchDemoQuery query, ProductSearchRequest request, ProductSearchResult result)
            : base(currentPage)
        {
            Request = request;
            Result = result;
            _state = State(query, request, currentPage.ShowDemoPanel);
            PageCount = Math.Min(100, (int)Math.Ceiling(result.Total / (double)request.PageSize));
        }

        public ProductSearchRequest Request { get; }
        public ProductSearchResult Result { get; }
        public int PageCount { get; }

        /// <summary>The demo products have not been seeded and no product root is set.</summary>
        public bool NeedsSeed { get; set; }

        /// <summary>The same search with the toolbox and with plain Find; empty without a search text or demo panel.</summary>
        public List<DemoComparison> Comparison { get; set; } = new List<DemoComparison>();

        /// <summary>A new search keeps the sorting and demo settings, but clears the facets and starts on page 1.</summary>
        public List<KeyValuePair<string, string>> HiddenFields => _state.Where(s => s.Key != "q" && !FacetNames.Contains(s.Key)).ToList();

        public List<DemoFacet> Facets => FacetNames.Where(Result.Facets.ContainsKey).Select(name => new DemoFacet
        {
            Label = char.ToUpperInvariant(name[0]) + name.Substring(1),
            Values = (name == "price"
                    ? ProductDataset.PriceRangeKeys
                    : Result.Facets[name].Keys.OrderBy(k => k, StringComparer.CurrentCulture).ToList())
                .Select(value => new DemoFacetValue
                {
                    Label = Label(name, value),
                    Count = Result.Facets[name].TryGetValue(value, out var count) ? count : 0,
                    Selected = IsSelected(name, value),
                    Url = ToggleUrl(name, value),
                })
                .Where(v => v.Count > 0 || v.Selected)
                .ToList(),
        }).Where(f => f.Values.Count > 0).ToList();

        /// <summary>The selected facet values; the links remove them.</summary>
        public List<DemoLink> ActiveFilters => _state.Where(s => FacetNames.Contains(s.Key))
            .Select(s => new DemoLink { Label = Label(s.Key, s.Value), Url = ToggleUrl(s.Key, s.Value) })
            .ToList();

        public string ClearFiltersUrl => Url(_state.Where(s => !FacetNames.Contains(s.Key)));

        public List<DemoLink> SortOptions => new List<DemoLink>
        {
            Setting("sort", null, "Relevance", Request.Sort == "relevance"),
            Setting("sort", "price-asc", "Lowest price", Request.Sort == "price-asc"),
            Setting("sort", "price-desc", "Highest price", Request.Sort == "price-desc"),
            Setting("sort", "name", "Name", Request.Sort == "name"),
        };

        public List<DemoLink> Pages => Enumerable.Range(1, PageCount)
            .Select(p => new DemoLink { Label = p.ToString(), Url = Url(_state.Concat(new[] { Pair("p", p.ToString()) })), Selected = p == Request.P })
            .ToList();

        public List<DemoLink> Examples => Request.Lang == "sv"
            ? new List<DemoLink>
            {
                Example("kopp", "finds Kaffekopp: compound words are split"),
                Example("koppar", "plural"),
                Example("masskin", "typo inside a compound word"),
            }
            : new List<DemoLink>
            {
                Example("fabrikam laptop", "synonym: also finds the ones called notebook"),
                Example("mobile phone", "two-word synonym: smartphone"),
                Example("notebooks", "plural of a synonym"),
                Example("fabrikam camra", "typo"),
                Example("cam", "partial word"),
            };

        public List<DemoLink> Engines => new List<DemoLink>
        {
            Setting("engine", null, "With the toolbox", Request.Engine == "toolbox"),
            Setting("engine", "find", "Without it (any word)", Request.Engine == "find"),
            Setting("engine", "find-and", "Without it (all words)", Request.Engine == "find-and"),
        };

        public List<DemoLink> Languages => new List<DemoLink>
        {
            Setting("lang", "en", "English products", Request.Lang == "en"),
            Setting("lang", "sv", "Swedish products", Request.Lang == "sv"),
        };

        public List<DemoLink> MatchOptions => MinimumShouldMatchSelectionFactory.Options
            .Select(o => Setting("msm", o.Key, o.Value, (Request.Msm ?? MinimumShouldMatchSelectionFactory.AnyWord) == o.Key))
            .ToList();

        /// <summary>On/off switches; the links flip them.</summary>
        public List<DemoLink> Switches => new List<DemoLink>
        {
            Switch("synonyms", "Synonyms", Request.Synonyms),
            Switch("relevance", "Improved relevance", Request.Relevance),
            Switch("fuzzy", "Typos", Request.Fuzzy),
            Switch("wildcard", "Partial words", Request.Wildcard),
            Switch("popularity", "Popularity", Request.Popularity),
        };

        public string EngineUrl(string engine) => Setting("engine", engine == "toolbox" ? null : engine, null, false).Url;

        private DemoLink Switch(string name, string label, bool on) => Setting(name, on ? "false" : "true", label, on);

        private DemoLink Setting(string name, string value, string label, bool selected)
        {
            var state = _state.Where(s => s.Key != name && !(name == "lang" && FacetNames.Contains(s.Key)));
            return new DemoLink { Label = label, Selected = selected, Url = Url(value == null ? state : state.Concat(new[] { Pair(name, value) })) };
        }

        private DemoLink Example(string q, string hint) => new DemoLink { Label = q, Hint = hint, Url = Url(new[] { Pair("q", q) }.Concat(HiddenFields)) };

        private bool IsSelected(string facet, string value) => _state.Any(s => s.Key == facet && s.Value == value);

        private string ToggleUrl(string facet, string value) => Url(IsSelected(facet, value)
            ? _state.Where(s => !(s.Key == facet && s.Value == value))
            : _state.Concat(new[] { Pair(facet, value) }));

        private static string Label(string facet, string value)
        {
            if (facet != "price") return value;
            var range = ProductDataset.PriceRanges.First(r => r.Key == value);
            return range.From == null ? "Under $" + range.To : range.To == null ? "$" + range.From + " and up" : "$" + range.From + " - $" + range.To;
        }

        /// <summary>The query string without the page number: every link except the pager goes back to page 1.</summary>
        private static List<KeyValuePair<string, string>> State(SearchDemoQuery query, ProductSearchRequest request, bool demoPanel)
        {
            var state = new List<KeyValuePair<string, string>> { Pair("q", query.Q) };
            state.AddRange(query.Category.Select(v => Pair("category", v)));
            state.AddRange(query.Brand.Select(v => Pair("brand", v)));
            state.AddRange(query.Color.Select(v => Pair("color", v)));
            // from the request: without unknown price ranges
            state.AddRange(request.Price.Select(v => Pair("price", v)));
            state.Add(Pair("sort", query.Sort));
            if (demoPanel)
            {
                state.Add(Pair("engine", query.Engine));
                state.Add(Pair("lang", query.Lang));
                state.Add(Pair("msm", query.Msm));
                state.Add(Pair("synonyms", Text(query.Synonyms)));
                state.Add(Pair("relevance", Text(query.Relevance)));
                state.Add(Pair("fuzzy", Text(query.Fuzzy)));
                state.Add(Pair("wildcard", Text(query.Wildcard)));
                state.Add(Pair("popularity", Text(query.Popularity)));
            }

            return state.Where(s => !string.IsNullOrEmpty(s.Value)).ToList();
        }

        private static string Text(bool? value) => value == null ? null : value.Value ? "true" : "false";

        private static KeyValuePair<string, string> Pair(string key, string value) => new KeyValuePair<string, string>(key, value);

        private static string Url(IEnumerable<KeyValuePair<string, string>> state)
            => "?" + string.Join("&", state.Select(s => s.Key + "=" + Uri.EscapeDataString(s.Value)));
    }
}
