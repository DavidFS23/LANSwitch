using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LANSwitch.Services;

public sealed record IpcStateSnapshot(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("protocol")] int Protocol,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("isSwitching")] bool IsSwitching,
    [property: JsonPropertyName("isElevated")] bool IsElevated,
    [property: JsonPropertyName("pairConfigured")] bool PairConfigured,
    [property: JsonPropertyName("activeName")] string? ActiveName,
    [property: JsonPropertyName("activeSpeed")] string? ActiveSpeed,
    [property: JsonPropertyName("pairAName")] string? PairAName,
    [property: JsonPropertyName("pairBName")] string? PairBName)
{
    public static IpcStateSnapshot Create(
        string state,
        bool isSwitching,
        bool isElevated,
        bool pairConfigured,
        string? activeName,
        string? activeSpeed,
        string? pairAName,
        string? pairBName) =>
        new("state", 1, state, isSwitching, isElevated, pairConfigured, activeName, activeSpeed, pairAName, pairBName);
}

public sealed record IpcErrorMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message)
{
    public static IpcErrorMessage Create(string code, string message) =>
        new("error", code, message);
}

/// <summary>
/// Event-driven local Named Pipe IPC server using newline-delimited JSON (UTF-8).
/// Allows standard-user integrations (such as the Stream Deck plugin) running as the
/// same Windows user to receive live state updates and request a safe A/B pair swap
/// even when LANSwitch itself runs elevated.
/// </summary>
public sealed class IpcServer : IDisposable
{
    public const int ProtocolVersion = 1;
    private const int MaxClients = 4;
    private const int MaxRequestLineLength = 4096;

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _pipeName;
    private readonly Action<IpcClientSession> _onSwapRequested;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _clientsLock = new();
    private readonly List<IpcClientSession> _clients = [];
    private readonly List<Task> _acceptTasks = [];

    private IpcStateSnapshot _latestState = IpcStateSnapshot.Create(
        state: "off",
        isSwitching: false,
        isElevated: ElevationHelper.IsElevated,
        pairConfigured: false,
        activeName: null,
        activeSpeed: null,
        pairAName: null,
        pairBName: null);

    private bool _started;
    private bool _disposed;

    public string PipeName => _pipeName;

    public IpcServer(Action<IpcClientSession> onSwapRequested)
    {
        _pipeName = GetPipeNameForCurrentUser();
        _onSwapRequested = onSwapRequested;
    }

    public static string GetPipeNameForCurrentUser()
    {
        string raw = Environment.UserName ?? string.Empty;
        string sanitized = Regex.Replace(raw.ToLowerInvariant(), @"[^a-z0-9_-]", "_");
        return string.IsNullOrEmpty(sanitized) ? "LANSwitch_IPC" : $"LANSwitch_IPC_{sanitized}";
    }

    public void Start()
    {
        if (_started || _disposed) return;
        _started = true;

        for (int i = 0; i < MaxClients; i++)
        {
            _acceptTasks.Add(Task.Run(() => AcceptLoopAsync(_cts.Token)));
        }
    }

    public void PublishState(IpcStateSnapshot snapshot)
    {
        string payload;
        IpcClientSession[] targets;

        lock (_clientsLock)
        {
            _latestState = snapshot;
            if (_clients.Count == 0) return;
            targets = [.. _clients];
        }

        payload = SerializeLine(snapshot);
        foreach (var client in targets)
        {
            client.EnqueueLine(payload);
        }
    }

    private IpcStateSnapshot GetLatestState()
    {
        lock (_clientsLock)
        {
            return _latestState;
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = CreateSecuredPipe();
                await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                break;
            }
            catch
            {
                pipe?.Dispose();
                try
                {
                    await Task.Delay(500, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                continue;
            }

            // Handle the connected client on its own task and immediately reopen a listener slot.
            var connectedPipe = pipe;
            _ = Task.Run(() => HandleClientAsync(connectedPipe, ct), CancellationToken.None);
        }
    }

    private const uint SddlRevision1 = 1;
    private const uint SeKernelObject = 6;
    private const uint LabelSecurityInformation = 0x00000010;

    private NamedPipeServerStream CreateSecuredPipe()
    {
        var security = new PipeSecurity();

        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User;
        if (userSid is not null)
        {
            // Allow the same interactive user account (including non-elevated Medium IL clients)
            // to read and write messages without granting CreateNewInstance (anti-squatting).
            security.AddAccessRule(new PipeAccessRule(
                userSid,
                PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize,
                AccessControlType.Allow));
        }

        var adminSid = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        security.AddAccessRule(new PipeAccessRule(
            adminSid,
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        var systemSid = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        security.AddAccessRule(new PipeAccessRule(
            systemSid,
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        var pipe = NamedPipeServerStreamAcl.Create(
            _pipeName,
            PipeDirection.InOut,
            MaxClients,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: 0,
            outBufferSize: 0,
            security);

        try
        {
            // When LANSwitch runs elevated (High IL), Windows assigns a High mandatory label to
            // new pipes by default, blocking Medium IL clients (like Stream Deck) from writing.
            // Applying ONLY LABEL_SECURITY_INFORMATION avoids requiring SeSecurityPrivilege
            // (unlike PipeSecurity.SetSecurityDescriptorSddlForm with AccessControlSections.Audit).
            if (ElevationHelper.IsElevated)
            {
                ApplyMediumIntegrityLabel(pipe.SafePipeHandle);
            }
            return pipe;
        }
        catch
        {
            pipe.Dispose();
            throw;
        }
    }

    private static void ApplyMediumIntegrityLabel(SafeHandle handle)
    {
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW("S:(ML;;NW;;;ME)", SddlRevision1, out IntPtr pSD, out _))
        {
            return;
        }

        try
        {
            if (GetSecurityDescriptorSacl(pSD, out bool saclPresent, out IntPtr pSacl, out _) && saclPresent)
            {
                _ = SetSecurityInfo(
                    handle,
                    SeKernelObject,
                    LabelSecurityInformation,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    pSacl);
            }
        }
        finally
        {
            _ = LocalFree(pSD);
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string stringSecurityDescriptor,
        uint stringSDRevision,
        out IntPtr securityDescriptor,
        out uint securityDescriptorSize);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetSecurityDescriptorSacl(
        IntPtr pSecurityDescriptor,
        out bool lpbSaclPresent,
        out IntPtr pSacl,
        out bool lpbSaclDefaulted);

    [DllImport("advapi32.dll")]
    private static extern uint SetSecurityInfo(
        SafeHandle handle,
        uint objectType,
        uint securityInfo,
        IntPtr psidOwner,
        IntPtr psidGroup,
        IntPtr pDacl,
        IntPtr pSacl);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private async Task HandleClientAsync(NamedPipeServerStream pipe, CancellationToken ct)
    {
        var session = new IpcClientSession(pipe);
        lock (_clientsLock)
        {
            if (_disposed)
            {
                session.Dispose();
                return;
            }
            _clients.Add(session);
        }

        try
        {
            session.EnqueueLine(SerializeLine(GetLatestState()));

            using var reader = new StreamReader(pipe, Utf8NoBom, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            while (!ct.IsCancellationRequested && pipe.IsConnected)
            {
                string? line = await ReadBoundedLineAsync(reader, MaxRequestLineLength, ct).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                ProcessCommand(line, session);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        catch
        {
            // Client disconnected abruptly or sent invalid stream data.
        }
        finally
        {
            lock (_clientsLock)
            {
                _clients.Remove(session);
            }
            session.Dispose();
        }
    }

    private void ProcessCommand(string line, IpcClientSession session)
    {
        string? commandType;
        try
        {
            using var doc = JsonDocument.Parse(line);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("type", out var typeProp) ||
                typeProp.ValueKind != JsonValueKind.String)
            {
                session.SendError("invalid_request", "Missing command type.");
                return;
            }
            commandType = typeProp.GetString();
        }
        catch (JsonException)
        {
            session.SendError("invalid_request", "Malformed JSON.");
            return;
        }

        if (string.Equals(commandType, "getState", StringComparison.OrdinalIgnoreCase))
        {
            session.EnqueueLine(SerializeLine(GetLatestState()));
        }
        else if (string.Equals(commandType, "swap", StringComparison.OrdinalIgnoreCase))
        {
            _onSwapRequested(session);
        }
        else
        {
            session.SendError("invalid_request", $"Unsupported command: {commandType}");
        }
    }

    private static async Task<string?> ReadBoundedLineAsync(StreamReader reader, int maxLength, CancellationToken ct)
    {
        var sb = new StringBuilder(128);
        char[] single = new char[1];
        while (true)
        {
            int read = await reader.ReadAsync(single.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return sb.Length > 0 ? sb.ToString() : null;
            }

            char ch = single[0];
            if (ch == '\n')
            {
                return sb.ToString();
            }

            if (ch != '\r')
            {
                if (sb.Length >= maxLength)
                {
                    throw new InvalidDataException("IPC line exceeded maximum allowed length.");
                }
                sb.Append(ch);
            }
        }
    }

    private static string SerializeLine<T>(T value) =>
        JsonSerializer.Serialize(value, JsonOptions) + "\n";

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try { _cts.Cancel(); } catch { }

        IpcClientSession[] sessions;
        lock (_clientsLock)
        {
            sessions = [.. _clients];
            _clients.Clear();
        }

        foreach (var session in sessions)
        {
            session.Dispose();
        }

        _cts.Dispose();
    }

    public sealed class IpcClientSession : IDisposable
    {
        private readonly NamedPipeServerStream _pipe;
        private readonly Queue<string> _queue = new();
        private readonly object _queueLock = new();
        private bool _draining;
        private bool _disposed;

        internal IpcClientSession(NamedPipeServerStream pipe)
        {
            _pipe = pipe;
        }

        public void SendError(string code, string message)
        {
            EnqueueLine(SerializeLine(IpcErrorMessage.Create(code, message)));
        }

        internal void EnqueueLine(string lineWithNewline)
        {
            bool startDrain = false;
            lock (_queueLock)
            {
                if (_disposed || !_pipe.IsConnected) return;
                if (_queue.Count > 32)
                {
                    _queue.Dequeue();
                }
                _queue.Enqueue(lineWithNewline);
                if (!_draining)
                {
                    _draining = true;
                    startDrain = true;
                }
            }

            if (startDrain)
            {
                _ = DrainAsync();
            }
        }

        private async Task DrainAsync()
        {
            try
            {
                while (true)
                {
                    string next;
                    lock (_queueLock)
                    {
                        if (_disposed || !_pipe.IsConnected || _queue.Count == 0)
                        {
                            _draining = false;
                            return;
                        }
                        next = _queue.Dequeue();
                    }

                    byte[] bytes = Utf8NoBom.GetBytes(next);
                    await _pipe.WriteAsync(bytes).ConfigureAwait(false);
                    await _pipe.FlushAsync().ConfigureAwait(false);
                }
            }
            catch
            {
                lock (_queueLock)
                {
                    _queue.Clear();
                    _draining = false;
                }
            }
        }

        public void Dispose()
        {
            lock (_queueLock)
            {
                if (_disposed) return;
                _disposed = true;
                _queue.Clear();
            }

            try { _pipe.Dispose(); } catch { }
        }
    }
}
