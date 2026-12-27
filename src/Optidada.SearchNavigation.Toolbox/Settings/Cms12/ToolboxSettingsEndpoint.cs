using System.Linq;
using System.Net;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using EPiServer.Authorization;
using EPiServer.ServiceLocation;
using EPiServer.Shell.Navigation;
using EPiServer.Web.Routing;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>CMS 12: the settings page, for CMS administrators only. Mapped by the CMS itself, nothing to add in Startup.</summary>
    [ServiceConfiguration(typeof(IEndpointRoutingExtension), Lifecycle = ServiceInstanceScope.Singleton)]
    internal sealed class ToolboxSettingsEndpoint : IEndpointRoutingExtension
    {
        private readonly ToolboxSettingsPage _page;
        private readonly IAntiforgery _antiforgery;

        public ToolboxSettingsEndpoint(ToolboxSettingsService settings, IAntiforgery antiforgery)
        {
            _page = new ToolboxSettingsPage(settings);
            _antiforgery = antiforgery;
        }

        public void MapEndpoints(IEndpointRouteBuilder endpointRouteBuilder)
            => endpointRouteBuilder.MapMethods("/" + ToolboxSettingsPage.Path, new[] { HttpMethods.Get, HttpMethods.Post }, HandleAsync)
                                   .RequireAuthorization(CmsPolicyNames.CmsAdmin);

        private async Task HandleAsync(HttpContext context)
        {
            string html;
            if (HttpMethods.IsPost(context.Request.Method))
            {
                if (!await _antiforgery.IsRequestValidAsync(context))
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsync("The page has expired. Go back, reload it and try again.");
                    return;
                }

                var form = await context.Request.ReadFormAsync();
                var redirect = _page.Post(ToolboxSettingsPage.Form(form.Select(f => new System.Collections.Generic.KeyValuePair<string, string?>(f.Key, f.Value.FirstOrDefault()))), Token(context), Navigation(), out html);
                if (redirect != null)
                {
                    context.Response.Redirect(context.Request.PathBase + context.Request.Path + redirect);
                    return;
                }
            }
            else
            {
                html = _page.Render(context.Request.Query["done"], Token(context), Navigation());
            }

            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(html);
        }

        private string Token(HttpContext context)
        {
            var tokens = _antiforgery.GetAndStoreTokens(context);
            return "<input type=\"hidden\" name=\"" + tokens.FormFieldName + "\" value=\"" + WebUtility.HtmlEncode(tokens.RequestToken) + "\">";
        }

        /// <summary>The CMS top and side navigation.</summary>
        private static string Navigation()
        {
            using var writer = new System.IO.StringWriter();
            MenuHelper.CreatePlatformNavigationMenu().WriteTo(writer, HtmlEncoder.Default);
            return writer.ToString();
        }
    }
}
