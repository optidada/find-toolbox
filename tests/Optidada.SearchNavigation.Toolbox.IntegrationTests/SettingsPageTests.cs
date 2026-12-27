using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace Optidada.SearchNavigation.Toolbox.IntegrationTests
{
    /// <summary>The settings page in the CMS admin is not reachable without logging in.</summary>
    public class SettingsPageTests
    {
        public static IEnumerable<object[]> Sites() => SiteClient.Sites.Select(s => new object[] { s });

        [SkippableTheory]
        [MemberData(nameof(Sites))]
        public async Task Anonymous_visitors_are_sent_to_the_login_page(string site)
        {
            var url = SiteClient.GetUrl(site);
            Skip.If(string.IsNullOrWhiteSpace(url), $"Set TOOLBOX_{site.ToUpperInvariant()}_URL to run against the {site} site.");
            using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(2) };
            var page = url.TrimEnd('/') + "/optidada/find-toolbox-settings";

            foreach (var response in new[] { await http.GetAsync(page), await http.PostAsync(page, new FormUrlEncodedContent(new Dictionary<string, string> { ["action"] = "reset" })) })
            {
                Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
                Assert.Contains("login", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
