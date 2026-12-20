using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using ParaDesk.Diagnostics;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace ParaDesk.Core
{
    // One stdio session per client. Only framed JSON-RPC messages go to stdout.
    internal sealed class McpServer
    {
        private const int MaxLine = 1024 * 1024;
        private const string Latest = "2025-11-25";
        private readonly Dictionary<string, Tool> _tools;
        private bool _initialized;

        private readonly Func<ControlRequest, ControlResponse> _execute;

        internal McpServer(bool readOnly, Func<ControlRequest, ControlResponse> execute)
        {
            _execute = execute;
            _tools = Tools().Where(t => !readOnly || t.ReadOnly).ToDictionary(t => t.Name);
        }

        internal static string Configuration()
        {
            var args = new[] { "--mcp" };
            return Serialize(new { mcpServers = new { paradesk = new { command = AppInfo.ExecutablePath, args } } });
        }

        internal static string Serialize(object value)
        {
            return new JavaScriptSerializer().Serialize(value);
        }

        internal static int Run(bool readOnly)
        {
            var server = new McpServer(readOnly, Cli.Execute);
            var utf8 = new UTF8Encoding(false);
            try
            {
                using (var input = new StreamReader(Console.OpenStandardInput(), utf8))
                using (var output = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = true, NewLine = "\n" })
                {
                    var line = new StringBuilder();
                    int c;
                    while ((c = input.Read()) >= 0)
                    {
                        if (c == '\n')
                        {
                            server.Process(line.ToString(), output);
                            line.Clear();
                        }
                        else if (line.Length < MaxLine) line.Append((char)c);
                        else
                        {
                            while ((c = input.Read()) >= 0 && c != '\n') { }
                            line.Clear();
                            output.WriteLine(Serialize(Error(null, -32600, "Message too large")));
                        }
                    }
                    if (line.Length > 0) server.Process(line.ToString(), output);
                }
                return ExitCodes.Ok;
            }
            catch (IOException) { return ExitCodes.Failed; }
        }

        internal void Process(string line, TextWriter output)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            object id = null;
            object response;
            try
            {
                Map request;
                try { request = new JavaScriptSerializer { RecursionLimit = 32 }.DeserializeObject(line) as Map; }
                catch (Exception)
                {
                    output.WriteLine(Serialize(Error(null, -32700, "Parse error")));
                    return;
                }
                if (request == null || Value(request, "jsonrpc") as string != "2.0"
                    || !(Value(request, "method") is string))
                    response = Error(null, -32600, "Invalid request");
                else
                {
                    if (!request.TryGetValue("id", out id)) return; // notifications, including notifications/initialized
                    if (!(id is string || id is int || id is long))
                        response = Error(null, -32600, "Invalid request ID");
                    else
                        response = Dispatch(id, (string)request["method"], Value(request, "params"));
                }
            }
            catch (Exception ex)
            {
                Log.Error("MCP", ex);
                response = Error(id, -32603, "Internal error");
            }
            output.WriteLine(Serialize(response));
        }

        private static object Value(Map map, string key)
        {
            object value;
            return map.TryGetValue(key, out value) ? value : null;
        }

        private static object Error(object id, int code, string message)
        {
            return new { jsonrpc = "2.0", id, error = new { code, message } };
        }

        private static object Result(object id, object result)
        {
            return new { jsonrpc = "2.0", id, result };
        }

        private object Dispatch(object id, string method, object parameters)
        {
            if (parameters != null && !(parameters is Map)) return Error(id, -32602, "Expected object params");
            var p = parameters as Map ?? new Map();
            if (method == "ping") return Result(id, new { });
            if (method == "initialize")
            {
                var version = Value(p, "protocolVersion") as string;
                if (string.IsNullOrEmpty(version)) return Error(id, -32602, "Missing protocolVersion");
                if (_initialized) return Error(id, -32600, "Already initialized");
                _initialized = true;
                return Result(id, new {
                    protocolVersion = version == "2024-11-05" || version == "2025-03-26" || version == "2025-06-18"
                        ? version : Latest,
                    capabilities = new { tools = new { listChanged = false } },
                    serverInfo = new { name = "paradesk", version = AppInfo.Version }
                });
            }
            if (!_initialized) return Error(id, -32002, "Initialize first");
            if (method == "tools/list") return Result(id, new { tools = _tools.Values.Select(t => t.Schema()).ToArray() });
            if (method != "tools/call") return Error(id, -32601, "Method not found");

            Tool tool;
            if (!_tools.TryGetValue(Value(p, "name") as string ?? "", out tool))
                return Error(id, -32602, "Unknown or unavailable tool");
            var args = p.ContainsKey("arguments") ? p["arguments"] as Map : new Map();
            string error = tool.Validate(args);
            if (error != null) return Error(id, -32602, error);

            ControlResponse result;
            try { result = tool.Invoke(args, _execute); }
            catch (Exception ex)
            {
                Log.Error("MCP " + tool.Name, ex);
                result = ControlResponse.Fail(ExitCodes.Failed, ex.Message);
            }
            bool offlineStatus = tool.Command == "status" && result.ExitCode == ExitCodes.NotRunning;
            var text = string.IsNullOrEmpty(result.Json) ? ControlProtocol.ToJson(result) : result.Json;
            return Result(id, new {
                content = new[] { new { type = "text", text } },
                isError = !result.Ok && !offlineStatus
            });
        }

        // The same definitions drive inputSchema, argument validation and CLI option mapping.
        private sealed class Field
        {
            public string Name;
            public string Type;
            public string Description;
            public bool Required;
            public string[] Choices;

            public object Schema()
            {
                var schema = new Map { { "type", Type }, { "description", Description } };
                if (Choices != null) schema["enum"] = Choices;
                if (Name == "confirm") schema["enum"] = new[] { true };
                if (Type == "string") { schema["minLength"] = 1; schema["maxLength"] = 4096; }
                return schema;
            }
        }

        private sealed class Tool
        {
            public string Command;
            public string Description;
            public bool ReadOnly;
            public Field[] Fields;
            public string Name => "paradesk_" + Command.Replace('-', '_');

            public object Schema()
            {
                return new {
                    name = Name, description = Description,
                    inputSchema = new {
                        type = "object", additionalProperties = false,
                        properties = Fields.ToDictionary(f => f.Name, f => f.Schema()),
                        required = Fields.Where(f => f.Required).Select(f => f.Name).ToArray()
                    },
                    annotations = new {
                        readOnlyHint = ReadOnly, destructiveHint = Command == "close" || Command == "quit",
                        openWorldHint = false
                    }
                };
            }

            public string Validate(Map args)
            {
                if (args == null) return "Expected an arguments object";
                if (args.Keys.Any(key => !Fields.Any(f => f.Name == key))) return "Unexpected argument";
                foreach (var field in Fields)
                {
                    object value;
                    if (!args.TryGetValue(field.Name, out value))
                    {
                        if (field.Required) return "Missing " + field.Name;
                        continue;
                    }
                    if (field.Type == "boolean")
                    {
                        if (!(value is bool)) return "Expected boolean " + field.Name;
                        if (field.Name == "confirm" && !(bool)value) return "Explicit confirmation required";
                    }
                    else
                    {
                        var s = value as string;
                        if (string.IsNullOrWhiteSpace(s) || s.Length > 4096 || s.Contains("\0")
                            || (field.Choices != null && !field.Choices.Contains(s))) return "Invalid " + field.Name;
                    }
                }
                if (Command == "record" && args.ContainsKey("target") && (string)args["action"] != "start")
                    return "target applies only to start";
                if (Command == "notify" && !args.ContainsKey("title") && !args.ContainsKey("body"))
                    return "Specify title or body";
                return null;
            }

            public ControlResponse Invoke(Map args, Func<ControlRequest, ControlResponse> execute)
            {
                if (Command == "profiles") return Cli.Profiles();
                if (Command == "probe")
                {
                    var report = SystemStatus.Inspect();
                    return ControlResponse.Success(null, Serialize(new {
                        appVersion = AppInfo.Version, editionId = report.EditionId, buildNumber = report.BuildNumber,
                        blocked = report.Blocked, needsSetup = report.NeedsSetup,
                        insideChildSession = report.InsideChildSession, childSessionExists = report.HasExistingSession,
                        childSessionsEnabled = report.ChildSessionsEnabled, termServiceRunning = report.TermServiceRunning,
                        rdpListenerEnabled = report.RdpListenerEnabled, rdpControlRegistered = report.RdpControlRegistered,
                        wgcSupported = ProbeCommand.WgcSupported(),
                        nextAction = report.Blocked || report.NeedsSetup ? report.NextAction : null,
                        monitors = MonitorService.Enumerate().Select(m => new {
                            device = m.DeviceName, name = MonitorNaming.NameOf(m), primary = m.IsPrimary,
                            width = m.Bounds.Width, height = m.Bounds.Height
                        }).ToArray()
                    }));
                }

                var rest = new List<string> { "--json" };
                foreach (var field in Fields)
                {
                    object value;
                    if (!args.TryGetValue(field.Name, out value) || field.Name == "confirm") continue;
                    if (field.Name == "action") rest.Add((string)value);
                    else if (value is bool)
                    {
                        if ((bool)value) rest.Add("--" + field.Name);
                    }
                    else
                    {
                        rest.Add("--" + field.Name);
                        rest.Add((string)value);
                    }
                }
                string error;
                var request = Cli.BuildRequest("--" + Command, rest, out error);
                return request == null ? ControlResponse.Fail(ExitCodes.Usage, error) : execute(request);
            }
        }

        private static Field Text(string name, string description, params string[] choices)
        {
            return new Field { Name = name, Type = "string", Description = description,
                Required = name == "action", Choices = choices.Length > 0 ? choices : null };
        }

        private static Field Flag(string name, string description)
        {
            return new Field { Name = name, Type = "boolean", Description = description, Required = name == "confirm" };
        }

        private static Tool Define(string command, string description, params Field[] fields)
        {
            return new Tool { Command = command, Description = description, Fields = fields,
                ReadOnly = command == "status" || command == "profiles" || command == "probe" };
        }

        private static IEnumerable<Tool> Tools()
        {
            yield return Define("status", "Get ParaDesk state, including running, attached, recording and current profile.");
            yield return Define("profiles", "List saved desktop profile names and the active profile.");
            yield return Define("probe", "Inspect Windows prerequisites and monitors without opening a session transport.");
            yield return Define("start", "Start or reattach the secondary desktop. Requires the ParaDesk app to be running.",
                Text("profile", "Existing profile name."), Flag("wait", "Wait up to 100 seconds for sign-in."));
            yield return Define("detach", "Hide the desktop and keep its programs running.");
            yield return Define("show", "Show the running ParaDesk management window.");
            yield return Define("view-only", "Control whether mouse and keyboard input is blocked on the secondary desktop.",
                Text("action", "View-only mode.", "on", "off", "toggle"));
            yield return Define("topmost", "Control whether the desktop window stays above other windows.",
                Text("action", "Always-on-top mode.", "on", "off", "toggle"));
            yield return Define("record", "Control local screen recording. Recording a monitor may include other applications.",
                Text("action", "Recording action.", "start", "pause", "resume", "stop"),
                Text("target", "Only for start. Defaults to the secondary desktop window.", "desktop", "monitor"));
            yield return Define("screenshot", "Save a PNG of the attached secondary desktop to the configured folder and return its path.");
            yield return Define("notify", "Display a local notification. Supply title or body.",
                Text("title", "Notification title."), Text("body", "Notification body."),
                Text("level", "Severity.", "info", "warn", "error"), Flag("sound", "Play a sound."));
            yield return Define("close", "Sign out of the secondary desktop, ending all its programs. Unsaved work may be lost.",
                Flag("confirm", "Set true only after the user explicitly approves signing out."));
            yield return Define("quit", "Exit ParaDesk, finalizing recordings and detaching the secondary desktop.",
                Flag("confirm", "Set true only after the user explicitly approves exiting ParaDesk."));
        }
    }
}
