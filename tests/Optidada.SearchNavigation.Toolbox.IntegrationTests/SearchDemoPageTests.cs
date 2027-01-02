using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>The "Search demo" CMS page (/en/search-demo/, created by the seed) as rendered to a visitor.</summary>
    public class SearchDemoPageTests
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

        public static IEnumerable<object[]> Sites() => SiteClient.Sites.Select(s => new object[] { s });

        /// <summary>Uncached: the site and the CDN in front of Find each keep answers for a minute, also those from before the seed.</summary>
        private static async Task<string> Get(string site, string query)
        {
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");
            return WebUtility.HtmlDecode(await Http.GetStringAsync(SiteClient.GetUrl(site).TrimEnd('/') + "/en/search-demo/" + query + (query.Contains("?") ? "&" : "?") + "nocache=true"));
        }

        private static List<string> Hits(string html) => Regex.Matches(html, "class=\"sd-hit\">\\s*<div>\\s*<h3>(.*?)</h3>").Cast<Match>().Select(m => m.Groups[1].Value).ToList();

        private static List<int> Prices(string html) => Regex.Matches(html, "class=\"sd-price\">\\$([^<]*)<").Cast<Match>()
            .Select(m => int.Parse(Regex.Replace(m.Groups[1].Value, "\\D", ""))).ToList();

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Finds_synonyms_and_shows_facets_and_the_comparison(string site)
        {
            var html = await Get(site, "?q=fabrikam+laptop");

            Assert.Equal(new[] { "Fabrikam Convertible Notebook", "Fabrikam Pro Notebook 16" }, Hits(html).OrderBy(h => h));
            Assert.Contains("aria-label=\"Filters\"", html);
            Assert.Contains("Without it (all words)", html);
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Facet_narrows_the_hits(string site)
        {
            var html = await Get(site, "?q=laptop&brand=Fabrikam");

            Assert.NotEmpty(Hits(html));
            Assert.All(Hits(html), h => Assert.StartsWith("Fabrikam", h));
            Assert.Contains("Remove filter Fabrikam", html);
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Pages_do_not_overlap(string site)
        {
            var first = Hits(await Get(site, "?sort=name"));
            var second = Hits(await Get(site, "?sort=name&p=2"));

            Assert.Equal(10, first.Count);
            Assert.Equal(10, second.Count);
            Assert.Empty(first.Intersect(second));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Sorts_by_price(string site)
        {
            var prices = Prices(await Get(site, "?sort=price-asc"));

            Assert.Equal(10, prices.Count);
            Assert.Equal(prices.OrderBy(p => p), prices);
        }

        private static List<int> Popularity(string html) => Regex.Matches(html, "Popularity (\\d+)</p>").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Popularity_ranks_popular_products_first_and_is_off_by_default(string site)
        {
            // Without a search text every product is equally relevant
            var browse = Popularity(await Get(site, "?popularity=true"));
            Assert.Equal(10, browse.Count);
            Assert.Equal(browse.OrderByDescending(p => p), browse);
            Assert.Equal(94, browse[0]);

            var plain = await Get(site, "?q=headphones");
            var boosted = await Get(site, "?q=headphones&popularity=true");
            Assert.DoesNotContain("BoostByFieldValue", plain);
            Assert.Contains(".BoostByFieldValue(x => x.Popularity)", boosted);
            Assert.Equal(Hits(plain).OrderBy(h => h), Hits(boosted).OrderBy(h => h));
            Assert.Equal("Fabrikam Noise Cancelling Headphones", Hits(boosted)[0]);

            // Plain Find, for comparison, is never boosted
            Assert.DoesNotContain("function_score", await Get(site, "?popularity=true&engine=find"));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Switches_and_unknown_values_in_the_url_are_handled(string site)
        {
            Assert.Empty(Hits(await Get(site, "?q=headphnes&fuzzy=false")));
            Assert.NotEmpty(Hits(await Get(site, "?q=headphnes")));
            Assert.NotEmpty(Hits(await Get(site, "?q=laptop&price=bogus&sort=bogus&msm=bogus&engine=bogus&lang=bogus&p=-3")));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Swedish_products(string site)
            => Assert.Contains("Kaffekopp i porslin", Hits(await Get(site, "?q=kopp&lang=sv")));
    }
}
