using G4.Recorders.Common.Domain;
using G4.Recorders.Windows.Domain;

namespace G4.Recorders.Sap.Domain
{
    /// <summary>
    /// Serves the SAP recorder's MCP endpoint: the shared recorder tools, run against the SAP recorder repository.
    /// </summary>
    /// <remarks>
    /// Everything the endpoint does is shared with every other recorder family in
    /// <see cref="RecorderMcpRepositoryBase"/>, so tool names, arguments, and the screenshot layout match the UIA
    /// recorder and a point picked on either recorder's screenshot converts the same way. This class only supplies
    /// what is SAP-specific: the repository, the Windows screenshot encoder, the server name, and the assembly that
    /// embeds the SAP grounding tool.
    /// </remarks>
    /// <param name="repository">The SAP recorder repository every tool runs against; shared with the REST routes.</param>
    /// <param name="recordings">
    /// The repository that runs recorder-side recordings; null leaves the recording tools out of the catalog.
    /// </param>
    /// <param name="input">
    /// The repository that performs input on the desktop; null leaves the input tools out of the catalog.
    /// </param>
    public sealed class SapRecorderMcpRepository(
        ISapRecorderRepository repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input) : RecorderMcpRepositoryBase(repository, options: NewOptions(recordings, input))
    {
        #region *** Constants    ***
        // Names the SAP recorder in initialize results; clients use it for display only.
        private const string ServerName = "g4-recorders-sap-mcp";
        #endregion

        #region *** Constructors ***
        /// <summary>
        /// Initializes a new instance that serves the screen tools only, without the recording and input tools.
        /// </summary>
        /// <param name="repository">The SAP recorder repository every tool runs against.</param>
        public SapRecorderMcpRepository(ISapRecorderRepository repository)
            : this(repository, recordings: null, input: null)
        { }

        /// <summary>
        /// Initializes a new instance that serves the screen and recording tools, without the input tools.
        /// </summary>
        /// <param name="repository">The SAP recorder repository every tool runs against.</param>
        /// <param name="recordings">The repository that runs recorder-side recordings.</param>
        public SapRecorderMcpRepository(ISapRecorderRepository repository, IRecorderRecordingRepository recordings)
            : this(repository, recordings, input: null)
        { }
        #endregion

        #region *** Methods      ***
        // Builds the SAP-specific inputs of the shared MCP repository. The encoder is stateless, so a new one per
        // repository costs nothing and shares no state between requests.
        private static Options NewOptions(IRecorderRecordingRepository recordings, IRecorderInputRepository input)
        {
            return new Options
            {
                Encoder = new WindowsScreenshotEncoder(),
                Input = input,
                Recordings = recordings,
                ServerName = ServerName,
                ToolsAssembly = typeof(SapRecorderMcpRepository).Assembly
            };
        }
        #endregion
    }
}
