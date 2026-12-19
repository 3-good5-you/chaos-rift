using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace PoC.Engine;

/// LAN duel link: one TCP connection, one JSON message per line. Lockstep: only answers (Commands) travel;
/// both PCs run the same Duel from the same DuelSetup (host = seat 0, guest = seat 1).
/// Messages (T): hello (profile + build), deck (ready with this deck), wait (not ready), setup (host: seed and
/// the coin, the tiebreak after five rock-paper-scissors draws), rps (your sign, DuelField.CallFirst), first (the call winner: the
/// seat that goes first), mode (host: duel type, Limited rule, draft seed), cmd (an answer), hash (state fingerprint at a turn
/// start), surrender (gave up the duel; the link stays for the next one), bye (left).
public sealed class LanLink : IDisposable
{
    public const int Port = 47800, BeaconPort = 47801, Proto = 3;   // 3: rock-paper-scissors before the duel ("rps", "first")

    public sealed class Msg
    {
        public string T = "";
        public string? Name, Mat, Back, Frame, Build, List, Deck;
        public int Pic, P, Turn, First, Mode, Rule;
        public int[]? Main, Extra, Picks;
        public ulong Seed, Hash;
        public bool Bo3;
    }

    /// Same card data on both PCs, or the duels could drift apart. Hashes the embedded data, not the compiled dll:
    /// each OS's export compiles its own Engine.dll, so a dll id never matches across Windows / Mac / Linux.
    /// The Godot side adds the game version; drift inside one version still trips the per-turn state hash.
    public static readonly string Build = Fingerprint();

    static string Fingerprint()
    {
        var a = typeof(Duel).Assembly;
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var n in a.GetManifestResourceNames().Order(StringComparer.Ordinal))
        {
            using var s = a.GetManifestResourceStream(n)!;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            h.AppendData(Encoding.UTF8.GetBytes(n));
            h.AppendData(ms.ToArray());
        }
        return $"{Proto}/{Convert.ToHexString(h.GetHashAndReset())[..16]}/{CardDb.Shared.ByIdx.Count}";
    }

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    readonly TcpClient tcp;
    readonly StreamWriter w;
    readonly Channel<Msg> inbox = Channel.CreateUnbounded<Msg>();
    public readonly bool IsHost;
    public string Peer => (tcp.Client.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString() ?? "";
    /// The other side hung up (or the connection broke).
    public bool Closed { get; private set; }
    /// The other side gave up the current duel (read by the field while it is your move; the lobby clears it).
    public volatile bool TheySurrendered;
    /// Emote faces the other side sent (ids under assets/emotes); kept out of the inbox so they show at any time.
    public readonly System.Collections.Concurrent.ConcurrentQueue<string> Emotes = new();

    LanLink(TcpClient c, bool host)
    {
        tcp = c; IsHost = host;
        tcp.NoDelay = true;
        var s = tcp.GetStream();
        w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        _ = Task.Run(async () =>
        {
            try
            {
                using var r = new StreamReader(s, Encoding.UTF8);
                while (await r.ReadLineAsync() is { } line)
                    if (JsonSerializer.Deserialize<Msg>(line, Json) is { } m) { if (m.T == "emote") { if (m.Name != null) Emotes.Enqueue(m.Name); continue; } inbox.Writer.TryWrite(m); if (m.T == "surrender") TheySurrendered = true; }   // queued first: LanOver drains up to it once it sees the flag
            }
            catch (Exception) { }
            Closed = true;
            inbox.Writer.TryComplete();
        });
    }

    /// Wait for one guest on `port`.
    public static async Task<LanLink> Host(CancellationToken ct, int port = Port)
    {
        var l = new TcpListener(IPAddress.Any, port);
        l.Start();
        try { return new LanLink(await l.AcceptTcpClientAsync(ct), true); }
        finally { l.Stop(); }
    }

    public static async Task<LanLink> Join(string host, CancellationToken ct, int port = Port)
    {
        var c = new TcpClient();
        try { await c.ConnectAsync(host, port, ct); }
        catch { c.Dispose(); throw; }
        return new LanLink(c, false);
    }

    public void Send(Msg m)
    {
        if (Closed) return;
        try { lock (w) w.WriteLine(JsonSerializer.Serialize(m, Json)); }
        catch (Exception) { Closed = true; }
    }

    public bool TryRead(out Msg m) => inbox.Reader.TryRead(out m!);

    /// The next message; null once the link is closed.
    public async Task<Msg?> Read(CancellationToken ct = default)
    {
        try { return await inbox.Reader.ReadAsync(ct); }
        catch (ChannelClosedException) { return null; }
    }

    public void Dispose()
    {
        Send(new Msg { T = "bye" });
        Closed = true;
        tcp.Dispose();
    }
}

/// LAN discovery: a joiner asks "POCR?|proto" by UDP broadcast every second, a waiting host answers it directly with
/// "POCR|proto|name|port". Asking (not the host shouting) lets the answer back through the joiner's firewall as a
/// reply, which Hamachi / Radmin networks (Windows calls them Public) otherwise drop (playtest 2026-11-19).
/// Networks that block broadcast still work by typing the host's IP.
public static class Beacon
{
    const string Tag = "POCR";
    static string Ask => $"{Tag}?|{LanLink.Proto}";

    /// Host side: answer every joiner that asks (with the duel type it hosts), until cancelled.
    public static async Task Answer(string name, int mode, CancellationToken ct, int port = LanLink.Port)
    {
        try
        {
            using var u = new UdpClient { ExclusiveAddressUse = false };
            u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            u.Client.Bind(new IPEndPoint(IPAddress.Any, LanLink.BeaconPort));
            var reply = Encoding.UTF8.GetBytes($"{Tag}|{LanLink.Proto}|{name.Replace('|', ' ')}|{port}|{mode}");
            while (!ct.IsCancellationRequested)
            {
                var r = await u.ReceiveAsync(ct);
                if (Encoding.UTF8.GetString(r.Buffer) == Ask) try { await u.SendAsync(reply, r.RemoteEndPoint, ct); } catch (SocketException) { }
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) { }   // no network (or the port is taken): joiners can still type the address
    }

    static IEnumerable<IPAddress> Broadcasts()
    {
        yield return IPAddress.Broadcast;
        foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
            foreach (var a in n.GetIPProperties().UnicastAddresses)
            {
                if (a.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a.Address) || a.IPv4Mask == null) continue;
                var ip = a.Address.GetAddressBytes(); var m = a.IPv4Mask.GetAddressBytes();
                for (int i = 0; i < 4; i++) ip[i] |= (byte)~m[i];
                yield return new IPAddress(ip);
            }
        }
    }

    /// Tailscale (and other overlay VPNs) give each device a 100.64.0.0/10 address on a point-to-point adapter: no
    /// broadcast reaches the other player there, so only a direct ask (an address you joined before) finds them.
    public static bool IsTailscale(IPAddress a) => a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes() is [100, var b, _, _] && b is >= 64 and < 128;

    /// This device's IPv4 addresses (Tailscale first: on a phone its VPN address is the one a friend elsewhere types).
    public static List<IPAddress> Local()
    {
        var l = new List<IPAddress>();
        try
        {
            foreach (var n in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                if (n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up || IsTailscaleName(n.Name))
                    l.AddRange(n.GetIPProperties().UnicastAddresses.Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)));
        }
        catch (Exception e) when (e is System.Net.NetworkInformation.NetworkInformationException or PlatformNotSupportedException or SocketException) { }
        if (l.Count == 0) try { l.AddRange(Dns.GetHostAddresses(Dns.GetHostName()).Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))); } catch (SocketException) { }
        return l.Distinct().OrderBy(a => IsTailscale(a) ? 0 : 1).ToList();
        // Android reports its VPN adapter (tun0) as state Unknown, not Up
        static bool IsTailscaleName(string n) => n.StartsWith("tun", StringComparison.OrdinalIgnoreCase) || n.Contains("tailscale", StringComparison.OrdinalIgnoreCase);
    }

    /// Joiner side: ask every second and call `found(name, address, mode)` for every answer (repeats included).
    /// `direct`: addresses ("ip" or "ip:port") asked one to one as well, for networks without broadcast (Tailscale).
    public static async Task Find(Action<string, string, int> found, CancellationToken ct, IEnumerable<string>? direct = null)
    {
        try
        {
            using var u = new UdpClient(0) { EnableBroadcast = true };
            // Windows: an ICMP "port unreachable" for one ask would otherwise fail the next receive (SIO_UDP_CONNRESET off)
            if (OperatingSystem.IsWindows()) try { u.Client.IOControl(unchecked((int)0x9800000C), new byte[4], null); } catch (SocketException) { }
            var ask = Encoding.UTF8.GetBytes(Ask);
            // 255.255.255.255 only leaves the default adapter; each adapter's own broadcast reaches virtual LANs too
            var to = Broadcasts().Distinct().Select(a => new IPEndPoint(a, LanLink.BeaconPort)).ToList();
            foreach (var d in direct ?? Enumerable.Empty<string>())
                if (IPAddress.TryParse(d.Split(':')[0].Trim(), out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !to.Any(t => t.Address.Equals(ip)))
                    to.Add(new IPEndPoint(ip, LanLink.BeaconPort));
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!ct.IsCancellationRequested)
                    {
                        foreach (var t in to) try { await u.SendAsync(ask, t, ct); } catch (SocketException) { }
                        await Task.Delay(1000, ct);
                    }
                }
                catch (OperationCanceledException) { }
                catch (ObjectDisposedException) { }
            }, ct);
            while (!ct.IsCancellationRequested)
            {
                var r = await u.ReceiveAsync(ct);
                var p = Encoding.UTF8.GetString(r.Buffer).Split('|');
                if (p.Length == 5 && p[0] == Tag && p[1] == LanLink.Proto.ToString() && int.TryParse(p[4], out int mode))
                    found(p[2], $"{r.RemoteEndPoint.Address}:{p[3]}", mode);
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) { }
    }
}
