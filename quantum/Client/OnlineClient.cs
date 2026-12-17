using Babel.Licensing;
using Babel.Licensing.Quantum;

internal static class OnlineClient
{
    internal static async Task Run(QuantumResourceCatalog maps, string issuerKey, string seedPath)
    {
        string Required(string name) => Environment.GetEnvironmentVariable(name)
            ?? throw new InvalidOperationException("Set " + name + " before starting this example.");
        var endpoint = new Uri(Required("BABEL_LICENSING_URL"));
        if (endpoint.Scheme != "https" && !endpoint.IsLoopback)
            throw new InvalidOperationException("Use HTTPS for the licensing endpoint.");
        var userKey = Required("BABEL_USER_KEY");
        // Use the same seed across launches. The sample reads a private test file.
        // In an application return a fresh copy from a platform-protected store.
        var config = new BabelLicensingConfiguration
        {
            ServiceUrl = endpoint.AbsoluteUri,
            ClientId = "QuantumMapsDemo",
            QuantumDeviceKeyProvider = () => File.ReadAllBytes(seedPath)
        };
        config.UseHttp();
        HybridSignature.FromPublicKey(issuerKey).ConfigureClient(config);
        using var client = new BabelLicensing(config);
        await client.ActivateLicenseAsync(userKey, typeof(OnlineClient));
        try
        {
            using var stream = maps.OpenRead("map.txt", client, userKey, typeof(OnlineClient));
            using var reader = new StreamReader(stream);
            if ((await reader.ReadToEndAsync()).Trim() != "Private licensed map data")
                throw new InvalidDataException("Unexpected map content.");
            Console.WriteLine("Opened the licensed map after online activation.");
            await client.ValidateLicenseAsync(userKey, typeof(OnlineClient));
            using var refreshed = maps.OpenRead("map.txt", client, userKey, typeof(OnlineClient));
            if (refreshed.Length == 0) throw new InvalidDataException("Missing map after validation.");
        }
        finally
        {
            await client.DeactivateLicenseAsync(userKey);
        }
    }
}
