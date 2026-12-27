using System.Threading.Tasks;
using System.Web.Mvc;
using EPiServer;
using EPiServer.Find.Framework;
using ToolboxTestHarness.SearchDemo;

namespace AlloyCms11.Controllers
{
    /// <summary>Renders the "Search demo" page type.</summary>
    public class SearchDemoPageController : PageControllerBase<SearchDemoPage>
    {
        private readonly SearchDemoService _search;

        public SearchDemoPageController(IContentRepository contentRepository)
        {
            _search = new SearchDemoService(contentRepository, SearchClient.Instance);
        }

        public async Task<ActionResult> Index(SearchDemoPage currentPage, SearchDemoQuery query)
            => View(await _search.SearchAsync(currentPage, query ?? new SearchDemoQuery()));
    }
}
