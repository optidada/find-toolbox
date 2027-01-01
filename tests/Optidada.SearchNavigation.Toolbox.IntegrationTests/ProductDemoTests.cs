using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using ToolboxTestHarness.ProductDemo;
using Xunit;
using Xunit.Abstractions;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>
    /// The faceted product search demo (/product-demo): hits and facet counts must agree, also with synonyms, typos and
    /// multi-select facets (each facet is counted with the filters of the OTHER facets).
    /// </summary>
    public class ProductDemoTests
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        private readonly ITestOutputHelper _output;

        public ProductDemoTests(ITestOutputHelper output) => _output = output;

        public static IEnumerable<object[]> Sites() => SiteClient.Sites.Select(s => new object[] { s });

        private async Task<ProductSearchResult> Search(string site, string query)
        {
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");

            var url = SiteClient.GetUrl(site).TrimEnd('/') + "/toolbox-test/products?nocache=true&" + query;
            var result = JsonSerializer.Deserialize<ProductSearchResult>(await Http.GetStringAsync(url), JsonOptions);
            _output.WriteLine($"{site} {query}: {result.Total} hits: {string.Join(", ", result.Hits.Select(h => h.Name))}");
            foreach (var facet in result.Facets)
            {
                _output.WriteLine($"  {facet.Key}: {string.Join(", ", facet.Value.Select(v => v.Key + "=" + v.Value))}");
            }
            return result;
        }

        private static string Q(string q) => "q=" + Uri.EscapeDataString(q);

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Facet_counts_add_up_to_the_number_of_products(string site)
        {
            foreach (var query in new[] { "", Q("laptop"), Q("tv"), Q("fabrikam camera"), Q("smartphone") })
            {
                var result = await Search(site, query);

                Assert.True(result.Total > 0, query);
                foreach (var facet in new[] { "category", "brand", "color", "price" })
                {
                    // every product has exactly one value per facet
                    Assert.Equal(result.Total, result.Facets[facet].Values.Sum());
                }
            }
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task BoostByFieldValue_multiplies_the_score_and_keeps_the_hits(string site)
        {
            var modifiers = new Dictionary<string, Func<double, double>>
            {
                ["None"] = v => v, ["Log"] = Math.Log10, ["Log1p"] = v => Math.Log10(v + 1), ["Log2p"] = v => Math.Log10(v + 2),
                ["Ln"] = v => Math.Log(v), ["Ln1p"] = v => Math.Log(v + 1), ["Ln2p"] = v => Math.Log(v + 2),
                ["Square"] = v => v * v, ["Sqrt"] = Math.Sqrt, ["Reciprocal"] = v => 1 / v,
            };

            // No query: every product has the same score before the boost
            var browse = await Search(site, "");
            foreach (var modifier in modifiers)
            {
                var boosted = await Search(site, "priceBoost=" + modifier.Key + "&pageSize=100");

                Assert.Equal(browse.Total, boosted.Total);
                var ratios = boosted.Hits.Select(h => h.Score / modifier.Value(h.Price)).ToList();
                Assert.True(ratios.Max() / ratios.Min() < 1.001, $"{modifier.Key}: score / expected boost differs: {ratios.Min()} - {ratios.Max()}");
            }

            // With a query and the whole toolbox chain: the same products, the most expensive one first
            var plain = await Search(site, Q("laptop"));
            var byPrice = await Search(site, Q("laptop") + "&priceBoost=Square");
            Assert.Equal(plain.Hits.Select(h => h.Name).OrderBy(n => n), byPrice.Hits.Select(h => h.Name).OrderBy(n => n));
            Assert.Equal(plain.Hits.Max(h => h.Price), byPrice.Hits[0].Price);
        }

        /// <summary>
        /// Narrowing hits that are already fetched must give the same answer as letting Find do it (more hits than the window).
        /// </summary>
        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Facets_sorting_and_paging_are_the_same_in_memory_and_in_find(string site)
        {
            var price = "price=" + Uri.EscapeDataString(ProductDataset.PriceRangeKeys.ElementAt(2));
            foreach (var query in new[] { "", "sort=name&p=2", "brand=Fabrikam", "brand=Fabrikam&brand=Contoso&color=Black", price + "&sort=name",
                                          Q("laptop") + "&color=Black", Q("laptop") + "&sort=price-desc", Q("fabrikam camera") + "&brand=Fabrikam&" + price,
                                          Q("tv") + "&brand=NoSuchBrand" })
            {
                var inMemory = await Search(site, query);
                var inFind = await Search(site, query + "&windowSize=5");

                Assert.Equal(inFind.Total, inMemory.Total);
                Assert.Equal(inFind.FacetTotals, inMemory.FacetTotals);
                Assert.Equal(inFind.Facets, inMemory.Facets);
                Assert.Equal(inFind.Hits.Count, inMemory.Hits.Count);
                if (query.Contains("sort=name") || inFind.Total <= 10)
                {
                    // Without a sort order, or with equal prices, Find does not define the order: compare the set
                    Assert.Equal(inFind.Hits.Select(h => h.Name).OrderBy(n => n), inMemory.Hits.Select(h => h.Name).OrderBy(n => n));
                }
            }
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Browsing_without_a_query_shows_all_products(string site)
        {
            var result = await Search(site, "");

            Assert.Equal(ProductDataset.Products.Length + ProductDataset.SwedishProducts.Length, result.Total);
            Assert.Equal(8, result.Facets["category"]["Laptops"]);
            Assert.Equal(ProductDataset.Products.Concat(ProductDataset.SwedishProducts).Count(p => p.Brand == "Fabrikam"), result.Facets["brand"]["Fabrikam"]);
        }

        [SkippableTheory]
        [InlineData("cms11", "laptop")]
        [InlineData("cms11", "notebook")]
        [InlineData("cms12", "laptop")]
        [InlineData("cms12", "notebook")]
        public async Task Synonyms_find_all_laptops_and_the_facets_follow(string site, string word)
        {
            var result = await Search(site, Q(word));

            Assert.Equal(8, result.Total);
            Assert.Equal(new Dictionary<string, int> { ["Laptops"] = 8 }, result.Facets["category"]);
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Filler_words_do_not_count(string site)
        {
            foreach (var (query, same) in new[] { ("the northwind tv", "northwind tv"), ("a tv from northwind", "northwind tv"), ("camera for kids", "kids camera"),
                                                  ("tailspin kids headphones with microphone", "tailspin kids headphones") })
            {
                var expected = (await Search(site, Q(same))).Hits.Select(h => h.Name).OrderBy(n => n).ToList();
                Assert.NotEmpty(expected);
                Assert.Equal(expected, (await Search(site, Q(query))).Hits.Select(h => h.Name).OrderBy(n => n));
            }
        }

        [SkippableTheory]
        [InlineData("cms11", "tv", 8)]
        [InlineData("cms11", "television", 8)]
        [InlineData("cms11", "mobile phone", 7)]   // the flip phone is neither a mobile phone nor a smartphone by name
        [InlineData("cms11", "smartphone", 7)]
        [InlineData("cms12", "tv", 8)]
        [InlineData("cms12", "television", 8)]
        [InlineData("cms12", "mobile phone", 7)]
        [InlineData("cms12", "smartphone", 7)]
        // plurals: synonyms are looked up by word stem (Snowball, the search language)
        [InlineData("cms11", "notebooks", 8)]
        [InlineData("cms11", "televisions", 8)]
        [InlineData("cms11", "smartphones", 7)]
        [InlineData("cms12", "notebooks", 8)]
        [InlineData("cms12", "televisions", 8)]
        [InlineData("cms12", "smartphones", 7)]
        public async Task Synonyms_in_both_directions(string site, string query, int expected)
        {
            var result = await Search(site, Q(query));

            Assert.Equal(expected, result.Total);
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Selecting_a_brand_keeps_the_other_brands_counts_and_narrows_the_other_facets(string site)
        {
            var result = await Search(site, Q("laptop") + "&brand=Fabrikam");

            Assert.Equal(2, result.Total);
            Assert.All(result.Hits, h => Assert.Equal("Fabrikam", h.Brand));

            // multi-select: the brand facet is counted without the brand filter
            Assert.Equal(8, result.Facets["brand"].Values.Sum());
            Assert.Equal(5, result.Facets["brand"].Count);

            // the other facets follow the brand filter
            Assert.Equal(2, result.Facets["color"].Values.Sum());
            Assert.Equal(2, result.Facets["price"].Values.Sum());

            // and the counts without selections are kept for "1 of 3"
            Assert.Equal(8, result.FacetTotals["color"].Values.Sum());
            Assert.Equal(8, result.FacetTotals["brand"].Values.Sum());
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Values_within_a_facet_are_ORed(string site)
        {
            var result = await Search(site, Q("laptop") + "&brand=Fabrikam&brand=Northwind");

            Assert.Equal(4, result.Total);
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Price_ranges_filter_and_count(string site)
        {
            var result = await Search(site, Q("laptop") + "&price=" + Uri.EscapeDataString("1000+"));

            Assert.Equal(ProductDataset.Products.Count(p => p.Category == "Laptops" && p.Price >= 1000), result.Total);
            Assert.All(result.Hits, h => Assert.True(h.Price >= 1000));
            Assert.Equal(8, result.Facets["price"].Values.Sum()); // price facet counted without the price filter
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Facets_are_ANDed(string site)
        {
            var result = await Search(site, "category=Cameras&color=Black");

            var expected = ProductDataset.Products.Where(p => p.Category == "Cameras" && p.Color == "Black").Select(p => p.Name).OrderBy(n => n);
            Assert.Equal(expected, result.Hits.Select(h => h.Name).OrderBy(n => n));
        }

        [SkippableTheory]
        [InlineData("cms11", "ait laptop 13", "Northwind Air Laptop 13")]     // typo in a three letter word
        [InlineData("cms11", "fabrikam camra", "Fabrikam Action Camera 4K")]
        [InlineData("cms12", "ait laptop 13", "Northwind Air Laptop 13")]
        [InlineData("cms12", "fabrikam camra", "Fabrikam Action Camera 4K")]
        public async Task Typos_are_forgiven(string site, string query, string expected)
        {
            var result = await Search(site, Q(query));

            Assert.Contains(expected, result.Hits.Select(h => h.Name));
        }

        // --- Swedish: Find's Swedish analyzer decompounds (and stems) at index time on the .sv fields. Searching with
        //     Language.Swedish finds parts of compound words - the main query and, since 3.0, FuzzyMatch/WildcardMatch
        //     search the language field too. With Language.English (no decompounding) the parts are not found.

        [SkippableTheory]
        [InlineData("cms11", "kopp", "Kaffekopp i porslin")]
        [InlineData("cms11", "väska", "Datorväska 15 tum")]
        [InlineData("cms11", "maskin", "Diskmaskin integrerad")]
        [InlineData("cms11", "maskin", "Tvättmaskin 8 kg")]
        [InlineData("cms11", "lampa", "Skrivbordslampa LED")]
        [InlineData("cms12", "kopp", "Kaffekopp i porslin")]
        [InlineData("cms12", "väska", "Datorväska 15 tum")]
        [InlineData("cms12", "maskin", "Diskmaskin integrerad")]
        [InlineData("cms12", "maskin", "Tvättmaskin 8 kg")]
        [InlineData("cms12", "lampa", "Skrivbordslampa LED")]
        public async Task Swedish_finds_parts_of_compound_words_English_does_not(string site, string part, string compound)
        {
            var swedish = await Search(site, Q(part) + "&lang=sv");
            var english = await Search(site, Q(part) + "&lang=en");

            Assert.Contains(compound, swedish.Hits.Select(h => h.Name));
            Assert.DoesNotContain(compound, english.Hits.Select(h => h.Name));
        }

        [SkippableTheory]
        [InlineData("cms11", "masskin", "Diskmaskin integrerad")]   // typo in a compound part
        [InlineData("cms11", "lamap", "Skrivbordslampa LED")]
        [InlineData("cms11", "väskor", "Datorväska 15 tum")]        // plural of a compound part
        [InlineData("cms12", "masskin", "Diskmaskin integrerad")]
        [InlineData("cms12", "lamap", "Skrivbordslampa LED")]
        [InlineData("cms12", "väskor", "Datorväska 15 tum")]
        public async Task Fuzzy_on_the_language_field_forgives_typos_in_compound_parts(string site, string query, string expected)
        {
            var withLanguageField = await Search(site, Q(query) + "&lang=sv");
            var withoutLanguageField = await Search(site, Q(query) + "&lang=sv&fuzzyLanguageField=false");

            Assert.Contains(expected, withLanguageField.Hits.Select(h => h.Name));
            Assert.DoesNotContain(expected, withoutLanguageField.Hits.Select(h => h.Name));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Swedish_stems_plurals_of_compound_parts(string site)
        {
            var result = await Search(site, Q("koppar") + "&lang=sv");

            Assert.Contains("Kaffekopp i porslin", result.Hits.Select(h => h.Name));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Color_in_the_query_combines_with_synonyms(string site)
        {
            var phones = await Search(site, Q("black mobile phone"));
            var laptops = await Search(site, Q("black laptop"));

            Assert.Equal(new[] { "Contoso Smartphone X", "Litware Rugged Mobile Phone", "Northwind Mobile Phone Classic" }, phones.Hits.Select(h => h.Name).OrderBy(n => n));
            Assert.NotEmpty(laptops.Hits);
            Assert.All(laptops.Hits, h => Assert.Equal("Black Laptops", h.Color + " " + h.Category));
        }

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Swedish_characters_work(string site)
        {
            var result = await Search(site, Q("hörlurar") + "&lang=sv");

            Assert.Contains("Trådlösa hörlurar", result.Hits.Select(h => h.Name));
        }
    }
}
