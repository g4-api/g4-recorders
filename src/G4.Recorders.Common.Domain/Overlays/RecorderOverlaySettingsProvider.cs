using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

using System;
using System.Threading;

using G4.Recorders.Common.Domain.Models;

namespace G4.Recorders.Common.Domain.Overlays
{
    /// <summary>
    /// Owns the overlay settings in effect for the recorder process: the configuration file values, with the runtime
    /// options of a connected client applied on top.
    /// </summary>
    /// <remarks>
    /// The provider reads the <c>G4</c> configuration section once at startup and again whenever the configuration
    /// reloads, for example after <c>assertions.json</c> is saved. Every repaired value is logged as a warning, so a
    /// broken file is visible without stopping the recorder. A client may override the target, the frame switch, the
    /// assertion switch, the chip delay, the wait switch and the suggested wait timeout through
    /// <see cref="SetOptions"/>; the override is process-wide and lasts until
    /// <see cref="ResetOptions"/>, which the hub calls when the last client disconnects. Readers on any thread get an
    /// immutable snapshot through <see cref="Current"/>; every change replaces the snapshot atomically. The provider is a
    /// process-wide singleton. <see cref="Changed"/> fires after every published snapshot, so a recorder that draws its
    /// overlay in another process, such as the Chromium recorder extension, can be told about the change.
    /// </remarks>
    public sealed class RecorderOverlaySettingsProvider
    {
        #region *** Fields       ***
        // Holds the configuration root that is read again on every reload.
        private readonly IConfiguration _configuration;

        // Holds the settings in effect: the file settings with the client override applied.
        private RecorderOverlaySettingsModel _current;

        // Holds the settings read from the configuration, replaced on reload.
        private RecorderOverlaySettingsModel _fileSettings;

        // Reports repaired values and reload failures.
        private readonly ILogger<RecorderOverlaySettingsProvider> _logger;

        // Holds the client override, or null when no client overrides anything.
        private RecorderOptionsModel _options;

        // Serializes reloads and overrides, so a reload never drops an override applied at the same moment.
        private readonly object _syncRoot = new();
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance of the <see cref="RecorderOverlaySettingsProvider"/> class, reads the settings,
        /// and subscribes to configuration reloads.
        /// </summary>
        /// <param name="configuration">The configuration root that holds the <c>G4</c> section.</param>
        /// <param name="logger">The logger that reports repaired values.</param>
        public RecorderOverlaySettingsProvider(IConfiguration configuration, ILogger<RecorderOverlaySettingsProvider> logger)
        {
            // Require both dependencies before the first read.
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            // Read once now, then again on every reload for the life of the process.
            Reload();
            ChangeToken.OnChange(changeTokenProducer: _configuration.GetReloadToken, changeTokenConsumer: Reload);
        }
        #endregion

        #region *** Events       ***
        /// <summary>
        /// Occurs after the settings in effect were replaced: a configuration reload, a client override or its reset.
        /// </summary>
        /// <remarks>
        /// The event is raised outside the provider lock, on the thread that made the change, which is a configuration
        /// reload thread or a request thread. Handlers read <see cref="Current"/> and never block.
        /// </remarks>
        public event EventHandler Changed;
        #endregion

        #region *** Properties   ***
        /// <summary>
        /// Gets the overlay settings in effect.
        /// </summary>
        /// <remarks>
        /// The returned instance is a snapshot; callers never modify it.
        /// </remarks>
        public RecorderOverlaySettingsModel Current => Volatile.Read(ref _current);
        #endregion

        #region *** Methods      ***
        /// <summary>
        /// Gets the runtime options in effect, with every field filled from the settings in effect.
        /// </summary>
        /// <returns>The options in effect.</returns>
        public RecorderOptionsModel GetOptions()
        {
            // Describe the effective settings in the shape a client sends, so a client can read, change and send back.
            var current = Current;
            return new RecorderOptionsModel
            {
                Assertions = new RecorderAssertionOptionsModel
                {
                    Enabled = current.Assertions.Enabled,
                    WaitMilliseconds = current.Assertions.WaitMilliseconds
                },
                Frame = new RecorderFrameOptionsModel { Enabled = current.Frame.Enabled },
                Target = current.Target,
                Waits = new RecorderWaitOptionsModel
                {
                    Enabled = current.Waits.Enabled,
                    TimeoutMilliseconds = current.Waits.TimeoutMilliseconds
                }
            };
        }

        /// <summary>
        /// Drops the client override, so the file settings apply again.
        /// </summary>
        public void ResetOptions()
        {
            // Forget the override and publish the file settings, under the lock a reload also takes.
            lock (_syncRoot)
            {
                _options = null;
                Volatile.Write(ref _current, NewEffectiveSettings(_fileSettings, options: null));
            }

            // Tell the listeners outside the lock, so a slow handler never holds up a reload.
            Changed?.Invoke(sender: this, e: EventArgs.Empty);
        }

        /// <summary>
        /// Replaces the client override and returns the options in effect.
        /// </summary>
        /// <param name="options">The override; a missing field keeps the file value, and null drops the override.</param>
        /// <returns>The options in effect after the change.</returns>
        /// <exception cref="ArgumentException">
        /// The target is not <c>Hover</c>, <c>Focused</c> or <c>Both</c>, or the wait timeout is zero or less.
        /// </exception>
        public RecorderOptionsModel SetOptions(RecorderOptionsModel options)
        {
            // Reject unusable values before anything changes, so a typo never silently switches the overlay.
            AssertOptions(options);

            // Replace the override as a whole and publish the merged settings in one write.
            lock (_syncRoot)
            {
                _options = options;
                Volatile.Write(ref _current, NewEffectiveSettings(_fileSettings, options));
            }

            // Tell the listeners outside the lock, so a slow handler never holds up a reload.
            Changed?.Invoke(sender: this, e: EventArgs.Empty);
            return GetOptions();

            // Asserts the override values the overlay cannot use: an unknown target and a wait timeout of zero or less.
            // The check runs before the lock and changes no state; each failure names the owning parameter.
            static void AssertOptions(RecorderOptionsModel options)
            {
                // Reject an unknown target, because a typo would otherwise switch the mode silently.
                var target = options?.Target;
                if (!string.IsNullOrWhiteSpace(target) && RecorderOverlaySettingsReader.ResolveTargetMode(target) == null)
                {
                    var message = $"Target '{target}' is not Hover, Focused or Both.";
                    throw new ArgumentException(message, nameof(options));
                }

                // Reject a wait timeout that cannot hold replay; large values are accepted as they are.
                var timeout = options?.Waits?.TimeoutMilliseconds;
                if (timeout <= 0)
                {
                    var message = $"Waits timeout {timeout} is not greater than zero.";
                    throw new ArgumentException(message, nameof(options));
                }
            }
        }

        // Reads the configuration and publishes the result with the current override applied. A failure keeps the
        // previous settings, because a half written file can reload while it is being saved.
        private void Reload()
        {
            try
            {
                // Read and repair the settings, then report each repair so a broken file is visible in the log.
                var (settings, warnings) = RecorderOverlaySettingsReader.Read(_configuration);
                foreach (var warning in warnings)
                {
                    _logger.LogWarning("Recorder overlay settings: {Warning}", warning);
                }

                // Publish the file settings and the merged snapshot together, so an override survives the reload.
                lock (_syncRoot)
                {
                    _fileSettings = settings;
                    Volatile.Write(ref _current, NewEffectiveSettings(settings, _options));
                }
            }
            catch (Exception exception)
            {
                // Keep the previous settings, or the defaults with assertions off when there are none yet.
                _logger.LogWarning(exception, "Recorder overlay settings could not be read; the previous settings stay.");
                lock (_syncRoot)
                {
                    if (_fileSettings == null)
                    {
                        _fileSettings = new RecorderOverlaySettingsModel();
                        _fileSettings.Assertions.Enabled = false;
                        _fileSettings.Waits.Enabled = false;
                        Volatile.Write(ref _current, NewEffectiveSettings(_fileSettings, _options));
                    }
                }
            }

            // Tell the listeners outside the lock; a failed reload that kept the previous settings is reported too,
            // which costs one repeated notification and keeps this path simple.
            Changed?.Invoke(sender: this, e: EventArgs.Empty);
        }

        // Applies an override to the file settings and returns a new snapshot; the inputs are never modified. The
        // vocabulary always comes from the file, and turning assertions or waits on cannot offer a builder without
        // conditions. The caller has already rejected a wait timeout of zero or less.
        private static RecorderOverlaySettingsModel NewEffectiveSettings(
            RecorderOverlaySettingsModel file,
            RecorderOptionsModel options)
        {
            // Read each overridden value, keeping the file value for every missing field.
            var target = RecorderOverlaySettingsReader.ResolveTargetMode(options?.Target) ?? file.Target;
            var isFrameEnabled = options?.Frame?.Enabled ?? file.Frame.Enabled;
            var isAssertionsEnabled = options?.Assertions?.Enabled ?? file.Assertions.Enabled;
            var wait = options?.Assertions?.WaitMilliseconds ?? file.Assertions.WaitMilliseconds;
            var isWaitsEnabled = options?.Waits?.Enabled ?? file.Waits.Enabled;
            var timeout = options?.Waits?.TimeoutMilliseconds ?? file.Waits.TimeoutMilliseconds;
            var isVocabularyPresent = file.Assertions.Conditions.Length > 0;

            // Copy the file settings with the overridden values applied, clamping the chip delay like the file reader
            // does; the wait timeout has no upper limit.
            return new RecorderOverlaySettingsModel
            {
                Assertions = new RecorderAssertionSettingsModel
                {
                    Conditions = file.Assertions.Conditions,
                    Enabled = isAssertionsEnabled && isVocabularyPresent,
                    EventName = file.Assertions.EventName,
                    Operators = file.Assertions.Operators,
                    WaitMilliseconds = RecorderOverlaySettingsReader.ClampWait(wait)
                },
                Frame = new RecorderFrameSettingsModel
                {
                    Color = file.Frame.Color,
                    Enabled = isFrameEnabled,
                    ExcludeFromCapture = file.Frame.ExcludeFromCapture,
                    Thickness = file.Frame.Thickness
                },
                Target = target,
                Waits = new RecorderWaitSettingsModel
                {
                    Enabled = isWaitsEnabled && isVocabularyPresent,
                    EventName = file.Waits.EventName,
                    TimeoutMilliseconds = timeout
                }
            };
        }
        #endregion
    }
}
