using System.Collections.Concurrent;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace SecondScreen;

// Starts the link and runs everything that touches the game on the game's own thread.
[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    private const int DefaultPort = 8779;

    private static readonly ConcurrentQueue<(Link.Client client, string line)> Inbox = new();
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static Link? _link;
    private static ulong _nextState;
    private static string _lastState = "", _lastError = "";

    public static void Initialize()
    {
        try
        {
            // DroidDeck gives the game a secret key when the panel is turned on. Without one there is no panel, so no open port either.
            string key = System.Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_TOKEN") ?? "";
            if (key == "") { Log("off: the game was not started from DroidDeck with the panel turned on"); return; }
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("DROIDDECK_COMPANION_PORT"), out int port)) port = DefaultPort;
            _link = new Link(port, key, (client, line) => Inbox.Enqueue((client, line)));
            ((SceneTree)Engine.GetMainLoop()).Connect(SceneTree.SignalName.ProcessFrame, Callable.From(OnFrame));
            Log($"listening on 127.0.0.1:{port}");
        }
        catch (Exception e) { Log("could not start: " + e); }
    }

    public static void Log(string text) => GD.Print("[SecondScreen] " + text);

    private static void OnFrame()
    {
        // A bounded number per frame, so a burst of requests can't stall the game.
        for (int i = 0; i < 8 && Inbox.TryDequeue(out var c); i++)
        {
            try { Run(c.client, c.line); }
            catch (Exception e)
            {
                Log($"command '{c.line}' failed: {e}");
                Send(c.client, new { type = "refused", text = "Something went wrong" });
            }
        }

        try { Commands.OnFrame(); }
        catch (Exception e) { Log("selecting a card failed: " + e); }

        // Also without a panel, so a drawing that was under way gets finished and put away.
        try { CardPictures.OnFrame(); RoomPicture.OnFrame(); }
        catch (Exception e) { Log("drawing a picture failed: " + e); }

        if (_link!.ClientCount == 0) return;
        if (Time.GetTicksMsec() < _nextState) return;
        _nextState = Time.GetTicksMsec() + 100;
        string state;
        try { state = JsonSerializer.Serialize(GameState.Read(), Json); }
        catch (Exception e)
        {
            // Expected now and then while the game swaps scenes; logged once per message.
            if (_lastError != e.Message) Log("reading the game failed: " + e);
            _lastError = e.Message;
            return;
        }
        if (state == _lastState) return;
        _lastState = state;
        _link.Broadcast(state);
    }

    private static void Send(Link.Client client, object message) => client.Send(JsonSerializer.Serialize(message, Json));

    private static void Run(Link.Client client, string line)
    {
        string[] part = line.Split(' ', 2);
        string rest = part.Length == 2 ? part[1] : "";
        string? refused = null;
        switch (part[0])
        {
            case "hello": break; // send the whole state again, for a panel that has just connected
            case "art": Art.Request(rest, m => Send(client, m)); break;
            case "pile": Send(client, GameState.Pile(rest)); break;
            case "select": refused = Commands.Select(int.Parse(rest)); break;
            case "fire": refused = Commands.Fire(); break;
            case "cancel": refused = Commands.PutDown(); break;
            case "play": refused = Commands.Play(int.Parse(rest)); break;
            case "end": refused = Commands.EndTurn(int.Parse(rest)); break;
            // The name comes last because it can hold spaces.
            case "potion": { var a = rest.Split(' ', 2); refused = Commands.UsePotion(int.Parse(a[0]), a[1]); break; }
            case "discard": { var a = rest.Split(' ', 2); refused = Commands.DiscardPotion(int.Parse(a[0]), a[1]); break; }
            case "pick": refused = Commands.Pick(int.Parse(rest)); break;
            case "do": refused = Choices.Do(int.Parse(rest)); break;
            case "confirm": refused = Commands.ConfirmPick(); break;
        }
        // The panel shows a tap at once, so it is told how things stand even when nothing changed.
        if (part[0] is not ("art" or "pile")) _lastState = "";
        if (refused != null) Send(client, new { type = "refused", text = refused });
    }
}
