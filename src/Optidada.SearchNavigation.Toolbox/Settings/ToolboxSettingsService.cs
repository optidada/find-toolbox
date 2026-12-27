using System;
using System.Collections.Generic;
using System.Linq;
using EPiServer.Logging;
using EPiServer.ServiceLocation;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>
    /// Applies the values of the settings page to the registered <see cref="ToolboxOptions"/>. The options as configured in code
    /// (or the package defaults) are the defaults of the page; only values that differ from them are stored.
    /// The database is only read at startup and when settings are saved (on any server): searches use the options in memory.
    /// </summary>
    [ServiceConfiguration(typeof(ToolboxSettingsService), Lifecycle = ServiceInstanceScope.Singleton)]
    internal sealed class ToolboxSettingsService
    {
        private static readonly ILogger Log = LogManager.GetLogger(typeof(ToolboxSettingsService));
        private readonly object _lock = new object();
        private readonly ToolboxOptions _options;
        private readonly IToolboxSettingsStore _store;

        public ToolboxSettingsService(ToolboxOptions options, IToolboxSettingsStore store)
        {
            _options = options;
            _store = store;
            Defaults = Copy(options);
        }

        /// <summary>Raised after this server saved new values, to tell the other servers.</summary>
        public event Action? Saved;

        /// <summary>The options as configured in code, before stored values are applied.</summary>
        public ToolboxOptions Defaults { get; }

        /// <summary>The options in use.</summary>
        public ToolboxOptions Current => _options;

        /// <summary>Applies the stored values. Never throws: search has to work without them.</summary>
        public void Reload()
        {
            try
            {
                var stored = _store.Load();
                var options = Copy(Defaults);
                foreach (var setting in ToolboxSetting.All.Where(s => stored.ContainsKey(s.Name)))
                {
                    var error = setting.Set(options, stored[setting.Name]);
                    if (error != null)
                    {
                        Log.Warning("Search & Navigation Toolbox: stored setting {0} is ignored. {1}", setting.Name, error);
                    }
                }

                Apply(options);
            }
            catch (Exception exception)
            {
                Log.Error("Search & Navigation Toolbox: the stored settings could not be loaded; the current values are kept.", exception);
            }
        }

        /// <summary>Validates and saves the form; returns errors per setting name (nothing is saved when there are any).</summary>
        public IDictionary<string, string> Save(IDictionary<string, string> form)
        {
            var options = Copy(Current);
            var errors = new Dictionary<string, string>();
            foreach (var setting in ToolboxSetting.All.Where(s => form.ContainsKey(s.Name)))
            {
                var error = setting.Set(options, form[setting.Name]);
                if (error != null)
                {
                    errors[setting.Name] = error;
                }
            }

            if (errors.Count == 0 && options.MinFuzzyWildcardTermLength > options.MaxFuzzyWildcardTermLength)
            {
                errors[nameof(ToolboxOptions.MinFuzzyWildcardTermLength)] = "The shortest word cannot be longer than the longest word.";
            }

            if (errors.Count == 0)
            {
                Store(options);
            }

            return errors;
        }

        /// <summary>Back to the values configured in code.</summary>
        public void Reset() => Store(Copy(Defaults));

        private void Store(ToolboxOptions options)
        {
            _store.Save(ToolboxSetting.All.Where(s => s.Get(options) != s.Get(Defaults)).ToDictionary(s => s.Name, s => s.Get(options)));
            Apply(options);
            Saved?.Invoke();
        }

        private void Apply(ToolboxOptions options)
        {
            lock (_lock)
            {
                CopyTo(options, _options);
            }
        }

        private static ToolboxOptions Copy(ToolboxOptions source)
        {
            var copy = new ToolboxOptions();
            CopyTo(source, copy);
            return copy;
        }

        private static void CopyTo(ToolboxOptions source, ToolboxOptions target)
        {
            foreach (var property in typeof(ToolboxOptions).GetProperties().Where(p => p.CanWrite && !p.GetMethod!.IsStatic))
            {
                property.SetValue(target, property.GetValue(source));
            }
        }
    }
}
