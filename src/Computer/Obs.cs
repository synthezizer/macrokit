// OBS, the streaming and recording app, through the remote control that is built into it (version 28 or newer). It never leaves this PC.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    /// <summary>What OBS is doing right now.</summary>
    public class ObsState
    {
        public bool Connected;
        public string Problem = "";   // why there is no connection, in plain words
        public string ShortProblem = "obs closed";   // the same, short enough for a key

        public bool Live, Reconnecting, Recording, RecordingPaused, VirtualCamera;
        public bool ClipsPossible, ClipsReady;   // OBS calls this the replay buffer: possible = set up in OBS, ready = running
        public double LiveSeconds, RecordingSeconds;   // when it was measured
        public double DroppedPercent;
        public DateTime MeasuredAt = DateTime.UtcNow;

        public string Scene = "";
        public string[] Scenes = { };   // in the order OBS shows them
        public Dictionary<string, bool> Muted = new();   // everything with sound, and whether it is muted
        public Dictionary<string, (int id, bool shown)> Sources = new();   // what is in the current scene
        public string Microphone;   // the first microphone, if there is one

        double SinceMeasured => (DateTime.UtcNow - MeasuredAt).TotalSeconds;
        public TimeSpan LiveTime => TimeSpan.FromSeconds(LiveSeconds + SinceMeasured);
        public TimeSpan RecordingTime => TimeSpan.FromSeconds(RecordingSeconds + (RecordingPaused ? 0 : SinceMeasured));
    }

    /// <summary>Keeps a connection to OBS while a key needs it, reads what it is doing and tells it what to do.</summary>
    public class Obs
    {
        // OBS keeps its own port and password here. Reading them saves the user from copying a password, and MacroKit never stores it
        public static string SettingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"obs-studio\plugin_config\obs-websocket\config.json");
        public static Func<bool> IsOpen = () => Process.GetProcessesByName("obs64").Length > 0;

        public volatile ObsState Now = new();
        public volatile bool Wanted;
        public DateTime ClipSavedAt;
        /// <summary>Something may look different now.</summary>
        public event Action Changed;
        /// <summary>The connection came, went, or fails for another reason than before.</summary>
        public event Action ConnectionChanged;

        // the kinds of messages in OBS's protocol
        const int Hello = 0, Identify = 1, Identified = 2, Event = 5, Request = 6, Response = 7;
        const int WrongPassword = 4009;
        const int EventKinds = 1 | 4 | 8 | 64 | 128;   // general, scenes, sound sources, outputs, things in a scene

        readonly SemaphoreSlim wake = new(0), sending = new(1);
        readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> waiting = new();
        volatile ClientWebSocket socket;

        public void Start() => Task.Run(Loop);

        /// <summary>Look again now instead of within a second.</summary>
        public void Refresh() => wake.Release();

        async Task Loop()
        {
            while (true)
            {
                if (Wanted)
                {
                    var (problem, shortProblem) = ("open obs to use the stream keys", "obs closed");
                    try
                    {
                        if (IsOpen())
                        {
                            await StayConnected();
                            (problem, shortProblem) = ("obs closed the connection", "obs closed");
                        }
                    }
                    catch (Exception error)
                    {
                        (problem, shortProblem) = (error is ObsProblem ? error.Message : WhyNotConnected(), "set up obs");
                    }
                    Show(new ObsState { Problem = problem, ShortProblem = shortProblem });
                }
                await Pause(Wanted ? 3000 : 500);
            }
        }

        class ObsProblem : Exception
        {
            public ObsProblem(string text) : base(text) { }
        }

        static string WhyNotConnected()
        {
            var (_, _, on) = ReadObsSettings();
            return on ? "can't reach obs. is its websocket server on?" : "the websocket server in obs is off";
        }

        static (int port, string password, bool on) ReadObsSettings()
        {
            try
            {
                using var file = new FileStream(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var json = JsonDocument.Parse(file);
                var root = json.RootElement;
                int port = root.TryGetProperty("server_port", out var number) ? number.GetInt32() : 4455;
                return (port, Text(root, "server_password"), Yes(root, "server_enabled"));
            }
            catch
            {
                return (4455, "", false);
            }
        }

        async Task Pause(int milliseconds)
        {
            await wake.WaitAsync(milliseconds);
            while (wake.Wait(0))
            {
            }   // many wishes in a row are one look
        }

        void Show(ObsState state)
        {
            var before = Now;
            Now = state;
            if (before.Connected != state.Connected || before.Problem != state.Problem)
            {
                ConnectionChanged?.Invoke();
            }
            Changed?.Invoke();
        }

        // ---- the connection ----
        async Task StayConnected()
        {
            var (port, password, _) = ReadObsSettings();
            using var connection = new ClientWebSocket();
            connection.Options.Proxy = null;
            try
            {
                using (var limit = new CancellationTokenSource(5000))
                {
                    await connection.ConnectAsync(new Uri("ws://127.0.0.1:" + port), limit.Token);
                    await LogIn(connection, password, limit.Token);
                }
                socket = connection;
                var reading = ReadMessages(connection);
                while (Wanted && !reading.IsCompleted)
                {
                    var state = await ReadState();
                    if (reading.IsCompleted)
                    {
                        break;
                    }
                    Show(state);
                    await Pause(1000);
                }
            }
            finally
            {
                socket = null;
                connection.Abort();
                foreach (var id in waiting.Keys)
                {
                    if (waiting.TryRemove(id, out var answer))
                    {
                        answer.TrySetCanceled();
                    }
                }
            }
        }

        // OBS says hello with two random texts. The answer proves we know the password without sending it
        static async Task LogIn(ClientWebSocket connection, string password, CancellationToken stop)
        {
            var hello = await ReadMessage(connection, stop);
            if (hello.GetProperty("op").GetInt32() != Hello)
            {
                throw new ObsProblem("something else than obs answered");
            }
            var data = new Dictionary<string, object> { ["rpcVersion"] = 1, ["eventSubscriptions"] = EventKinds };
            if (hello.GetProperty("d").TryGetProperty("authentication", out var login))
            {
                data["authentication"] = Answer(password, Text(login, "salt"), Text(login, "challenge"));
            }
            await Send(connection, Identify, data, stop);
            try
            {
                if ((await ReadMessage(connection, stop)).GetProperty("op").GetInt32() != Identified)
                {
                    throw new ObsProblem("obs did not let macrokit in");
                }
            }
            catch (EndOfStreamException) when ((int?)connection.CloseStatus == WrongPassword)
            {
                throw new ObsProblem("obs did not accept the password. restart obs and try again");
            }
        }

        public static string Answer(string password, string salt, string challenge)
        {
            static string Hash(string text) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            return Hash(Hash(password + salt) + challenge);
        }

        static Task Send(ClientWebSocket connection, int kind, object data, CancellationToken stop) =>
            connection.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new
            {
                op = kind,
                d = data
            }), WebSocketMessageType.Text, true, stop);

        static async Task<JsonElement> ReadMessage(ClientWebSocket connection, CancellationToken stop)
        {
            var buffer = new byte[16384];
            using var message = new MemoryStream();
            while (true)
            {
                var part = await connection.ReceiveAsync(buffer, stop);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    throw new EndOfStreamException();
                }
                message.Write(buffer, 0, part.Count);
                if (message.Length > 8_000_000)
                {
                    throw new InvalidDataException("message too long");
                }
                if (part.EndOfMessage)
                {
                    using var json = JsonDocument.Parse(message.ToArray());
                    return json.RootElement.Clone();
                }
            }
        }

        async Task ReadMessages(ClientWebSocket connection)
        {
            try
            {
                while (true)
                {
                    var message = await ReadMessage(connection, default);
                    int kind = message.GetProperty("op").GetInt32();
                    var data = message.GetProperty("d");
                    if (kind == Response && waiting.TryRemove(Text(data, "requestId"), out var answer))
                    {
                        answer.TrySetResult(data);
                    }
                    else if (kind == Event)
                    {
                        if (Text(data, "eventType") == "ReplayBufferSaved")
                        {
                            ClipSavedAt = DateTime.UtcNow;
                        }
                        Refresh();
                    }
                }
            }
            catch { }   // closed, by OBS or by us
            Refresh();
        }

        // ---- asking and telling ----
        /// <summary>Sends one request. Data is null if OBS said no, and then Error says why.</summary>
        async Task<(JsonElement? Data, string Error)> Ask(string request, object data = null)
        {
            var connection = socket;
            if (connection == null)
            {
                return (null, Now.Problem == "" ? "obs is not connected" : Now.Problem);
            }
            var id = Guid.NewGuid().ToString("N");
            var answer = waiting[id] = new(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                using var limit = new CancellationTokenSource(5000);
                await sending.WaitAsync(limit.Token);
                try
                {
                    await Send(connection, Request, new
                    {
                        requestType = request,
                        requestId = id,
                        requestData = data ?? new
                        {
                        }
                    }, limit.Token);
                }
                finally
                {
                    sending.Release();
                }
                var reply = await answer.Task.WaitAsync(limit.Token);
                var status = reply.GetProperty("requestStatus");
                if (!Yes(status, "result"))
                {
                    return (null, Text(status, "comment") is { Length: > 0 } why ? why : "obs could not do that");
                }
                return (reply.TryGetProperty("responseData", out var content) ? content : default(JsonElement), null);
            }
            finally
            {
                waiting.TryRemove(id, out _);
            }
        }

        /// <summary>Tells OBS to do something. Gives back what went wrong, or null.</summary>
        public async Task<string> Tell(string request, object data = null)
        {
            try
            {
                var error = (await Ask(request, data)).Error;
                Refresh();
                return error;
            }
            catch (Exception)
            {
                return "obs did not answer";
            }
        }

        public Task<string> ShowScene(string name)
        {
            // capitals don't matter to people, but they do to OBS
            var scene = Now.Scenes.FirstOrDefault(known => known == name) ?? Now.Scenes.FirstOrDefault(known => known.Equals(name, StringComparison.OrdinalIgnoreCase));
            return Now.Connected && scene == null ? Task.FromResult("there is no scene \"" + name + "\" in obs") : Tell("SetCurrentProgramScene", new
            {
                sceneName = scene ?? name
            });
        }

        public Task<string> ToggleMute(string source) => Tell("ToggleInputMute", new { inputName = source });

        public Task<string> ToggleSource(string source)
        {
            var now = Now;
            return now.Sources.TryGetValue(source, out var item) ?
                Tell("SetSceneItemEnabled", new
                {
                    sceneName = now.Scene,
                    sceneItemId = item.id,
                    sceneItemEnabled = !item.shown
                }) :
                Task.FromResult("\"" + source + "\" is not in this scene");
        }

        /// <summary>Saves the last moments as a video. If OBS isn't keeping them yet, this starts that.</summary>
        public Task<string> SaveClip() => Tell(Now.ClipsReady ? "SaveReplayBuffer" : "StartReplayBuffer");

        // ---- what is it doing ----
        async Task<ObsState> ReadState()
        {
            var state = new ObsState { Connected = true, ShortProblem = null };
            if ((await Ask("GetStreamStatus")).Data is { } stream)
            {
                state.Live = Yes(stream, "outputActive");
                state.Reconnecting = Yes(stream, "outputReconnecting");
                state.LiveSeconds = Number(stream, "outputDuration") / 1000;
                double frames = Number(stream, "outputTotalFrames");
                state.DroppedPercent = frames > 0 ? 100 * Number(stream, "outputSkippedFrames") / frames : 0;
            }
            if ((await Ask("GetRecordStatus")).Data is { } record)
            {
                state.Recording = Yes(record, "outputActive");
                state.RecordingPaused = Yes(record, "outputPaused");
                state.RecordingSeconds = Number(record, "outputDuration") / 1000;
            }
            state.MeasuredAt = DateTime.UtcNow;
            if ((await Ask("GetVirtualCamStatus")).Data is { } camera)
            {
                state.VirtualCamera = Yes(camera, "outputActive");
            }
            if ((await Ask("GetReplayBufferStatus")).Data is { } clips)
            {   // OBS answers with an error if this isn't set up
                state.ClipsPossible = true;
                state.ClipsReady = Yes(clips, "outputActive");
            }
            if ((await Ask("GetSceneList")).Data is { } scenes)
            {
                state.Scene = Text(scenes, "currentProgramSceneName");
                state.Scenes = Items(scenes, "scenes").Select(scene => Text(scene, "sceneName")).Reverse().ToArray();   // OBS counts from the bottom
            }
            if (state.Scene != "" && (await Ask("GetSceneItemList", new { sceneName = state.Scene })).Data is { } items)
            {
                foreach (var item in Items(items, "sceneItems"))
                {
                    state.Sources[Text(item, "sourceName")] = ((int)Number(item, "sceneItemId"), Yes(item, "sceneItemEnabled"));
                }
            }
            if ((await Ask("GetInputList")).Data is { } inputs)
            {
                foreach (var input in Items(inputs, "inputs"))
                {
                    var name = Text(input, "inputName");
                    if ((await Ask("GetInputMute", new { inputName = name })).Data is { } sound)
                    {   // an error means it has no sound
                        state.Muted[name] = Yes(sound, "inputMuted");
                        if (Text(input, "inputKind").Contains("input_capture"))
                        {
                            state.Microphone ??= name;
                        }
                    }
                }
            }
            return state;
        }

        static string Text(JsonElement from, string name) => from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : "";
        static bool Yes(JsonElement from, string name) => from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
        static double Number(JsonElement from, string name) => from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
        static JsonElement[] Items(JsonElement from, string name) => from.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().ToArray() : Array.Empty<JsonElement>();
    }
}
