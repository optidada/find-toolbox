using EPiServer.Core;
using EPiServer.DataAbstraction;
using EPiServer.DataAnnotations;
using EPiServer.Shell.ObjectEditing;
using EPiServer.Web;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
#if NETFRAMEWORK
using AlloyCms11.Models;
using AlloyCms11.Models.Pages;
using Site = AlloyCms11.Global;
#else
using AlloyCms12.Models;
using AlloyCms12.Models.Pages;
using Site = AlloyCms12.Globals;
#endif

namespace ToolboxTestHarness.SearchDemo
{
    /// <summary>
    /// A product search page editors can create in the CMS: facets, sorting and paging, with every Find Toolbox
    /// extension as a setting on the page.
    /// </summary>
    [ContentType(GUID = "8E0B7C52-6A3F-4D1E-A2C9-5B7F10D3E894", DisplayName = "Search demo", GroupName = "Specialized",
        Description = "Product search with facets, powered by the Search & Navigation Toolbox.")]
    [SiteImageUrl(Site.StaticGraphicsFolderPath + "page-type-thumbnail-search.png")]
    public class SearchDemoPage : SitePageData, ISearchPage
    {
        public const string SettingsTab = "Search settings";

        [Display(GroupName = SystemTabNames.Content, Order = 10, Name = "Intro text")]
        [CultureSpecific]
        [UIHint(UIHint.Textarea)]
        public virtual string IntroText { get; set; }

        [Display(GroupName = SettingsTab, Order = 10, Name = "Product root", Description = "Search products below this page. Empty = the seeded demo products.")]
        public virtual PageReference ProductRoot { get; set; }

        [Display(GroupName = SettingsTab, Order = 20, Name = "Products per page")]
        [Range(1, 100)]
        public virtual int PageSize { get; set; }

        [Display(GroupName = SettingsTab, Order = 30, Name = "Show facets")]
        public virtual bool ShowFacets { get; set; }

        [Display(GroupName = SettingsTab, Order = 40, Name = "Words that must match", Description = "MinimumShouldMatch()")]
        [SelectOne(SelectionFactoryType = typeof(MinimumShouldMatchSelectionFactory))]
        public virtual string MinimumShouldMatch { get; set; }

        [Display(GroupName = SettingsTab, Order = 50, Name = "Synonyms", Description = "UsingSynonymsImproved(): the synonyms from the Search & Navigation UI")]
        public virtual bool UseSynonyms { get; set; }

        [Display(GroupName = SettingsTab, Order = 60, Name = "Improved relevance", Description = "UsingRelevanceImproved(): phrase and name matches first")]
        public virtual bool UseRelevance { get; set; }

        [Display(GroupName = SettingsTab, Order = 70, Name = "Forgive typos", Description = "FuzzyMatch()")]
        public virtual bool UseFuzzy { get; set; }

        [Display(GroupName = SettingsTab, Order = 80, Name = "Match partial words", Description = "WildcardMatch()")]
        public virtual bool UseWildcard { get; set; }

        [Display(GroupName = SettingsTab, Order = 85, Name = "Boost by popularity", Description = "BoostByFieldValue(): popular products rank higher")]
        public virtual bool UsePopularity { get; set; }

        [Display(GroupName = SettingsTab, Order = 90, Name = "Show demo panel", Description = "Example searches, comparison without the toolbox, on/off switches and the code and query used. Turn off to see the page as a visitor would.")]
        public virtual bool ShowDemoPanel { get; set; }

        public override void SetDefaultValues(ContentType contentType)
        {
            base.SetDefaultValues(contentType);

            IntroText = "Search by name, category, brand or color. Synonyms, typos and partial words work too.";
            PageSize = 10;
            ShowFacets = true;
            MinimumShouldMatch = MinimumShouldMatchSelectionFactory.Default;
            UseSynonyms = true;
            UseRelevance = true;
            UseFuzzy = true;
            UseWildcard = true;
            ShowDemoPanel = true;
        }
    }

    /// <summary>The choices for <see cref="SearchDemoPage.MinimumShouldMatch"/>, also used as the allow list for the query string.</summary>
    public class MinimumShouldMatchSelectionFactory : ISelectionFactory
    {
        public const string Default = "2<-25%";

        /// <summary>Do not call MinimumShouldMatch(): any word is enough (Find's default).</summary>
        public const string AnyWord = "any";

        public static readonly KeyValuePair<string, string>[] Options =
        {
            new KeyValuePair<string, string>(Default, "Most words (recommended)"),
            new KeyValuePair<string, string>("100%", "All words"),
            new KeyValuePair<string, string>(AnyWord, "Any word"),
        };

        public IEnumerable<ISelectItem> GetSelections(ExtendedMetadata metadata)
        {
            foreach (var option in Options)
            {
                yield return new SelectItem { Value = option.Key, Text = option.Value };
            }
        }
    }
}
