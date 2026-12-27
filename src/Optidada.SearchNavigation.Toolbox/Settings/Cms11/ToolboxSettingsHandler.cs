using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Routing;
using System.Web.Security;
using EPiServer.Framework;
using EPiServer.Framework.Initialization;
using EPiServer.PlugIn;
using EPiServer.Security;
using EPiServer.ServiceLocation;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>CMS 11: Admin > Tools > Search &amp; Navigation Toolbox. The settings page, for CMS administrators only.</summary>
    [GuiPlugIn(DisplayName = ToolboxSettingsPage.Title, Description = "Settings for the Search & Navigation Toolbox search extensions", Area = PlugInArea.AdminMenu, Url = "~/" + ToolboxSettingsPage.Path)]
    public class ToolboxSettingsHandler : IHttpHandler, IRouteHandler
    {
        private const string TokenField = "__token";
        private const string TokenPurpose = "Optidada.SearchNavigation.Toolbox.Settings";

        /// <inheritdoc />
        public bool IsReusable => true;

        /// <inheritdoc />
        public IHttpHandler GetHttpHandler(RequestContext requestContext) => this;

        /// <inheritdoc />
        public void ProcessRequest(HttpContext context)
        {
            var response = context.Response;
            response.Cache.SetCacheability(HttpCacheability.NoCache);
            response.Cache.SetNoStore();

            if (!PrincipalInfo.HasAdminAccess)
            {
                // 401 sends visitors to the login page
                response.StatusCode = context.Request.IsAuthenticated ? 403 : 401;
                return;
            }

            var page = new ToolboxSettingsPage(ServiceLocator.Current.GetInstance<ToolboxSettingsService>());
            var token = "<input type=\"hidden\" name=\"" + TokenField + "\" value=\"" + WebUtility.HtmlEncode(CreateToken(context)) + "\">";
            string html;
            if (context.Request.HttpMethod == "POST")
            {
                var form = context.Request.Unvalidated.Form;
                if (!IsValidToken(context, form[TokenField]))
                {
                    response.StatusCode = 400;
                    response.Write("The page has expired. Go back, reload it and try again.");
                    return;
                }

                var values = ToolboxSettingsPage.Form(form.AllKeys.Where(k => k != null)
                    .Select(k => new System.Collections.Generic.KeyValuePair<string, string?>(k, form.GetValues(k)?.FirstOrDefault())));
                var redirect = page.Post(values, token, string.Empty, out html);
                if (redirect != null)
                {
                    response.Redirect(context.Request.Path + redirect, false);
                    return;
                }
            }
            else
            {
                html = page.Render(context.Request.QueryString["done"], token, string.Empty);
            }

            response.ContentType = "text/html";
            response.Write(html);
        }

        // Anti-forgery: a token only this site can create, for this user, valid for 12 hours. MVC's AntiForgery class needs
        // specific claims that sites with external login providers may not have.
        private static string CreateToken(HttpContext context)
            => Convert.ToBase64String(MachineKey.Protect(Encoding.UTF8.GetBytes(DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture) + "|" + context.User.Identity.Name), TokenPurpose));

        private static bool IsValidToken(HttpContext context, string? token)
        {
            try
            {
                var parts = Encoding.UTF8.GetString(MachineKey.Unprotect(Convert.FromBase64String(token ?? string.Empty), TokenPurpose) ?? new byte[0]).Split(new[] { '|' }, 2);
                return parts.Length == 2
                    && parts[1] == context.User.Identity.Name
                    && DateTime.UtcNow - new DateTime(long.Parse(parts[0], CultureInfo.InvariantCulture), DateTimeKind.Utc) < TimeSpan.FromHours(12);
            }
            catch (Exception exception) when (exception is FormatException || exception is CryptographicException || exception is ArgumentException)
            {
                return false;
            }
        }
    }

    /// <summary>CMS 11: routes the address of the settings page, before the content routes.</summary>
    [InitializableModule]
    [ModuleDependency(typeof(EPiServer.Web.InitializationModule))]
    public class ToolboxSettingsRoute : IInitializableModule
    {
        private Route? _route;

        /// <inheritdoc />
        public void Initialize(InitializationEngine context)
        {
            _route = new Route(ToolboxSettingsPage.Path, new ToolboxSettingsHandler());
            RouteTable.Routes.Insert(0, _route);
        }

        /// <inheritdoc />
        public void Uninitialize(InitializationEngine context) => RouteTable.Routes.Remove(_route);
    }
}
