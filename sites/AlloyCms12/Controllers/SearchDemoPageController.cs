using Microsoft.AspNetCore.Mvc;
using ToolboxTestHarness.SearchDemo;

namespace AlloyCms12.Controllers;

/// <summary>Renders the "Search demo" page type.</summary>
public class SearchDemoPageController : PageControllerBase<SearchDemoPage>
{
    private readonly SearchDemoService _search;

    public SearchDemoPageController(SearchDemoService search)
    {
        _search = search;
    }

    public async Task<IActionResult> Index(SearchDemoPage currentPage, SearchDemoQuery query)
        => View(await _search.SearchAsync(currentPage, query));
}
