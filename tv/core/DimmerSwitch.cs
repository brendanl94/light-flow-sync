using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LightFlowSync.Core
{
    /// <summary>
    /// A Hue dimmer switch: its buttons by service id, each with what it does
    /// while sync runs. While the TV streams, the bridge's own action for a
    /// press is overwritten by the next packet, so sync acts on it instead.
    /// </summary>
    public sealed class DimmerSwitch
    {
        public const string Up = "up", Down = "down", Off = "off", Power = "power", On = "on", Hue = "hue";
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyDictionary<string, string> Roles { get; }

        public DimmerSwitch(string id, string name, IDictionary<string, string> roles)
        {
            Id = id; Name = name;
            Roles = new Dictionary<string, string>(roles, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The first switch (RWL020, RWL021) has On, Brighten, Dim and Off. The
        /// second (RWL022) has one power button, Brighten, Dim and a Hue button.
        /// </summary>
        public static string RoleOf(string modelId, int controlId)
        {
            bool first = modelId == "RWL020" || modelId == "RWL021";
            switch (controlId)
            {
                case 1: return first ? On : Power;
                case 2: return Up;
                case 3: return Down;
                case 4: return first ? Off : Hue;
                default: return null;
            }
        }

        /// <summary>A device the menu offers: a switch with buttons whose product is a dimmer switch.</summary>
        public static bool IsDimmer(JToken device)
        {
            string model = (string)device?["product_data"]?["model_id"] ?? "";
            string product = (string)device?["product_data"]?["product_name"] ?? "";
            int buttons = (device?["services"] as JArray ?? new JArray()).Count(s => (string)s["rtype"] == "button");
            return buttons >= 4 && (model.StartsWith("RWL", StringComparison.OrdinalIgnoreCase)
                || product.IndexOf("dimmer", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>The device and its button resources, or null when the device is not a dimmer switch.</summary>
        public static DimmerSwitch From(JToken device, JArray buttons)
        {
            if (device == null || !IsDimmer(device)) return null;
            string id = (string)device["id"];
            string model = (string)device["product_data"]?["model_id"] ?? "";
            var own = new HashSet<string>((device["services"] as JArray ?? new JArray())
                .Where(s => (string)s["rtype"] == "button").Select(s => (string)s["rid"]).Where(r => r != null), StringComparer.OrdinalIgnoreCase);
            var roles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (JToken button in buttons ?? new JArray())
            {
                string rid = (string)button["id"];
                JToken control = button["metadata"]?["control_id"];
                if (rid == null || !own.Contains(rid) || control == null || control.Type != JTokenType.Integer) continue;
                string role = RoleOf(model, (int)control);
                if (role != null) roles[rid] = role;
            }
            return new DimmerSwitch(id, TvSettings.CleanName((string)device["metadata"]?["name"]) ?? "Dimmer switch", roles);
        }
    }

    /// <summary>The bridge's button presses, for sessions that follow a dimmer switch.</summary>
    public interface ISwitchEvents
    {
        /// <summary>The switch with this device id, or null when the bridge no longer has it.</summary>
        DimmerSwitch Switch(string deviceId, CancellationToken token);
        /// <summary>
        /// Calls back with (button id, event) for each button report until the
        /// token is cancelled or the bridge closes the stream. Throws when the
        /// stream cannot be opened.
        /// </summary>
        void Listen(Action<string, string> onButton, CancellationToken token);
    }

    /// <summary>
    /// Reads the bridge's server-sent events: lines, a blank line ends an event,
    /// lines starting with ':' are comments. Each event's data is a JSON array of
    /// updates; button reports are passed on. A line or event over 64 KiB is
    /// dropped, never buffered without limit.
    /// </summary>
    public sealed class EventStreamParser
    {
        public const int MaxEventBytes = 64 * 1024;
        private readonly Action<string, string> _onButton;
        private readonly List<byte> _line = new List<byte>();
        private readonly StringBuilder _data = new StringBuilder();
        private bool _overflow;

        public EventStreamParser(Action<string, string> onButton) { _onButton = onButton; }

        public void Feed(byte[] buffer, int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = buffer[i];
                if (b == (byte)'\n') { Line(); continue; }
                if (b == (byte)'\r') continue;
                if (_line.Count >= MaxEventBytes) { _overflow = true; continue; }
                _line.Add(b);
            }
        }

        private void Line()
        {
            string line = Encoding.UTF8.GetString(_line.ToArray());
            _line.Clear();
            if (line.Length == 0) { Dispatch(); return; }
            if (line[0] == ':') return;
            if (!line.StartsWith("data:", StringComparison.Ordinal)) return;
            string value = line.Substring(5);
            if (value.StartsWith(" ", StringComparison.Ordinal)) value = value.Substring(1);
            if (_data.Length + value.Length > MaxEventBytes) { _overflow = true; return; }
            if (_data.Length > 0) _data.Append('\n');
            _data.Append(value);
        }

        private void Dispatch()
        {
            string data = _data.ToString();
            bool overflow = _overflow;
            _data.Clear(); _overflow = false;
            if (overflow || data.Length == 0) return;
            JArray events;
            try
            {
                using (var reader = new JsonTextReader(new System.IO.StringReader(data)) { MaxDepth = 32 })
                    events = JToken.ReadFrom(reader) as JArray;
            }
            catch (JsonException) { return; }
            if (events == null) return;
            foreach (JToken update in events)
            {
                if ((string)update?["type"] != "update") continue;
                foreach (JToken resource in update["data"] as JArray ?? new JArray())
                {
                    if ((string)resource?["type"] != "button") continue;
                    string id = (string)resource["id"];
                    JToken button = resource["button"];
                    string ev = (string)button?["button_report"]?["event"] ?? (string)button?["last_event"];
                    if (id != null && ev != null) _onButton(id, ev);
                }
            }
        }
    }

    /// <summary>
    /// Follows one dimmer switch while a session streams. Brighten and Dim step
    /// the sync brightness on a press and while held; Off (or the power button)
    /// ends the session with <see cref="SessionEnd.Switch"/>. Reconnects while
    /// the session lasts; a switch that is gone stops it quietly.
    /// </summary>
    internal sealed class SwitchWatch
    {
        public const double RetrySeconds = 2, SlowRetrySeconds = 5;
        private readonly ISwitchEvents _events;
        private readonly string _deviceId;
        private readonly Action<int> _step;
        private readonly Action<string> _log;
        private readonly CancellationToken _token;
        private volatile string _verdict;

        public SwitchWatch(ISwitchEvents events, string deviceId, Action<int> step, Action<string> log, CancellationToken token)
        { _events = events; _deviceId = deviceId; _step = step; _log = log ?? (_ => { }); _token = token; }

        /// <summary>Null while sync goes on; <see cref="SessionEnd.Switch"/> once Off was pressed.</summary>
        public string Check() { return _verdict; }

        public void Run()
        {
            DimmerSwitch device = null;
            int failures = 0;
            while (!_token.IsCancellationRequested)
            {
                try
                {
                    if (device == null)
                    {
                        device = _events.Switch(_deviceId, _token);
                        if (device == null) { _log("Dimmer switch: the chosen switch is not on the bridge any more."); return; }
                        _log("Dimmer switch: following " + device.Name + ".");
                    }
                    _events.Listen((id, ev) => Handle(device, id, ev), _token);
                    failures = 0;
                }
                catch (OperationCanceledException) { return; }
                catch (BridgeAccessException) { return; }
                catch (BridgeIdentityException) { return; }
                catch (Exception) { failures++; }
                if (_verdict != null) return;
                double wait = failures > 2 ? SlowRetrySeconds : RetrySeconds;
                if (_token.WaitHandle.WaitOne(TimeSpan.FromSeconds(wait))) return;
            }
        }

        internal void Handle(DimmerSwitch device, string buttonId, string ev)
        {
            if (_verdict != null || !device.Roles.TryGetValue(buttonId, out string role)) return;
            bool press = ev == "initial_press", held = ev == "repeat";
            switch (role)
            {
                case DimmerSwitch.Up: if (press || held) _step(1); break;
                case DimmerSwitch.Down: if (press || held) _step(-1); break;
                case DimmerSwitch.Off:
                case DimmerSwitch.Power:
                    if (press) { _verdict = SessionEnd.Switch; _log("Dimmer switch: Off pressed; stopping sync."); }
                    break;
            }
        }
    }

    public sealed partial class BridgeClient : ISwitchEvents
    {
        public DimmerSwitch Switch(string deviceId, CancellationToken token)
        {
            JArray devices;
            try { devices = Clip(HttpMethod.Get, "device/" + EscapeId(deviceId), null, token); }
            catch (BridgeHttpException ex) when (ex.Status == 404) { return null; }
            JToken device = devices.FirstOrDefault();
            return device == null ? null : DimmerSwitch.From(device, Clip(HttpMethod.Get, "button", null, token));
        }

        public void Listen(Action<string, string> onButton, CancellationToken token)
        {
            using (var http = new HttpClient(_newHandler(), true)
            {
                BaseAddress = new UriBuilder("https", _settings.Ip, _settings.HttpsPort).Uri,
                Timeout = Timeout.InfiniteTimeSpan
            })
            using (var request = new HttpRequestMessage(HttpMethod.Get, "/eventstream/clip/v2"))
            using (var opening = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                // Never log the request or the stream: an error could echo the key.
                request.Headers.Accept.ParseAdd("text/event-stream");
                request.Headers.Add("hue-application-key", _settings.Username);
                opening.CancelAfter(_settings.HttpTimeoutMs);
                HttpResponseMessage response;
                try { response = http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, opening.Token).GetAwaiter().GetResult(); }
                catch (HttpRequestException)
                {
                    Exception trustFailure = _trustFailure;
                    if (trustFailure != null) throw trustFailure;
                    throw new BridgeConnectionException("Could not open the bridge's event stream.");
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                { throw new BridgeConnectionException("The bridge's event stream did not open in time."); }
                using (response)
                {
                    int status = (int)response.StatusCode;
                    if (status == 401 || status == 403) throw new BridgeAccessException();
                    if (!response.IsSuccessStatusCode) throw new BridgeHttpException(status);
                    var parser = new EventStreamParser(onButton);
                    // A blocking read ends when the session ends: the token closes the reply.
                    using (token.Register(response.Dispose))
                    {
                        try
                        {
                            using (var stream = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                            {
                                var chunk = new byte[4096];
                                int read;
                                while ((read = stream.Read(chunk, 0, chunk.Length)) > 0) parser.Feed(chunk, read);
                            }
                            // Closing the reply on cancel can look like the end of the stream.
                            token.ThrowIfCancellationRequested();
                        }
                        catch (Exception ex) when (token.IsCancellationRequested && (ex is System.IO.IOException || ex is ObjectDisposedException || ex is HttpRequestException))
                        { token.ThrowIfCancellationRequested(); }
                        catch (Exception ex) when (ex is System.IO.IOException || ex is ObjectDisposedException || ex is HttpRequestException)
                        { throw new BridgeConnectionException("The bridge's event stream closed."); }
                    }
                }
            }
        }
    }
}
