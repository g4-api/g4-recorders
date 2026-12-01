using System;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Serves the shared tool catalog for a recorder that adds no tools and no screenshot encoding of its own.
    /// </summary>
    /// <remarks>
    /// A recorder with its own tool wording or its own encoder derives from <see cref="RecorderMcpRepositoryBase"/>
    /// directly. This class is for a recorder that publishes the shared catalog as it is: every tool is listed, and a
    /// tool the recorder has not solved yet answers with a tool error that says so.
    /// </remarks>
    /// <param name="repository">The recorder behind the screen tools.</param>
    /// <param name="recordings">The owner of recorder-side recordings.</param>
    /// <param name="input">The input tools, or their not-implemented stand-in.</param>
    /// <param name="serverName">The name reported in initialize results; clients use it for display only.</param>
    public sealed class ContractRecorderMcpRepository(
        IRecorderRepository<object> repository,
        IRecorderRecordingRepository recordings,
        IRecorderInputRepository input,
        string serverName) : RecorderMcpRepositoryBase(repository, options: NewOptions(recordings, input, serverName))
    {
        #region *** Methods      ***
        // Builds the inputs of the shared MCP repository. No encoder is set: a recorder that served screenshots
        // would bring its own, and one that does not never reaches the encoding step.
        private static Options NewOptions(IRecorderRecordingRepository recordings, IRecorderInputRepository input, string serverName)
        {
            // Require the name, because an initialize result without one names no server.
            ArgumentException.ThrowIfNullOrWhiteSpace(argument: serverName);

            return new Options
            {
                Input = input,
                Recordings = recordings,
                ServerName = serverName,
                ToolsAssembly = typeof(ContractRecorderMcpRepository).Assembly
            };
        }
        #endregion
    }
}
