using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using EPiServer.Find;
using EPiServer.Find.UnifiedSearch;
using Xunit;
using static Optidada.SearchNavigation.Toolbox.UnitTests.TestSearch;

namespace Optidada.SearchNavigation.Toolbox.UnitTests
{
    /// <summary>The toolbox extensions inside client.MultiSearch(), and SetTimeout() on the multi search itself.</summary>
    [Collection("ToolboxOptions")]
    public class MultiSearchTests
    {
        [Fact]
        public void Each_search_gets_the_same_query_as_on_its_own()
        {
            var synonyms = SynonymServiceWith(("find", "search & navigation", false));
            ITypeSearch<Doc> Chain(ITypeSearch<Doc> search, string q) => search.For(q)
                .MinimumShouldMatch("100%")
                .UsingSynonymsImproved(synonyms)
                .UsingRelevanceImproved(x => x.Title)
                .FuzzyMatch(x => x.Title)
                .WildcardMatch(x => x.Title);

            var multi = TestSearch.Client.MultiSearch<Doc>()
                .Search(s => Chain(s, "episerver find"))
                .Search(s => Chain(s, "other words"));

            Assert.Equal(QueryJson(Chain(TestSearch.Client.Search<Doc>(), "episerver find")).ToString(), QueryJson(multi.Searches[0]).ToString());
            Assert.Equal(QueryJson(Chain(TestSearch.Client.Search<Doc>(), "other words")).ToString(), QueryJson(multi.Searches[1]).ToString());
        }

        [Fact]
        public async Task SetTimeout_stops_a_typed_multi_search()
            => await AssertTimesOut(client => GetResult(client.MultiSearch<Doc>()
                .Search(s => s.For("a"))
                .Search(s => s.For("b"))
                .SetTimeout(500)));

        [Fact]
        public async Task SetTimeout_also_covers_searches_added_after_it()
            => await AssertTimesOut(client => GetResult(client.MultiSearch<Doc>()
                .SetTimeout(500)
                .Search(s => s.For("a"))));

#if NETFRAMEWORK
        private static Task GetResult<T>(IMultiSearch<T> search) => Task.Run(() => search.GetResult().ToList());
#else
        private static Task GetResult<T>(IMultiSearch<T> search) => search.GetResultAsync();
#endif

        /// <summary>A real timeout, not e.g. a refused connection or an invalid request.</summary>
        private static bool IsTimeout(Exception exception)
        {
            for (var e = exception; e != null; e = e.InnerException)
            {
                if (e is TimeoutException || e is OperationCanceledException || (e is WebException web && web.Status == WebExceptionStatus.Timeout))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Runs the search against a server that accepts the connection but never answers.</summary>
        private static async Task AssertTimesOut(Func<IClient, Task> run)
        {
            var server = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            try
            {
                var search = run(CreateClient("http://localhost:" + ((IPEndPoint)server.LocalEndpoint).Port + "/"));

                Assert.True(await Task.WhenAny(search, Task.Delay(8000)) == search, "still waiting after 8 s: the timeout was not used");
                var exception = await Record.ExceptionAsync(() => search);
                Assert.True(IsTimeout(exception), "not a timeout: " + exception);
            }
            finally
            {
                server.Stop();
            }
        }
    }
}
