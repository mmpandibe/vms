using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Vms.Security.Keys;
using Xunit;

namespace Vms.IntegrationTests;

public sealed class StartTests
{
    /// <summary>Starts the real program the way a person does, from a folder that has nothing to do with it.</summary>
    [Fact]
    public async Task The_program_finds_its_settings_from_any_folder()
    {
        var ct = TestContext.Current.CancellationToken;
        if (!OperatingSystem.IsWindows() || !File.Exists(Path.Combine(WindowsMasterKey.DefaultFolder, "master-key-1.bin")))
        {
            Assert.Skip("Needs the development master key.");
        }

        int port;
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        var info = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "Vms.Api.dll")])
        {
            WorkingDirectory = Path.GetTempPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        info.Environment["ASPNETCORE_URLS"] = $"https://localhost:{port}";
        info.Environment.Remove("ConnectionStrings__Vms");
        info.Environment.Remove("ConnectionStrings__VmsKeys");
        using var program = Process.Start(info)!;
        try
        {
#pragma warning disable CA5400 // Only this computer and its development certificate
            using var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (m, _, _, _) => m.RequestUri!.IsLoopback };
#pragma warning restore CA5400
            using var client = new HttpClient(handler) { BaseAddress = new Uri($"https://localhost:{port}") };
            HttpResponseMessage? answer = null;
            for (var i = 0; i < 60 && answer is null && !program.HasExited; i++)
            {
                try
                {
                    answer = await client.GetAsync(new Uri("/api/identity/session", UriKind.Relative), ct);
                }
                catch (HttpRequestException)
                {
                    await Task.Delay(500, ct);
                }
            }

            Assert.False(program.HasExited);
            Assert.Equal(HttpStatusCode.OK, answer?.StatusCode);
        }
        finally
        {
            if (!program.HasExited)
            {
                program.Kill(entireProcessTree: true);
            }
        }
    }
}
