using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace SampleApp;

/// <summary>The app reports what it saw to the mock ingest (POST /__event, loopback), so the assertions have the app's side of every step.</summary>
internal static class Evidence
{
    private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

    public static async Task Post(LaunchConfig cfg, string step, object? value = null)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { scenario = cfg.Scenario, nonce = cfg.Nonce, step, value, at = DateTimeOffset.UtcNow });
            Console.WriteLine("BUGSEE-EVIDENCE " + json);  // a physical iPhone may not reach the mock (Local Network permission): devicectl --console keeps this copy
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var r = await Http.PostAsync(cfg.Endpoint.TrimEnd('/') + "/__event", content).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("evidence post failed: " + ex.GetType().Name);
        }
    }
}
