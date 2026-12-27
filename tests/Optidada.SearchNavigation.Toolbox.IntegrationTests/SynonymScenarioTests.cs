using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>
    /// Runs real searches against the seeded Alloy sites and asserts exactly which test pages are returned.
    /// Documents (see sites/Shared/ToolboxTestHarness/TestDataset.cs):
    ///   D1 Episerver Find is fast            D6 Pizza in New York
    ///   D2 Search &amp; Navigation from Episerver  D7 Best NYC pizza
    ///   D3 Find your way home                D8 York pizza recipes
    ///   D4 Episerver CMS editing             D9 New pizza menu
    ///   D5 Search tips for gardeners         D10 Color palette guide
    /// Synonyms: find => "search &amp; navigation", "new york" &lt;=> nyc, Colour => Color
    /// </summary>
    public class SynonymScenarioTests
    {
        private readonly ITestOutputHelper _output;

        public SynonymScenarioTests(ITestOutputHelper output) => _output = output;

        public class Scenario
        {
            public Scenario(string name, string q, string options, params string[] expected)
            {
                Name = name; Q = q; Options = options; Expected = expected;
            }

            public string Name { get; }
            public string Q { get; }
            /// <summary>Endpoint options, e.g. "mode=msm&amp;msm=100%".</summary>
            public string Options { get; }
            public string[] Expected { get; }

            public override string ToString() => Name;
        }

        public static readonly Scenario[] Scenarios =
        {
            // --- MinimumShouldMatch + synonyms: a synonym group counts as ONE clause
            new Scenario("msm 100%: term + synonym group", "episerver find", "mode=msm&msm=100%", "D1", "D2"),
            new Scenario("msm 100%: MinimumShouldMatch after UsingSynonymsImproved", "episerver find", "mode=msm&msm=100%&msmAfterSynonyms=true", "D1", "D2"),
            new Scenario("msm 2: two clauses both required", "episerver find", "mode=msm&msm=2", "D1", "D2"),
            new Scenario("msm 1: any clause", "episerver find", "mode=msm&msm=1", "D1", "D2", "D3", "D4"),
            new Scenario("msm 75%: 3 of 4 clauses, synonym group is one clause", "episerver find editing fast", "mode=msm&msm=75%", "D1"),
            new Scenario("msm 100%: query is a single synonym group", "find", "mode=msm&msm=100%", "D1", "D2", "D3"),
            new Scenario("msm 100%: without synonyms", "episerver find", "mode=msm&msm=100%&synonyms=false", "D1"),

            // --- AND / OR + synonyms
            new Scenario("and: term + synonym group", "episerver find", "mode=and", "D1", "D2"),
            new Scenario("and: single synonym group", "find", "mode=and", "D1", "D2", "D3"),
            new Scenario("or: synonym group needs all its terms (not D5 'search' alone)", "episerver find", "mode=or", "D1", "D2", "D3", "D4"),

            // --- Multi term phrases, bidirectional
            new Scenario("bidirectional: synonym -> phrase", "nyc pizza", "mode=msm&msm=100%", "D6", "D7"),
            new Scenario("bidirectional: phrase -> synonym", "new york pizza", "mode=msm&msm=100%", "D6", "D7"),
            new Scenario("phrase with msm 2<60%", "new york pizza", "mode=msm&msm=2<60%", "D6", "D7"),
            new Scenario("phrase alone", "new york", "mode=msm&msm=100%", "D6", "D7"),

            // --- Case insensitive synonyms
            new Scenario("mixed case synonym from the Find UI", "colour palette", "mode=msm&msm=100%", "D10"),

            // --- Customer report against the original toolbox: MinimumShouldMatch 2<67%, one way synonym X => Y,
            //     searching for X alone gave 0 hits (X and Y were both required; no document has both)
            new Scenario("customer report: 2<67%, one word with one way synonyms", "car", "mode=msm&msm=2<67%", "D11", "D12"),
            new Scenario("customer report: 2<67%, the synonym word itself", "automobile", "mode=msm&msm=2<67%", "D11"),
            new Scenario("customer report: 2<67%, one word with a multi word synonym", "find", "mode=msm&msm=2<67%", "D1", "D2", "D3"),
            new Scenario("customer report: 2<67%, synonym word + other word", "car insurance", "mode=msm&msm=2<67%", "D11"),
            new Scenario("one word with several synonyms, 2<67%: any of them", "car", "mode=msm&msm=2<67%", "D11", "D12"),
            new Scenario("one word with several synonyms, 100%: any of them", "car", "mode=msm&msm=100%", "D11", "D12"),
            new Scenario("one word with several synonyms + other word, 2<67%", "car maintenance", "mode=msm&msm=2<67%", "D12"),
            new Scenario("one word with several synonyms, AND", "car", "mode=and", "D11", "D12"),
            new Scenario("single word whose stem differs from the word, msm 100%", "insurance", "mode=msm&msm=100%", "D11"),
            new Scenario("single word whose stem differs, msm 100%, no synonyms", "automobile", "mode=msm&msm=100%&synonyms=false", "D11"),

            // --- README default and quoted phrases
            new Scenario("msm 2<-25% (README default): 4 clauses, one may be missing", "episerver find editing fast", "mode=msm&msm=2<-25%", "D1"),
            new Scenario("msm 2<-25% (README default): 2 clauses, both required", "episerver find", "mode=msm&msm=2<-25%", "D1", "D2"),
            new Scenario("quoted phrase gets its synonyms", "\"new york\" pizza", "mode=msm&msm=100%", "D6", "D7"),

            // --- Fuzzy and wildcard on their own must respect MinimumShouldMatch
            new Scenario("fuzzy: typo in a two word query, 100%", "episervr find", "mode=msm&msm=100%&fuzzy=true", "D1", "D2"),
            new Scenario("wildcard: partial words, 100%", "episerv fin", "mode=msm&msm=100%&wildcard=true", "D1"),
            new Scenario("wildcard: upper case partial words", "EPISERV FIN", "mode=msm&msm=100%&wildcard=true", "D1"),

            // --- Upper case AND / OR / NOT: ignored by default (plain words, all toolbox features) ...
            new Scenario("NOT ignored by default, full chain", "episerver NOT find", "mode=or&relevance=true&fuzzy=true&wildcard=true", "D1", "D2", "D3", "D4"),
            new Scenario("AND ignored by default: pasted upper case text, 100%", "EPISERVER AND FIND", "mode=msm&msm=100%", "D1", "D2"),
            //     ... or left to Find as operators with BooleanOperators = Respect, even with every extension on
            new Scenario("NOT respected: excludes, full chain", "episerver NOT find", "mode=or&relevance=true&fuzzy=true&wildcard=true&booleanOperators=respect", "D2", "D4"),

            // --- Full README chains must not loosen MinimumShouldMatch
            new Scenario("full chain: relevance + fuzzy + wildcard", "episerver find", "mode=msm&msm=100%&relevance=true&fuzzy=true&wildcard=true", "D1", "D2"),
            new Scenario("InField: Name + SearchText", "episerver find", "mode=msm&msm=100%&inFields=true", "D1", "D2"),
        };

        public static IEnumerable<object[]> Cases()
            => from site in SiteClient.Sites
               from unified in new[] { false, true }
               from scenario in Scenarios
               select new object[] { site, unified ? "unified" : "typed", scenario.Name };

        [SkippableTheory]
        [MemberData(nameof(Cases))]
        public async Task Returns_exactly_the_expected_pages(string site, string searchType, string scenarioName)
        {
            var scenario = Scenarios.Single(s => s.Name == scenarioName);
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");

            var parameters = Parse(scenario.Options);
            parameters["q"] = scenario.Q;
            parameters["unified"] = (searchType == "unified").ToString().ToLowerInvariant();

            var response = await client.SearchAsync(parameters);
            _output.WriteLine($"{site}/{searchType} '{scenario.Q}' {scenario.Options}");
            _output.WriteLine("hits:  " + string.Join(", ", response.Hits));
            _output.WriteLine("query: " + response.Query);

            Assert.Equal(scenario.Expected.OrderBy(k => k), response.Hits.OrderBy(k => k));
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Exact_phrase_match_ranks_first(string site)
        {
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");

            var response = await client.SearchAsync(new Dictionary<string, string>
            {
                ["q"] = "episerver find",
                ["mode"] = "msm",
                ["msm"] = "100%",
                ["relevance"] = "true",
                ["unified"] = "true",
            });

            _output.WriteLine("hits: " + string.Join(", ", response.Hits));
            Assert.Equal("D1", response.Hits.First());
        }

        private static Dictionary<string, string> Parse(string options)
            => options.Split('&', System.StringSplitOptions.RemoveEmptyEntries)
                      .Select(o => o.Split('=', 2))
                      .ToDictionary(kv => kv[0], kv => kv.Length > 1 ? kv[1] : "true");
    }
}
