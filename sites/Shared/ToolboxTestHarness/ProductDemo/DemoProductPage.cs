using EPiServer.Core;
using EPiServer.DataAbstraction;
using EPiServer.DataAnnotations;
using System.ComponentModel.DataAnnotations;
#if NETFRAMEWORK
using AlloyCms11.Models;
using AlloyContainer = AlloyCms11.Models.Pages.ContainerPage;
using Site = AlloyCms11.Global;
#else
using AlloyCms12.Models;
using AlloyContainer = AlloyCms12.Models.Pages.ContainerPage;
using Site = AlloyCms12.Globals;
#endif

namespace ToolboxTestHarness.ProductDemo
{
    /// <summary>A product for the Find Toolbox faceted search demo (/product-demo). Seeded by /toolbox-test/seed.</summary>
    [ContentType(GUID = "4C7E2A61-3B0D-4C69-9E7B-1F2D3A4B5C61", DisplayName = "Search demo product", Description = "Demo product for the Search demo page.")]
    [AvailableContentTypes(Availability.None, IncludeOn = new[] { typeof(AlloyContainer) })]
    [SiteImageUrl(Site.StaticGraphicsFolderPath + "page-type-thumbnail-product.png")]
    public class DemoProductPage : PageData
    {
        /// <summary>Not "Category": that would hide PageData.Category (the CMS category list).</summary>
        [Display(Order = 10, Name = "Category")]
        public virtual string ProductCategory { get; set; }

        [Display(Order = 20)]
        public virtual string Brand { get; set; }

        [Display(Order = 30)]
        public virtual string Color { get; set; }

        [Display(Order = 40)]
        public virtual double Price { get; set; }

        [Display(Order = 45, Description = "1 (rarely sold) to 100 (bestseller). Used by the search demo's popularity boost.")]
        [Range(0, 100)]
        public virtual int Popularity { get; set; }

        [Display(Order = 50)]
        public virtual string Description { get; set; }
    }
}
