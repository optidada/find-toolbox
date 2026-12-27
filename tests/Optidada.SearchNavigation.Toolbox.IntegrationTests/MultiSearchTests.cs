using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>The toolbox inside client.MultiSearch() / MultiUnifiedSearch(): the same hits as the search on its own.</summary>
    public class MultiSearchTests
    {
        public static IEnumerable<object[]> Cases() =>
            from site in SiteClient.Sites
            from unified in new[] { "false", "true" }
            from search in new[]
            {
                new[] { "episerver find", "msm", "100%" },            // synonyms + MinimumShouldMatch
                new[] { "episerver find editing fast", "msm", "75%" },
                new[] { "new york pizza", "and", "" },                // multi word synonym + AND
                new[] { "find", "or", "" },
                new[] { "episervr", "or", "" },                       // typo
                new[] { "episerv", "or", "" },                        // partial word
            }
            select new object[] { site, unified, search[0], search[1], search[2] };

        [SkippableTheory]
        [MemberData(nameof(Cases))]
        public async Task Same_hits_as_a_single_search(string site, string unified, string q, string mode, string msm)
        {
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");

            Dictionary<string, string> Parameters(string multi) => new Dictionary<string, string>
            {
                ["q"] = q, ["mode"] = mode, ["msm"] = msm, ["unified"] = unified, ["multi"] = multi,
                ["relevance"] = "true", ["fuzzy"] = "true", ["wildcard"] = "true",
            };

            var single = await client.SearchAsync(Parameters("false"));
            var multi = await client.SearchAsync(Parameters("true"));

            Assert.NotEmpty(single.Hits);
            // As sets: near ties can swap places between two requests (scores are per replica)
            Assert.Equal(single.Hits.OrderBy(h => h), multi.Hits.OrderBy(h => h));
        }
    }
}
