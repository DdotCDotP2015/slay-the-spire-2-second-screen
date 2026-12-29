using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace SecondScreen;

// Text lines over TCP, reachable from this device only. Knows nothing about the game.
// Any app on the device can reach the port, so a client's first line must be "auth <key>"; until then it gets and does nothing.
// Plain sockets because HttpListener needs a Windows driver that Wine only partly provides.
public sealed class Link
{
    private const int MaxLine = 4096, MaxWaiting = 8;
    private static readonly TimeSpan AuthTime = TimeSpan.FromSeconds(3);
    private readonly TcpListener _listener;
    private readonly byte[] _auth;
    private int _waiting;
    private readonly Action<Client, string> _onLine;
    private readonly List<Client> _clients = new();

    public Link(int port, string key, Action<Client, string> onLine)
    {
        _auth = Encoding.UTF8.GetBytes("auth " + key);
        _onLine = onLine;
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        _ = Task.Run(AcceptLoop);
    }

    public int ClientCount { get { lock (_clients) return _clients.Count; } }

    public void Broadcast(string line)
    {
        lock (_clients) foreach (var c in _clients) c.Send(line);
    }

    private async Task AcceptLoop()
    {
        while (true)
        {
            try
            {
                var client = new Client(await _listener.AcceptTcpClientAsync());
                _ = Task.Run(() => Serve(client));
            }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { await Task.Delay(500); }
        }
    }

    private async Task Serve(Client client)
    {
        bool known = false;
        Task writing = Task.CompletedTask;
        // Closing the client ends its ReadLoop.
        using var late = new Timer(_ => { if (!Volatile.Read(ref known)) client.Close(); }, null, AuthTime, Timeout.InfiniteTimeSpan);
        bool crowded = Interlocked.Increment(ref _waiting) > MaxWaiting;
        try
        {
            if (!crowded) await client.ReadLoop(line =>
            {
                if (known) { _onLine(client, line); return true; }
                if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(line), _auth)) return false;
                Volatile.Write(ref known, true);
                Interlocked.Decrement(ref _waiting);
                lock (_clients) _clients.Add(client);
                writing = client.WriteLoop();
                _onLine(client, "hello");
                return true;
            }, MaxLine);
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
        if (!known) Interlocked.Decrement(ref _waiting);
        lock (_clients) _clients.Remove(client);
        client.Close();
        await writing;
    }

    public sealed class Client(TcpClient tcp)
    {
        // Oldest lines are dropped if a panel stops reading, so the game never waits for it.
        private readonly Channel<string> _out = Channel.CreateBounded<string>(
            new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.DropOldest });

        public void Send(string line) => _out.Writer.TryWrite(line);

        public void Close() { _out.Writer.TryComplete(); tcp.Close(); }

        internal async Task WriteLoop()
        {
            try
            {
                var stream = tcp.GetStream();
                await foreach (string line in _out.Reader.ReadAllAsync())
                    await stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"));
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        // Stops when the other side leaves, sends too long a line, or onLine says no.
        internal async Task ReadLoop(Func<string, bool> onLine, int maxLine)
        {
            var stream = tcp.GetStream();
            var chunk = new byte[1024];
            var line = new List<byte>();
            int n;
            while ((n = await stream.ReadAsync(chunk)) > 0)
                for (int i = 0; i < n; i++)
                {
                    if (chunk[i] != '\n') { line.Add(chunk[i]); if (line.Count > maxLine) return; continue; }
                    string text = Encoding.UTF8.GetString(line.ToArray()).Trim();
                    line.Clear();
                    if (text.Length > 0 && !onLine(text)) return;
                }
        }
    }
}
