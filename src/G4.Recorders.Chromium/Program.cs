using G4.Recorders.Chromium.Domain;
using G4.Recorders.Chromium.Domain.Hubs;
using G4.Recorders.Chromium.Domain.Middlewares;
using G4.Recorders.Common.Domain;
using G4.Recorders.Common.Domain.Models;
using G4.Recorders.Common.Domain.Overlays;

using CommandBridge;

using G4.Recorders.Common.Domain.Extensions;
using G4.Recorders.Common.Domain.Formatters;

using G4.Converters;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using System;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

// Attempt to resolve a command from the provided arguments.
var command = CommandBase.FindCommand(args);

// Early exit if a command was found and invoked.
if (command != null)
{
    // Invoke the resolved command with the same arguments.
    command.Invoke(args);

    // Exit the application after command execution.
    return;
}

// Write the ASCII logo for the Hub Controller with the specified version.
ControllerUtilities.WriteChromiumAsciiLogo(version: "0000.00.00.0000");

// Create a new instance of the WebApplicationBuilder with the provided command-line arguments.
var builder = WebApplication.CreateBuilder(args);

// Load the overlay and assertion vocabulary from its own file in the same configuration tree. The file is optional
// and reloads on change; a missing or broken file turns assertions off with a logged warning instead of stopping the
// recorder, so load failures are ignored here and reported by the overlay settings provider. The file goes right after
// the appsettings files, so environment variables and command-line arguments still override it.
var assertionsSource = new JsonConfigurationSource
{
    FileProvider = builder.Environment.ContentRootFileProvider,
    OnLoadException = context => context.Ignore = true,
    Optional = true,
    Path = "assertions.json",
    ReloadOnChange = true
};
var lastJsonIndex = builder.Configuration.Sources.ToList().FindLastIndex(source => source is JsonConfigurationSource);
builder.Configuration.Sources.Insert(index: lastJsonIndex + 1, item: assertionsSource);

#region *** Url & Kestrel ***
// Configure the URLs that the Kestrel web server should listen on.
// If no URLs are specified, it uses the default settings.
builder.WebHost.UseKestrel();
#endregion

#region *** Service       ***
// Add response compression services to reduce the size of HTTP responses.
// This is enabled for HTTPS requests to improve performance.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

// Add routing services with configuration to use lowercase URLs for consistency and SEO benefits.
builder.Services.AddRouting(i => i.LowercaseUrls = true);

// Add support for Razor Pages, enabling server-side rendering of web pages.
builder.Services.AddRazorPages();

// Enable directory browsing, allowing users to see the list of files in a directory.
builder.Services.AddDirectoryBrowser();

// Add controller services with custom input formatters and JSON serialization options.
builder.Services
    .AddControllers(i =>
        // Add a custom input formatter to handle plain text inputs.
        i.InputFormatters.Add(new PlainTextInputFormatter()))
    .AddJsonOptions(i =>
    {
        // Add a custom type converter for handling specific types during serialization/deserialization.
        i.JsonSerializerOptions.Converters.Add(new TypeConverter());

        // Add a custom exception converter to handle exception serialization.
        i.JsonSerializerOptions.Converters.Add(new ExceptionConverter());

        // Add a custom DateTime converter to handle ISO 8601 date/time format.
        i.JsonSerializerOptions.Converters.Add(new DateTimeIso8601Converter());

        // Add a custom method base converter to handle method base serialization.
        i.JsonSerializerOptions.Converters.Add(new MethodBaseConverter());

        // Add a custom dictionary converter to handle serialization of dictionaries with string keys and object values.
        i.JsonSerializerOptions.Converters.Add(new DictionaryStringObjectJsonConverter());

        // Ignore properties with null values during serialization to reduce payload size.
        i.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;

        // Use a relaxed JSON escaping strategy to allow special characters in the output.
        i.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

        // Enable case-insensitive property name matching during deserialization.
        i.JsonSerializerOptions.PropertyNameCaseInsensitive = true;

        // Use camelCase naming for JSON properties to follow JavaScript conventions.
        i.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;

        // Configure JSON serializer to format JSON with indentation for readability.
        i.JsonSerializerOptions.WriteIndented = false;
    });

// Add and configure Swagger for API documentation and testing.
builder.Services.AddSwaggerGen(i =>
{
    // Define a Swagger document named "v4" with title and version information.
    i.SwaggerDoc(
        name: $"v4",
        info: new OpenApiInfo { Title = "G4 Hub Controllers", Version = $"v4" });

    // Order API actions in the Swagger UI by HTTP method for better organization.
    i.OrderActionsBy(a => a.HttpMethod);

    // Enable annotations to allow for additional metadata in Swagger documentation.
    i.EnableAnnotations();
});

// Configure cookie policy options to manage user consent and cookie behavior.
builder.Services.Configure<CookiePolicyOptions>(i =>
{
    // Determine whether user consent is required for non-essential cookies.
    i.CheckConsentNeeded = _ => true;

    // Set the minimum SameSite policy to None, allowing cookies to be sent with cross-site requests.
    i.MinimumSameSitePolicy = SameSiteMode.None;
});

// Get origins from environment variable (with semicolon separation)
var originsEnvironmentParameter = Environment.GetEnvironmentVariable("ORIGINS");

// Normalize origins from environment variable or configuration
var origins = string.IsNullOrEmpty(originsEnvironmentParameter)
    ? builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? []
    : originsEnvironmentParameter.Split(";", StringSplitOptions.TrimEntries);

// Add and configure CORS (Cross-Origin Resource Sharing) to allow requests from any origin.
builder.Services.AddCors(options =>
    options.AddPolicy("CorsPolicy", policy => policy
        .SetIsOriginAllowed(origin =>
            origins.Contains(origin)
            || (origin != null && origin.StartsWith("vscode-webview://"))
            // Allow the Chromium recorder extension to open its WebSocket. Extension
            // origins are chrome-extension://<id> and must pass SignalR origin validation.
            || (origin != null && origin.StartsWith("chrome-extension://"))
        )
        .AllowAnyMethod()
        .AllowAnyHeader()
        .AllowCredentials()
    )
);

// Add and configure SignalR for real-time web functionalities.
builder.Services
    .AddSignalR((i) =>
    {
        // Enable detailed error messages for debugging purposes.
        i.EnableDetailedErrors = true;

        // Set the maximum size of incoming messages to the largest possible value.
        i.MaximumReceiveMessageSize = long.MaxValue;

        // How often the server sends a keep-alive ping. Default is 15 seconds.
        i.KeepAliveInterval = TimeSpan.FromSeconds(15);

        // If the server hasn't heard from a client in this much time, it might consider the client disconnected.
        // Usually the clientTimeout is set higher than KeepAliveInterval.
        i.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    })
    .AddJsonProtocol((i) =>
    {
        i.PayloadSerializerOptions = new JsonSerializerOptions
        {
            // Configure JSON serializer to format JSON with indentation for readability.
            WriteIndented = false,

            // Ignore properties with null values during serialization to reduce payload size.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

            // Use camelCase naming for JSON properties to follow JavaScript conventions.
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

            // Enable case-insensitive property name matching during deserialization.
            PropertyNameCaseInsensitive = true,

            // Add a custom type converter for handling specific types during serialization/deserialization.
            Converters =
            {
                new TypeConverter(),
                new ExceptionConverter(),
                new DateTimeIso8601Converter(),
                new MethodBaseConverter()
            }
        };
    });

// Add a hosted service for capturing global keyboard and mouse events.
//builder.Services.AddHostedService<EventCaptureService>();

// Add IHttpClientFactory to the service collection for making HTTP requests.
builder.Services.AddHttpClient();
#endregion

#region *** Dependencies  ***
// Register the repository as a singleton because it owns extension registrations and pending peek correlations.
builder.Services.AddSingleton<IChromiumRecorderRepository, ChromiumRecorderRepository>();

// Register the peek launcher as a singleton so its tracked-instance registry (used to stop
// only browsers this service started) persists across requests.
builder.Services.AddSingleton<IChromiumRecorderLauncher, ChromiumRecorderLauncher>();

// Register the event capture service as a singleton (stateless; owns the broadcast of recorder
// events pushed by the extension, mirroring the desktop UIA capture service's broadcast).
builder.Services.AddSingleton<IChromiumEventCaptureService, ChromiumEventCaptureService>();

// Register the overlay settings as a singleton: the recorder file owns the assertion vocabulary, a consumer may
// override a few switches, and the relay forwards every change to the extension, which draws the overlay in the page.
builder.Services.AddSingleton<RecorderOverlaySettingsProvider>();
builder.Services.AddHostedService<ChromiumOverlaySettingsRelay>();

// Register the domain aggregate as a transient facade over the launcher and repository, so
// consumers inject a single IChromiumRecorderDomain instead of each service individually.
builder.Services.AddTransient<IChromiumRecorderDomain, ChromiumRecorderDomain>();

// Serve the shared recorder contract over the recorder's own repository. Element resolution goes through
// the recorder extension; the screen and input tools are listed, and answer "not implemented" until they are solved on
// a browser page. The capabilities report names them.
builder.Services.AddSingleton<IRecorderRepository<object>>(provider =>
{
    var repository = provider.GetRequiredService<IChromiumRecorderRepository>();

    return new RecorderRepositoryAdapter(primitives: repository, options: new RecorderRepositoryAdapter.Options
    {
        CoordinateSpace = RecorderCoordinateSpaces.ViewportCssPixels,
        GetElementChainAsync = async (request, token) =>
            await repository.GetElementChainAsync(request, token).ConfigureAwait(false),
        Kind = "chromium",
        NotImplementedTools = [.. RecorderToolNames.Screen, .. RecorderToolNames.Input, RecorderToolNames.ResolveGroundedElement],
        ResolveGroundedElementAsync = async (x, y, skipOffset, token) =>
            await repository.ResolveGroundedElementAsync(x, y, skipOffset, token).ConfigureAwait(false),
        Surface = RecorderSurfaces.BrowserViewport
    });
});

// Run recorder-side recordings from one process-wide owner, because the recorder has one event stream.
builder.Services.AddSingleton<IRecorderRecordingRepository, RecorderRecordingRepository>();
builder.Services.AddSingleton<IRecorderInputRepository>(_ => new NotImplementedRecorderInputRepository(kind: "chromium"));
builder.Services.AddTransient<IRecorderMcpRepository>(provider => new ContractRecorderMcpRepository(
    repository: provider.GetRequiredService<IRecorderRepository<object>>(),
    recordings: provider.GetRequiredService<IRecorderRecordingRepository>(),
    input: provider.GetRequiredService<IRecorderInputRepository>(),
    serverName: "g4-recorders-chromium-mcp"));
#endregion

#region *** Configuration ***
// Initialize the application builder
var app = builder.Build();

// Configure the application to use the response caching middleware
app.UseResponseCaching();

// Add the cookie policy
app.UseCookiePolicy();

// Serve static files from wwwroot (for example the recorder test page at
// /recorder-test.html) so the extension can be exercised against a local fixture.
app.UseStaticFiles();

// Add the routing and controller mapping to the application
app.UseRouting();

// Add the CORS policy to the application to allow cross-origin requests
app.UseCors("CorsPolicy");

// Add the Swagger UI for the main G4 API
// Add the Swagger documentation and UI page to the application
app.UseSwagger();
app.UseSwaggerUI(i =>
{
    i.SwaggerEndpoint($"/swagger/v4/swagger.json", $"G4");
    i.DisplayRequestDuration();
    i.EnableFilter();
    i.EnableTryItOutByDefault();
});

app.MapDefaultControllerRoute();
app.MapControllers();

// Add the SignalR hub to the application for real-time communication with clients and other services
app.MapHub<ChromiumRecorderHub>($"/hub/v4/g4/peek").RequireCors("CorsPolicy");
#endregion

// Browser lifecycle is exposed through both the SignalR hub and RecorderController REST actions. In either case,
// the recorder host owns the operating-system process so remote clients never manipulate the browser directly.

// Start the application and wait for it to finish.
await app.RunAsync();
