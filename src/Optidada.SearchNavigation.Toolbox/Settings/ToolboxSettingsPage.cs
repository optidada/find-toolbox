using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>
    /// The settings page: handles the form and renders the HTML. Shared by CMS 11 and CMS 12; the hosts only check access and the
    /// anti-forgery token, and read and write the HTTP request.
    /// </summary>
    internal sealed class ToolboxSettingsPage
    {
        /// <summary>Address of the page (authorization is on the page itself, not on the path).</summary>
        public const string Path = "optidada/find-toolbox-settings";
        public const string Title = "Search & Navigation Toolbox";
        public const string ActionField = "action";

        private readonly ToolboxSettingsService _settings;

        public ToolboxSettingsPage(ToolboxSettingsService settings) => _settings = settings;

        /// <summary>
        /// Handles a posted form. Returns the query string to redirect to when it was saved, or null and the page with errors.
        /// </summary>
        public string? Post(IDictionary<string, string> form, string tokenHtml, string navigationHtml, out string html)
        {
            html = string.Empty;
            if (form.TryGetValue(ActionField, out var action) && action == "reset")
            {
                _settings.Reset();
                return "?done=reset";
            }

            var errors = _settings.Save(form);
            if (errors.Count == 0)
            {
                return "?done=saved";
            }

            html = Render(null, tokenHtml, navigationHtml, form, errors);
            return null;
        }

        public string Render(string? done, string tokenHtml, string navigationHtml, IDictionary<string, string>? form = null, IDictionary<string, string>? errors = null)
        {
            var html = new StringBuilder();
            html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>").Append(Encode(Title)).Append(" settings</title><style>").Append(Css).Append("</style></head><body>")
                .Append(navigationHtml)
                .Append("<main class=\"epi-pn-navigation--fixed-adjust\"><div class=\"ft\"><h1>").Append(Encode(Title)).Append("</h1>")
                .Append("<p>These settings apply to every search on this site that uses the toolbox, as soon as you save. Weights set in a search's own code are not affected.</p>");

            if (errors?.Count > 0)
            {
                html.Append("<p class=\"msg bad\" role=\"alert\">Nothing was saved. Correct the marked settings and save again.</p>");
            }
            else if (done == "saved" || done == "reset")
            {
                html.Append("<p class=\"msg good\" role=\"status\">").Append(done == "saved" ? "Settings saved." : "All settings are back to their defaults.").Append("</p>");
            }

            html.Append("<form method=\"post\" action=\"?\">").Append(tokenHtml);
            foreach (var group in ToolboxSetting.All.GroupBy(s => s.Group))
            {
                html.Append("<fieldset><legend>").Append(Encode(group.Key)).Append("</legend>");
                foreach (var setting in group)
                {
                    string? posted = null;
                    string? error = null;
                    form?.TryGetValue(setting.Name, out posted);
                    errors?.TryGetValue(setting.Name, out error);
                    AppendSetting(html, setting, posted ?? setting.Get(_settings.Current), error);
                }

                html.Append("</fieldset>");
            }

            return html.Append("<div class=\"buttons\"><button class=\"primary\" name=\"").Append(ActionField).Append("\" value=\"save\">Save</button>")
                .Append("<button name=\"").Append(ActionField).Append("\" value=\"reset\" formnovalidate onclick=\"return confirm('Reset all settings to their defaults?')\">Reset all to defaults</button></div>")
                .Append("</form></div></main></body></html>")
                .ToString();
        }

        private void AppendSetting(StringBuilder html, ToolboxSetting setting, string value, string? error)
        {
            var id = "s-" + setting.Name;
            var defaultValue = setting.Get(_settings.Defaults);
            var changed = setting.Get(_settings.Current) != defaultValue;
            var defaultText = setting.IsBool ? (defaultValue == "true" ? "on" : "off") : defaultValue.Length == 0 ? "empty" : defaultValue;

            html.Append("<div class=\"ft-row").Append(error != null ? " error" : string.Empty).Append("\"><label for=\"").Append(id).Append("\">").Append(Encode(setting.Label)).Append("</label><div class=\"input\">");
            if (setting.IsBool)
            {
                // The hidden field sends "false" when the box is not ticked
                html.Append("<input type=\"checkbox\" id=\"").Append(id).Append("\" name=\"").Append(setting.Name).Append("\" value=\"true\"").Append(value == "true" ? " checked" : string.Empty).Append(">")
                    .Append("<input type=\"hidden\" name=\"").Append(setting.Name).Append("\" value=\"false\">");
            }
            else if (setting.Choices != null)
            {
                html.Append("<select id=\"").Append(id).Append("\" name=\"").Append(setting.Name).Append("\">");
                foreach (var choice in setting.Choices)
                {
                    html.Append("<option").Append(choice == value ? " selected" : string.Empty).Append(">").Append(Encode(choice)).Append("</option>");
                }

                html.Append("</select>");
            }
            else
            {
                html.Append("<input id=\"").Append(id).Append("\" name=\"").Append(setting.Name).Append("\" value=\"").Append(Encode(value)).Append("\"");
                if (!setting.IsText)
                {
                    html.AppendFormat(CultureInfo.InvariantCulture, " type=\"number\" min=\"{0}\" max=\"{1}\" step=\"{2}\" required", setting.Min, setting.Max, setting.IsDecimal ? "any" : "1");
                }

                html.Append(">");
            }

            html.Append("</div><div class=\"help\">");
            if (error != null)
            {
                html.Append("<strong>").Append(Encode(error)).Append("</strong> ");
            }

            if (setting.Help != null)
            {
                html.Append(Encode(setting.Help)).Append(" ");
            }

            html.Append(changed ? "<span class=\"changed\">Changed. Default: " : "<span>Default: ").Append(Encode(defaultText)).Append("</span></div></div>");
        }

        /// <summary>The first value of a field: a ticked checkbox sends "true" before the hidden "false".</summary>
        public static IDictionary<string, string> Form(IEnumerable<KeyValuePair<string, string?>> firstValues)
            => firstValues.ToDictionary(v => v.Key, v => v.Value ?? string.Empty, StringComparer.Ordinal);

        private static string Encode(string text) => WebUtility.HtmlEncode(text);

        private const string Css =
            "body{margin:0;background:#fff;color:#212121;font:14px/1.5 Inter,'Segoe UI',Arial,sans-serif}" +
            ".ft{max-width:960px;padding:24px 32px 0}.ft h1{font-size:24px;margin:0 0 4px}" +
            ".ft fieldset{border:0;border-top:1px solid #ddd;margin:24px 0 0;padding:8px 0 0}.ft legend{font-size:16px;font-weight:600;padding:0 12px 0 0}" +
            ".ft .ft-row{display:grid;grid-template-columns:260px 130px 1fr;gap:4px 20px;align-items:start;padding:8px 0}" +
            ".ft label{font-weight:500;padding-top:4px}.ft .help{color:#616161;font-size:13px;padding-top:5px}" +
            ".ft input:not([type=checkbox]),.ft select{width:100%;box-sizing:border-box;padding:5px 8px;border:1px solid #999;border-radius:3px;font:inherit}" +
            ".ft input[type=checkbox]{width:18px;height:18px;margin:6px 0}" +
            ".ft .changed{color:#0037ff;font-weight:600}.ft .error input{border-color:#c62828!important}.ft .error strong{color:#c62828}" +
            ".ft .msg{padding:10px 14px;border-radius:3px}.ft .good{background:#e6f4ea}.ft .bad{background:#fdecea}" +
            ".ft .buttons{position:sticky;bottom:0;background:#fff;border-top:1px solid #ddd;margin-top:16px;padding:14px 0}" +
            ".ft button{font:inherit;padding:8px 18px;margin-right:10px;border:1px solid #999;border-radius:3px;background:#fff;cursor:pointer}" +
            ".ft button.primary{background:#0037ff;border-color:#0037ff;color:#fff}" +
            "@media(max-width:760px){.ft .ft-row{grid-template-columns:1fr}}";
    }
}
