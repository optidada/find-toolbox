using System.Collections.Generic;
using EPiServer.Authorization;
using EPiServer.Shell.Navigation;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>CMS 12: Admin > Tools > Search &amp; Navigation Toolbox.</summary>
    [MenuProvider]
    public class ToolboxSettingsMenuProvider : IMenuProvider
    {
        /// <inheritdoc />
        public IEnumerable<MenuItem> GetMenuItems()
        {
            yield return new UrlMenuItem(ToolboxSettingsPage.Title, MenuPaths.Global + "/cms/admin/tools/findtoolbox", "/" + ToolboxSettingsPage.Path)
            {
                AuthorizationPolicy = CmsPolicyNames.CmsAdmin,
                SortIndex = 1000,
            };
        }
    }
}
