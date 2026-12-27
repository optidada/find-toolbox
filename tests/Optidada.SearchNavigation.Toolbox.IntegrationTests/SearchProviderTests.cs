using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>
    /// The CMS UI search providers ("Search &amp; Navigation Toolbox - Pages / Media / Blocks"), run the way the edit UI runs them.
    /// </summary>
    public class SearchProviderTests
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        private readonly ITestOutputHelper _output;

        public SearchProviderTests(ITestOutputHelper output) => _output = output;

        private async Task<List<string>> Provider(string site, string area, string q, string extra = "")
        {
            var client = await SiteClient.GetSeededAsync(site);
            Skip.If(client == null, $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");

            var url = SiteClient.GetUrl(site).TrimEnd('/') + "/toolbox-test/provider?area=" + area + "&q=" + Uri.EscapeDataString(q) + extra;
            var hits = JsonSerializer.Deserialize<List<string>>(await Http.GetStringAsync(url));
            _output.WriteLine($"{site} {area} '{q}': {string.Join(", ", hits)}");
            return hits;
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Page_provider_ranks_exact_title_first(string site)
        {
            var hits = await Provider(site, "pages", "episerver find");

            // The top hit is one of the titles starting with the exact phrase (near-ties, see RelevanceTests)
            Assert.Contains(hits[0], new[] { "R1", "R2", "D1" });
            Assert.Contains("R2", hits);
            Assert.Contains("D1", hits);
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Page_provider_uses_synonyms_but_ranks_them_after_the_users_word(string site)
        {
            var hits = await Provider(site, "pages", "find");

            Assert.Contains("R5", hits); // Search & Navigation for editors (synonym only)
            Assert.True(hits.IndexOf("R1") < hits.IndexOf("R5"), string.Join(",", hits));
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Page_provider_tolerates_typos(string site)
        {
            var hits = await Provider(site, "pages", "episervr");

            Assert.Contains("R1", hits);
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Block_and_media_providers_return_no_pages(string site)
        {
            Assert.Empty(await Provider(site, "blocks", "episerver find"));
            Assert.Empty(await Provider(site, "media", "episerver find"));
        }

        // Words only used by the assets of one site (AssetSeeder)
        private static string AssetWord(string site) => site == "cms11" ? "Quartzfolder" : "Velvetanchor";

        /// <summary>Searches like the edit UI (no number of results, no roots) until the seeded assets are searchable.</summary>
        private async Task<List<string>> EditUi(string site, string area, bool excludeDeleted, Func<List<string>, bool> done)
        {
            var hits = await Provider(site, area, AssetWord(site), "&editUi=true&excludeDeleted=" + excludeDeleted);
            for (var i = 0; i < 20 && !done(hits); i++)
            {
                await Task.Delay(1000);
                hits = await Provider(site, area, AssetWord(site), "&editUi=true&excludeDeleted=" + excludeDeleted);
            }

            return hits;
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Block_provider_finds_more_blocks_than_the_cms_default_of_10(string site)
        {
            var hits = await EditUi(site, "blocks", true, h => h.Count >= 12);

            Assert.Equal(12, hits.Count);
            Assert.All(hits, name => Assert.StartsWith(AssetWord(site) + " block", name));
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Media_provider_finds_files(string site)
        {
            var hits = await EditUi(site, "media", true, h => h.Count >= 1);

            Assert.Equal(new[] { AssetWord(site) + " file.txt" }, hits);
        }

        [SkippableTheory]
        [InlineData("cms11")]
        [InlineData("cms12")]
        public async Task Trash_is_only_searched_when_the_edit_ui_does_not_exclude_it(string site)
        {
            var trashed = AssetWord(site) + " trashed";

            Assert.Contains(trashed, await EditUi(site, "blocks", false, h => h.Contains(trashed)));
            Assert.DoesNotContain(trashed, await EditUi(site, "blocks", true, h => h.Count >= 12));
        }
    }
}
