using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using EPiServer.Find;
using Newtonsoft.Json.Linq;
using Xunit;
using static Optidada.SearchNavigation.Toolbox.UnitTests.TestSearch;

namespace Optidada.SearchNavigation.Toolbox.UnitTests
{
    [Collection("ToolboxOptions")]
    public class FieldValueBoostTests
    {
        public class Product : Doc
        {
            public double Rating { get; set; }
            public int? Sales { get; set; }
            public DateTime Created { get; set; }
            public DayOfWeek Day { get; set; }
        }

        private static IQueriedSearch<Product> ForProduct(string query) => TestSearch.Client.Search<Product>().For(query);

        [Fact]
        public void Wraps_the_query_in_function_score()
        {
            var query = QueryJson(ForProduct("tv").BoostByFieldValue(x => x.Rating, 1.5, FieldValueModifier.Log1p));

            var expected = JObject.Parse(@"{
                'filter': { 'exists': { 'field': 'Rating$$number' } },
                'field_value_factor': { 'field': 'Rating$$number', 'factor': 1.5, 'modifier': 'log1p' } }");
            var score = query["function_score"];
            Assert.Equal("tv", (string)score["query"]["query_string"]["query"]);
            Assert.Equal("multiply", (string)score["boost_mode"]);
            Assert.Equal("multiply", (string)score["score_mode"]);
            Assert.True(JToken.DeepEquals(expected, Assert.Single(score["functions"])), score.ToString());
        }

        [Fact]
        public void Works_without_For()
        {
            var query = QueryJson(TestSearch.Client.Search<Product>().BoostByFieldValue(x => x.Rating));

            Assert.NotNull(query["function_score"]["query"]["match_all"]);
            Assert.Equal("ln2p", (string)query.SelectToken("$..modifier"));
        }

        [Fact]
        public void Several_fields_share_one_function_score()
        {
            var query = QueryJson(ForProduct("tv").BoostByFieldValue(x => x.Rating).BoostByFieldValue(x => x.Sales));

            Assert.Single(query.SelectTokens("$..function_score"));
            // Whole numbers: Sales$$number in Find 13, Sales$$long in Find 17
            Assert.Equal(new[] { "Rating", "Sales" },
                query.SelectTokens("$..field_value_factor.field").Select(f => ((string)f).Split('$')[0]));
        }

#if NETFRAMEWORK // Find 17 parses filter expressions with a cache that only exists in a running site
        [Fact]
        public void Combines_with_BoostMatching_in_any_order()
        {
            var after = QueryJson(ForProduct("tv").BoostMatching(x => x.Title.Match("a"), 2).BoostByFieldValue(x => x.Rating));
            var before = QueryJson(ForProduct("tv").BoostByFieldValue(x => x.Rating).BoostMatching(x => x.Title.Match("a"), 2));

            Assert.NotNull(after["function_score"]["query"]["custom_filters_score"]);
            Assert.NotNull(before["custom_filters_score"]["query"]["function_score"]);
        }
#endif

        [Fact]
        public void Same_request_before_and_after_the_other_extensions()
        {
            var first = ForProduct("episerver the find").BoostByFieldValue(x => x.Rating)
                .MinimumShouldMatch("2").UsingRelevanceImproved(x => x.Title).FuzzyMatch(x => x.Title);
            var last = ForProduct("episerver the find")
                .MinimumShouldMatch("2").UsingRelevanceImproved(x => x.Title).FuzzyMatch(x => x.Title).BoostByFieldValue(x => x.Rating);

            Assert.Equal(QueryJson(last).ToString(), QueryJson(first).ToString());
            Assert.NotNull(QueryJson(first)["function_score"]["query"]["bool"]);
        }

        [Fact]
        public void Factor_is_written_with_invariant_culture()
        {
            var culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("sv-SE");
                Assert.Equal(0.5, (double)QueryJson(ForProduct("tv").BoostByFieldValue(x => x.Rating, 0.5)).SelectToken("$..factor"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Fact]
        public void Rejects_what_Find_cannot_score()
        {
            Assert.Throws<ArgumentException>(() => ForProduct("tv").BoostByFieldValue(x => x.Title));
            Assert.Throws<ArgumentException>(() => ForProduct("tv").BoostByFieldValue(x => x.Created));
            Assert.Throws<ArgumentException>(() => ForProduct("tv").BoostByFieldValue(x => x.Day));
            Assert.Throws<ArgumentOutOfRangeException>(() => ForProduct("tv").BoostByFieldValue(x => x.Rating, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => ForProduct("tv").BoostByFieldValue(x => x.Rating, double.NaN));
        }
    }
}
