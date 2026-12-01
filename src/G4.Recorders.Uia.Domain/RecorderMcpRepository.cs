using G4.Recorders.Common.Domain;
using G4.Recorders.Windows.Domain;

namespace G4.Recorders.Uia.Domain
{
    /// <summary>
    /// Serves the UIA recorder's MCP endpoint: the shared recorder tools, run against the UIA recorder repository.
    /// </summary>
    /// <remarks>
    /// Everything the endpoint does is shared with every other recorder family in
    /// <see cref="RecorderMcpRepositoryBase"/>. This class only supplies what is UIA-specific: the repository, the
    /// Windows screenshot encoder, the server name, and the assembly that embeds the UIA grounding tool.
    /// </remarks>
    /// <param name="repository">The UIA recorder repository every tool runs against; shared with the REST routes.</param>
    /// <param name="recordings">
    /// The repository that runs recorder-side recordings; null leaves the recording tools out of the catalog.
    /// </param>
    /// <param name="input">
    /// The repository that performs input on the desktop; null leaves the input tools out of the catalog.
    /// </param>
    public class RecorderMcpRepository(
        IUiaRecorderRepository repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input) : RecorderMcpRepositoryBase(repository, options: NewOptions(recordings, input))
    {
        #region *** Constants    ***
        // Names the UIA recorder in initialize results; clients use it for display only.
        private const string ServerName = "g4-recorders-uia-mcp";
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance that serves the screen tools only, without the recording and input tools.
        /// </summary>
        /// <param name="repository">The UIA recorder repository every tool runs against.</param>
        public RecorderMcpRepository(IUiaRecorderRepository repository)
            : this(repository, recordings: null, input: null)
        { }

        /// <summary>
        /// Initializes a new instance that serves the screen and recording tools, without the input tools.
        /// </summary>
        /// <param name="repository">The UIA recorder repository every tool runs against.</param>
        /// <param name="recordings">The repository that runs recorder-side recordings.</param>
        public RecorderMcpRepository(IUiaRecorderRepository repository, IRecorderRecordingRepository recordings)
            : this(repository, recordings, input: null)
        { }
        #endregion

        #region *** Methods      ***
        // Builds the UIA-specific inputs of the shared MCP repository. The encoder is stateless, so a new one per
        // repository costs nothing and shares no state between requests.
        private static Options NewOptions(IRecorderRecordingRepository recordings, IRecorderInputRepository input)
        {
            return new Options
            {
                Encoder = new WindowsScreenshotEncoder(),
                Input = input,
                Recordings = recordings,
                ServerName = ServerName,
                ToolsAssembly = typeof(RecorderMcpRepository).Assembly
            };
        }
        #endregion
    }
}
