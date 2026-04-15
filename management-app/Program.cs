using k8s;

var config = KubernetesClientConfiguration.InClusterConfig();
var client = new Kubernetes(config);
var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
var ns = Environment.GetEnvironmentVariable("K8S_NAMESPACE") ?? "spike";

Console.WriteLine($"Management app started. Namespace: {ns}");

while (true)
{
    try
    {
        Console.WriteLine("\n=== [Discovery] ===");
        var podList = await client.CoreV1.ListNamespacedPodAsync(
            namespaceParameter: ns,
            labelSelector: "app=data-migration-processor");

        var endpoints = podList.Items
            .Where(p => p.Status.Phase == "Running" && p.Status.PodIP is not null)
            .Select(p => (Name: p.Metadata.Name, IP: p.Status.PodIP))
            .ToList();

        Console.WriteLine($"Found {endpoints.Count} running processor pods:");
        foreach (var ep in endpoints)
            Console.WriteLine($"  {ep.Name} → {ep.IP}");

        if (endpoints.Count == 0)
        {
            Console.WriteLine("No pods found. Retrying in 5s...");
            await Task.Delay(5000);
            continue;
        }

        // Status check
        Console.WriteLine("\n=== [Status] ===");
        await Task.WhenAll(endpoints.Select(async ep =>
        {
            var resp = await httpClient.GetAsync($"http://{ep.IP}:8081/status");
            var body = await resp.Content.ReadAsStringAsync();
            Console.WriteLine($"  {ep.Name}: {body}");
        }));

        // Stop
        Console.WriteLine("\n=== [Stop] ===");
        await Task.WhenAll(endpoints.Select(ep =>
            httpClient.PostAsync($"http://{ep.IP}:8081/stop", content: null)));
        Console.WriteLine("Stop commands sent.");

        // Poll until stopped
        Console.WriteLine("\n=== [Polling until stopped] ===");
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(5000);
            var statuses = await Task.WhenAll(endpoints.Select(async ep =>
            {
                var resp = await httpClient.GetAsync($"http://{ep.IP}:8081/status");
                var body = await resp.Content.ReadAsStringAsync();
                Console.WriteLine($"  {ep.Name}: {body}");
                return body.Contains("\"stopped\"");
            }));

            if (statuses.All(s => s))
            {
                Console.WriteLine("All pods stopped.");
                break;
            }
        }

        // Resume
        Console.WriteLine("\n=== [Resume] ===");
        await Task.WhenAll(endpoints.Select(ep =>
            httpClient.PostAsync($"http://{ep.IP}:8081/start", content: null)));
        Console.WriteLine("Start commands sent.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
    }

    Console.WriteLine("\nWaiting 10s before next cycle...");
    await Task.Delay(10000);
}
