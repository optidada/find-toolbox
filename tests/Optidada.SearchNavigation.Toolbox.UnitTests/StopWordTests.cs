using System.Linq;
using EPiServer.Find;
using Optidada.SearchNavigation.Toolbox.Synonyms;
using Xunit;
using static Optidada.SearchNavigation.Toolbox.UnitTests.TestSearch;

namespace Optidada.SearchNavigation.Toolbox.UnitTests
{
    /// <summary>MinimumShouldMatch() does not count filler words (the, with) in the search's language.</summary>
    [Collection("ToolboxOptions")]
    public class StopWordTests
    {
        private static readonly SynonymService Synonyms = SynonymServiceWith(("tv", "television", true), ("bed and breakfast", "hotel", false));

        private static string[] Queries(ISearch search) => QueryStrings(QueryJson(search)).Select(q => (string)q["query"]).ToArray();

        [Theory]
        [InlineData("the northwind tv", "northwind (tv OR television)")]
        [InlineData("The northwind TV", "northwind (TV OR television)")]
        [InlineData("kids headphones with microphone", "kids headphones microphone")]
        [InlineData("the tv", "(tv OR television)")]
        [InlineData("the", "the")]                                    // nothing else to search for
        [InlineData("for the", "for the")]
        [InlineData("vitamin a", "vitamin a")]                        // a letter at the end is part of the name
        [InlineData("\"the who\" with tickets", "\"the who\" tickets")]
        [InlineData("a bed and breakfast", "((bed AND and AND breakfast) OR hotel)")]
        [InlineData("tv without stand", "(tv OR television) without stand")]
        public void Filler_words_are_left_out_in_any_call_order(string query, string expected)
        {
            var search = TestSearch.Client.Search<Doc>(Language.English).For(query);

            Assert.Equal(expected, Queries(search.MinimumShouldMatch("2<-25%").UsingSynonymsImproved(Synonyms))[0]);
            Assert.Equal(expected, Queries(search.UsingSynonymsImproved(Synonyms).MinimumShouldMatch("2<-25%"))[0]);
        }

        [Fact]
        public void Without_synonyms()
            => Assert.Equal("northwind tv", Queries(TestSearch.Client.Search<Doc>(Language.English).For("the northwind tv").MinimumShouldMatch("100%")).Single());

        [Fact]
        public void One_word_left_sends_no_minimum_should_match()
        {
            var query = QueryStrings(QueryJson(TestSearch.Client.Search<Doc>(Language.English).For("the camera").UsingSynonymsImproved(Synonyms).MinimumShouldMatch("2"))).Single();

            Assert.Equal("camera", (string)query["query"]);
            Assert.Null(query["minimum_should_match"]);
        }

        [Theory]
        [InlineData("the northwind camera", "northwind~ camera~")]
        [InlineData("the camera", "camera~")]
        [InlineData("cameras with lenses for kids", "cameras~ lenses~ kids~")] // filler words take no place among the three words
        public void Fuzzy_leaves_them_out_too(string query, string expected)
        {
            var search = TestSearch.Client.Search<Doc>(Language.English).For(query).MinimumShouldMatch("2<-25%");

            Assert.Equal(expected, Queries(search.FuzzyMatch(x => x.Title))[1]);
            Assert.Equal(expected, Queries(search.UsingSynonymsImproved(Synonyms).FuzzyMatch(x => x.Title))[1]);
        }

        [Fact]
        public void The_phrase_boost_keeps_the_whole_text()
        {
            var query = QueryJson(TestSearch.Client.Search<Doc>(Language.English).For("the northwind camera").UsingSynonymsImproved(Synonyms).MinimumShouldMatch("100%").UsingRelevanceImproved(x => x.Title));

            Assert.Equal("the northwind camera", (string)query.SelectTokens("$..match_phrase.*.query").First());
        }

        [Fact]
        public void The_list_follows_the_language_of_the_search()
        {
            string Main(Language language, string text) => Queries(TestSearch.Client.Search<Doc>(language).For(text).MinimumShouldMatch("100%")).Single();

            Assert.Equal("kopp kaffe", Main(Language.Swedish, "en kopp med kaffe"));
            Assert.Equal("the kopp", Main(Language.Swedish, "the kopp"));
            Assert.Equal("the northwind", Main(Language.None, "the northwind"));
            Assert.Equal("the northwind", Queries(For("the northwind").MinimumShouldMatch("100%")).Single());
        }

        [Fact]
        public void Only_with_minimum_should_match_and_when_the_option_is_on()
        {
            Assert.Equal("the northwind", Queries(TestSearch.Client.Search<Doc>(Language.English).For("the northwind").UsingSynonymsImproved(Synonyms)).Single());

            using (ToolboxOptions.Override(new ToolboxOptions { IgnoreStopWords = false }))
            {
                Assert.Equal("the northwind", Queries(TestSearch.Client.Search<Doc>(Language.English).For("the northwind").MinimumShouldMatch("100%")).Single());
            }
        }
    }
}
