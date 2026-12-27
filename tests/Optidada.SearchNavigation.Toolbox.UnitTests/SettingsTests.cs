using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Optidada.SearchNavigation.Toolbox.Settings;
using EPiServer.Find;
using Xunit;

namespace Optidada.SearchNavigation.Toolbox.UnitTests
{
    /// <summary>The CMS admin settings page: validation, what is stored, and what the search options become.</summary>
    [Collection("ToolboxOptions")]
    public class SettingsTests
    {
        private sealed class MemoryStore : IToolboxSettingsStore
        {
            public IDictionary<string, string> Values = new Dictionary<string, string>();
            public int Reads;
            public IDictionary<string, string> Load()
            {
                Reads++;
                return Values;
            }

            public void Save(IDictionary<string, string> values) => Values = values;
        }

        private readonly MemoryStore _store = new MemoryStore();

        private static Dictionary<string, string> Form(string name, string value) => new Dictionary<string, string> { [name] = value };

        [Fact]
        public void Every_option_is_on_the_page()
            => Assert.Equal(
                typeof(ToolboxOptions).GetProperties().Where(p => p.CanWrite).Select(p => p.Name).OrderBy(n => n),
                ToolboxSetting.All.Select(s => s.Name).OrderBy(n => n));

        [Fact]
        public void Every_default_is_valid_and_survives_a_round_trip()
        {
            foreach (var setting in ToolboxSetting.All)
            {
                var copy = new ToolboxOptions();
                Assert.Null(setting.Set(copy, setting.Get(new ToolboxOptions())));
                Assert.Equal(setting.Get(new ToolboxOptions()), setting.Get(copy));
            }
        }

        [Fact]
        public void Saving_applies_at_once_and_stores_only_what_differs_from_code()
        {
            var options = new ToolboxOptions { MaxSynonymsPerPhrase = 5 };   // configured in code
            var settings = new ToolboxSettingsService(options, _store);
            var form = ToolboxSetting.All.ToDictionary(s => s.Name, s => s.Get(options));
            form["SynonymBoost"] = "0.5";
            form["SynonymCacheDuration"] = "30";

            Assert.Empty(settings.Save(form));

            Assert.Equal(0.5, options.SynonymBoost);
            Assert.Equal(TimeSpan.FromMinutes(30), options.SynonymCacheDuration);
            Assert.Equal(new[] { "SynonymBoost", "SynonymCacheDuration" }, _store.Values.Keys.OrderBy(k => k));
        }

        [Fact]
        public void The_store_is_read_once_not_per_search_or_page_view()
        {
            var options = new ToolboxOptions();
            var settings = new ToolboxSettingsService(options, _store);
            settings.Reload();

            using (ToolboxOptions.Override(options))
            {
                for (var i = 0; i < 10; i++)
                {
                    TestSearch.QueryJson(TestSearch.For("episerver find").UsingRelevanceImproved(x => x.Title).FuzzyMatch(x => x.Title).WildcardMatch(x => x.Title));
                    new ToolboxSettingsPage(settings).Render(null, "", "");
                }
            }

            Assert.Equal(1, _store.Reads);
        }

        [Fact]
        public void Reset_goes_back_to_the_values_from_code()
        {
            var options = new ToolboxOptions { MaxSynonymsPerPhrase = 5 };
            var settings = new ToolboxSettingsService(options, _store);
            settings.Save(Form("MaxSynonymsPerPhrase", "7"));

            settings.Reset();

            Assert.Equal(5, options.MaxSynonymsPerPhrase);
            Assert.Empty(_store.Values);
        }

        [Fact]
        public void Stored_values_are_applied_at_startup_and_invalid_or_unknown_ones_ignored()
        {
            _store.Values = new Dictionary<string, string> { ["FuzzyPrefixLength"] = "2", ["PhraseBoost"] = "lots", ["RemovedOption"] = "1" };
            var options = new ToolboxOptions();

            new ToolboxSettingsService(options, _store).Reload();

            Assert.Equal(2, options.FuzzyPrefixLength);
            Assert.Equal(10, options.PhraseBoost);
        }

        [Theory]
        [InlineData("PhraseBoost", "abc")]
        [InlineData("PhraseBoost", "-1")]
        [InlineData("PhraseBoost", "NaN")]
        [InlineData("MaxQueryTerms", "0")]
        [InlineData("MaxQueryTerms", "2.5")]
        [InlineData("MaxQueryTerms", "")]
        [InlineData("BooleanOperators", "7")]
        [InlineData("SearchProviderMinimumShouldMatch", "most")]
        [InlineData("MinFuzzyWildcardTermLength", "17")] // longer than the longest word (16)
        public void Invalid_values_are_reported_and_nothing_is_saved(string name, string value)
        {
            var options = new ToolboxOptions();
            var form = Form(name, value);
            form["SynonymBoost"] = "0.9";

            var errors = new ToolboxSettingsService(options, _store).Save(form);

            Assert.Equal(new[] { name }, errors.Keys);
            Assert.Equal(0.1, options.SynonymBoost);
            Assert.Empty(_store.Values);
        }

        [Fact]
        public void Decimals_work_on_a_Swedish_server()
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sv-SE");
            try
            {
                var options = new ToolboxOptions();
                var settings = new ToolboxSettingsService(options, _store);
                Assert.Empty(settings.Save(Form("SynonymBoost", "0,25")));
                Assert.Equal(0.25, options.SynonymBoost);
                Assert.Contains("value=\"0.25\"", new ToolboxSettingsPage(settings).Render(null, "", ""));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Fact]
        public void The_page_encodes_what_was_typed()
        {
            var page = new ToolboxSettingsPage(new ToolboxSettingsService(new ToolboxOptions(), _store));

            Assert.Null(page.Post(Form("SearchProviderMinimumShouldMatch", "\"><script>x</script>"), "", "", out var html));

            Assert.DoesNotContain("<script>x", html);
            Assert.Contains("Nothing was saved", html);
        }
    }
}
