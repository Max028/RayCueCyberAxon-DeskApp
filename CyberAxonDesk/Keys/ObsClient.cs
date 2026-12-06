using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CyberAxonDesk.Keys;

/// <summary>
/// Talks to OBS Studio through obs-websocket protocol 5 (built into OBS 28 and later: Tools → WebSocket Server Settings).
/// One short connection per key press: Hello → Identify (with the password challenge when OBS asks) → Identified →
/// Request → RequestResponse. Nothing stays open while OBS is closed, and no OBS plugin is needed.
/// </summary>
public static class ObsClient
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    /// <summary>Sends one request; returns its responseData (may be null). Throws ObsException with OBS's reason on failure.</summary>
    public static async Task<JsonNode?> Request(string address, int port, string password, string requestType, JsonObject? data = null)
    {
        // Windows takes ~2 s to refuse a loopback connection to a closed port (seen with OBS closed), so a timeout
        // usually just means OBS is not listening.
        try { return await Exchange(address, port, password, requestType, data); }
        catch (OperationCanceledException) { throw new ObsException(L.ObsUnreachable); }
    }

    /// <summary>
    /// Several requests over one connection (a RequestBatch), for the live keys' state polled every few seconds.
    /// Returns each request's responseData in order, or null for one OBS refused (a source that is not there).
    /// </summary>
    public static async Task<List<JsonNode?>> Batch(string address, int port, string password, IReadOnlyList<(string Type, JsonObject? Data)> requests)
    {
        try
        {
            using var cts = new CancellationTokenSource(Timeout);
            using var ws = await Open(address, port, password, cts.Token);
            var list = new JsonArray();
            foreach (var (type, data) in requests)
            {
                var r = new JsonObject { ["requestType"] = type };
                if (data != null) r["requestData"] = data.DeepClone();
                list.Add(r);
            }
            var id = Guid.NewGuid().ToString("N");
            await Send(ws, 8, new JsonObject { ["requestId"] = id, ["haltOnFailure"] = false, ["requests"] = list }, cts.Token);
            while (await Receive(ws, cts.Token) is { } message)
            {
                if ((int?)message["op"] != 9 || (string?)message["d"]?["requestId"] != id) continue;
                var results = message["d"]!["results"]!.AsArray();
                try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None); } catch (WebSocketException) { }
                return results.Select(r => (bool?)r?["requestStatus"]?["result"] == true ? r!["responseData"] : null).ToList();
            }
            throw new ObsException(L.ObsUnreachable);
        }
        catch (OperationCanceledException) { throw new ObsException(L.ObsUnreachable); }
    }

    static async Task<JsonNode?> Exchange(string address, int port, string password, string requestType, JsonObject? data)
    {
        using var cts = new CancellationTokenSource(Timeout);
        using var ws = await Open(address, port, password, cts.Token);
        var id = Guid.NewGuid().ToString("N");
        var request = new JsonObject { ["requestType"] = requestType, ["requestId"] = id };
        if (data != null) request["requestData"] = data;
        await Send(ws, 6, request, cts.Token);
        while (await Receive(ws, cts.Token) is { } message)
        {
            if ((int?)message["op"] != 7 || (string?)message["d"]?["requestId"] != id) continue; // events, if any
            var status = message["d"]!["requestStatus"]!;
            if (!(bool)status["result"]!) throw new ObsException((string?)status["comment"] ?? L.F(L.ObsRequestFailed, (int?)status["code"] ?? 0));
            try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None); } catch (WebSocketException) { }
            return message["d"]!["responseData"];
        }
        throw new ObsException(L.ObsUnreachable);
    }

    /// <summary>Connects and identifies (answering OBS's password challenge when it sets one).</summary>
    static async Task<ClientWebSocket> Open(string address, int port, string password, CancellationToken ct)
    {
        var ws = new ClientWebSocket();
        try
        {
            await Handshake(ws, address, port, password, ct);
            return ws;
        }
        catch { ws.Dispose(); throw; }
    }

    static async Task Handshake(ClientWebSocket ws, string address, int port, string password, CancellationToken ct)
    {
        try { await ws.ConnectAsync(new Uri($"ws://{address}:{port}"), ct); }
        catch (WebSocketException) { throw new ObsException(L.ObsUnreachable); }

        var hello = await Receive(ws, ct) ?? throw new ObsException(L.ObsUnreachable);
        var identify = new JsonObject { ["rpcVersion"] = 1 };
        if (hello["d"]?["authentication"] is JsonObject auth)
        {
            if (password.Length == 0) throw new ObsException(L.ObsNeedsPassword);
            identify["authentication"] = Answer(password, (string)auth["salt"]!, (string)auth["challenge"]!);
        }
        await Send(ws, 1, identify, ct);
        var identified = await Receive(ws, ct);
        if ((int?)identified?["op"] != 2) throw new ObsException(L.ObsWrongPassword); // OBS closes with 4009 on a bad password
    }

    /// <summary>The protocol's answer: base64(sha256(base64(sha256(password + salt)) + challenge)).</summary>
    internal static string Answer(string password, string salt, string challenge)
    {
        var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
    }

    static Task Send(ClientWebSocket ws, int op, JsonObject d, CancellationToken ct) =>
        ws.SendAsync(Encoding.UTF8.GetBytes(new JsonObject { ["op"] = op, ["d"] = d }.ToJsonString()), WebSocketMessageType.Text, true, ct);

    /// <summary>The next whole message, or null when OBS closed the connection.</summary>
    static async Task<JsonNode?> Receive(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            WebSocketReceiveResult r;
            try { r = await ws.ReceiveAsync(buffer, ct); }
            catch (WebSocketException) { return null; }
            if (r.MessageType == WebSocketMessageType.Close) return null;
            message.Write(buffer, 0, r.Count);
            if (r.EndOfMessage) break;
        }
        try { return JsonNode.Parse(message.ToArray()); }
        catch (JsonException) { return null; }
    }
}

/// <summary>A failure to show the user as is (OBS closed, wrong password, scene not found…).</summary>
public sealed class ObsException(string message) : Exception(message);
