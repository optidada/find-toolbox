using System;
using System.Collections.Generic;
using System.Linq;
using EPiServer.Data;
using EPiServer.Data.Dynamic;
using EPiServer.ServiceLocation;
using Newtonsoft.Json;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>Where the values changed on the settings page are kept: option name => form text.</summary>
    internal interface IToolboxSettingsStore
    {
        IDictionary<string, string> Load();

        void Save(IDictionary<string, string> values);
    }

    /// <summary>The changed values as JSON in the CMS database (Dynamic Data Store).</summary>
    [EPiServerDataStore(StoreName = "Optidada.SearchNavigation.Toolbox.Settings", AutomaticallyCreateStore = true, AutomaticallyRemapStore = true)]
    public class ToolboxSettingsRecord : IDynamicData
    {
        /// <summary>There is one record, with a fixed ID.</summary>
        public Identity Id { get; set; } = null!;

        /// <summary>Option name => value, as JSON.</summary>
        public string? Values { get; set; }

        /// <summary>When the settings were last saved (UTC).</summary>
        public DateTime Saved { get; set; }
    }

    [ServiceConfiguration(typeof(IToolboxSettingsStore), Lifecycle = ServiceInstanceScope.Singleton)]
    internal sealed class ToolboxSettingsStore : IToolboxSettingsStore
    {
        private static readonly Guid RecordId = new Guid("5f0c9b1e-62f4-4b0a-9d3c-7a1e8c2b4d60");
        private readonly DynamicDataStoreFactory _stores;

        public ToolboxSettingsStore(DynamicDataStoreFactory stores) => _stores = stores;

        private DynamicDataStore Store => _stores.GetStore(typeof(ToolboxSettingsRecord)) ?? _stores.CreateStore(typeof(ToolboxSettingsRecord));

        public IDictionary<string, string> Load()
        {
            var json = Store.LoadAll<ToolboxSettingsRecord>().FirstOrDefault(r => r.Id.ExternalId == RecordId)?.Values;
            return string.IsNullOrEmpty(json)
                ? new Dictionary<string, string>()
                : JsonConvert.DeserializeObject<Dictionary<string, string>>(json!) ?? new Dictionary<string, string>();
        }

        public void Save(IDictionary<string, string> values)
            => Store.Save(new ToolboxSettingsRecord { Id = Identity.NewIdentity(RecordId), Values = JsonConvert.SerializeObject(values), Saved = DateTime.UtcNow });
    }
}
