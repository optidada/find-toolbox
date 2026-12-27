using System;
using EPiServer.Events;
using EPiServer.Events.Clients;
using EPiServer.Framework;
using EPiServer.Framework.Initialization;
using EPiServer.ServiceLocation;

namespace Optidada.SearchNavigation.Toolbox.Settings
{
    /// <summary>Applies the stored settings at startup, and again when another server saves them.</summary>
    [InitializableModule]
    [ModuleDependency(typeof(EPiServer.Web.InitializationModule))]
    public class ToolboxSettingsInitialization : IInitializableModule
    {
        private static readonly Guid EventId = new Guid("b7d1f3a4-0c58-4e6b-8f21-94c6a5d0e713");
        private static readonly Guid ServerId = Guid.NewGuid();
        private ToolboxSettingsService? _settings;
        private Event? _event;

        /// <inheritdoc />
        public void Initialize(InitializationEngine context)
        {
            _settings = ServiceLocator.Current.GetInstance<ToolboxSettingsService>();
            _settings.Reload();

            _event = ServiceLocator.Current.GetInstance<IEventRegistry>().Get(EventId);
            _event.Raised += OnSavedOnAnyServer;
            _settings.Saved += OnSavedHere;
        }

        /// <inheritdoc />
        public void Uninitialize(InitializationEngine context)
        {
            if (_event != null) _event.Raised -= OnSavedOnAnyServer;
            if (_settings != null) _settings.Saved -= OnSavedHere;
        }

        private void OnSavedHere() => _event?.Raise(ServerId, "saved");

        private void OnSavedOnAnyServer(object? sender, EventNotificationEventArgs e)
        {
            if (e.RaiserId != ServerId)
            {
                _settings?.Reload();
            }
        }
    }
}
