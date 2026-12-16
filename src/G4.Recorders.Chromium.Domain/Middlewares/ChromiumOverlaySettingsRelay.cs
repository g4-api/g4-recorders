using G4.Recorders.Common.Domain.Overlays;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using System;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Chromium.Domain.Middlewares
{
    /// <summary>
    /// Sends the overlay settings to the recorder extension whenever they change.
    /// </summary>
    /// <remarks>
    /// The Chromium recorder draws its target frame, chip and builder inside the page, in the extension, while the
    /// recorder process owns the settings and the assertion vocabulary. The relay listens to the settings provider
    /// for the life of the host and forwards each new snapshot: a saved <c>assertions.json</c>, a consumer override,
    /// or its reset. A failed send is logged and never stops the host, because the extension receives the settings
    /// again when it registers.
    /// </remarks>
    /// <param name="settingsProvider">The provider of the overlay settings in effect.</param>
    /// <param name="repository">The repository that knows the registered extension connections.</param>
    /// <param name="logger">The logger that reports a failed send.</param>
    public sealed class ChromiumOverlaySettingsRelay(
        RecorderOverlaySettingsProvider settingsProvider,
        IChromiumRecorderRepository repository,
        ILogger<ChromiumOverlaySettingsRelay> logger) : IHostedService
    {
        #region *** Fields       ***
        // Reports a send that failed, so a stale overlay in the browser can be explained from the log.
        private readonly ILogger<ChromiumOverlaySettingsRelay> _logger = logger;

        // Knows the registered extension connections and owns the send.
        private readonly IChromiumRecorderRepository _repository = repository;

        // Raises the change notification and holds the snapshot to send.
        private readonly RecorderOverlaySettingsProvider _settingsProvider = settingsProvider;
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public Task StartAsync(CancellationToken cancellationToken)
        {
            // Listen from host start, so the first override of a consumer already reaches the extension.
            _settingsProvider.Changed += OnSettingsChanged;
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task StopAsync(CancellationToken cancellationToken)
        {
            // Stop listening with the host, so no send starts while the hub is shutting down.
            _settingsProvider.Changed -= OnSettingsChanged;
            return Task.CompletedTask;
        }

        // Forwards the new snapshot without blocking the thread that changed the settings, which is a configuration
        // reload thread or a request thread.
        private void OnSettingsChanged(object sender, EventArgs e)
        {
            _ = SendSettingsAsync();
        }

        // Sends the snapshot in effect and logs a failure instead of throwing, because nothing awaits this task.
        private async Task SendSettingsAsync()
        {
            try
            {
                await _repository.SendSettingsAsync(settings: _settingsProvider.Current).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The overlay settings could not be sent to the recorder extension.");
            }
        }
        #endregion
    }
}
