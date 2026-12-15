using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Valtuutus.Core;
using Valtuutus.Core.Configuration;
using Valtuutus.Core.Data;
using Valtuutus.Core.Engines.Check;
using Valtuutus.Data.InMemory;

// check-once.mjs calls Engine.Run. Main only has to exist for the wasm app to start.
Console.WriteLine("Valtuutus.WasmSmoke started");

[SupportedOSPlatform("browser")]
public static partial class Engine
{
    // Returns one "ok: ..." or "FAIL: ..." line per answer. An exception is caught here because Node
    // shows a .NET exception from an export only as an empty "Error".
    [JSExport]
    public static async Task<string> Run()
    {
        try
        {
            return await Check();
        }
        catch (Exception e)
        {
            return $"EXCEPTION {e.GetType().FullName}: {e.Message}";
        }
    }

    static async Task<string> Check()
    {
        await using var schema = typeof(Engine).Assembly.GetManifestResourceStream("Valtuutus.WasmSmoke.schema.vtt")
            ?? throw new InvalidOperationException("schema.vtt is not embedded");
        var services = new ServiceCollection();
        services.AddValtuutusCore(schema).AddInMemory();
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IDataWriterProvider>().Write(
            [
                new RelationTuple("organisation", "acme", "user_manager", "user", "kim"),
                new RelationTuple("organisation", "dept", "parent", "organisation", "acme"),
                new RelationTuple("organisation", "dormant", "parent", "organisation", "acme"),
            ],
            [
                new AttributeTuple("organisation", "dept", "status", JsonValue.Create("active")),
                new AttributeTuple("organisation", "dormant", "status", JsonValue.Create("suspended")),
            ],
            CancellationToken.None);

        await using var scope = provider.CreateAsyncScope();
        var engine = scope.ServiceProvider.GetRequiredService<ICheckEngine>();
        var lines = new List<string>();

        async Task Expect(string what, string org, string permission, string user, bool expected)
        {
            var allowed = (await engine.Check(new CheckRequest("organisation", org, permission, "user", user), CancellationToken.None)).Allowed;
            lines.Add($"{(allowed == expected ? "ok" : "FAIL")}: {what} -> {allowed}");
        }

        await Expect("manager of the parent manages the child (parent chain)", "dept", "manage_users", "kim", true);
        await Expect("a stranger manages nothing", "dept", "manage_users", "lee", false);
        await Expect("inherited manager on an active child (fn)", "dept", "manage_active", "kim", true);
        await Expect("inherited manager on a suspended child (fn)", "dormant", "manage_active", "kim", false);
        return string.Join('\n', lines);
    }
}
