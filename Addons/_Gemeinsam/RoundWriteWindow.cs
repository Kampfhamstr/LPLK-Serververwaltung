using System.Text.Json;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace LPLK.Common;

public enum RoundWritePhase { Closed, Idle, FreezeTime, BetweenRounds }

public sealed class RoundWriteWindow(ISwiftlyCore core) : IDisposable
{
    private const int RefreshMilliseconds = 50;
    internal const int MaximumSampleAgeMilliseconds = 300;
    private readonly HashSet<int> connecting = [];
    private readonly List<Guid> gameHooks = [];
    private CHandle<CCSGameRulesProxy>? rulesHandle;
    private long sample;
    private long nextSample;
    private bool mapUnloading;
    private bool roundEnded;
    private bool freezeEnded;
    private bool attached;
    private volatile bool disposed;
    private Guid? statusCommand;

    public event Action<bool>? Changed;

    public RoundWritePhase Phase => ReadSample(Volatile.Read(ref sample), Environment.TickCount64);
    public bool IsOpen => Phase != RoundWritePhase.Closed;
    public bool IsIdle => Phase == RoundWritePhase.Idle;

    public void Attach()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (attached) return;
        attached = true;
        core.Event.OnTick += Tick;
        core.Event.OnMapLoad += MapLoad;
        core.Event.OnMapUnload += MapUnload;
        core.Event.OnClientConnected += ClientConnected;
        core.Event.OnClientPutInServer += ClientReady;
        core.Event.OnClientDisconnected += ClientDisconnected;
        gameHooks.Add(core.GameEvent.HookPost<EventRoundEnd>(_ => { roundEnded = true; Sample(); return HookResult.Continue; }));
        gameHooks.Add(core.GameEvent.HookPost<EventRoundPrestart>(_ => { BeginRound(); return HookResult.Continue; }));
        gameHooks.Add(core.GameEvent.HookPost<EventRoundStart>(_ => { BeginRound(); return HookResult.Continue; }));
        gameHooks.Add(core.GameEvent.HookPost<EventRoundFreezeEnd>(_ =>
        {
            roundEnded = false;
            freezeEnded = true;
            Sample();
            return HookResult.Continue;
        }));
        string assembly = typeof(RoundWriteWindow).Assembly.GetName().Name!.ToLowerInvariant();
        statusCommand = core.Command.RegisterCommand("sw_lplk_writewindow_" + assembly, c =>
        {
            if (c.Sender is not null || c.Args.Length != 0) return;
            var phase = Phase;
            c.Reply("LPLK_WRITE_WINDOW " + JsonSerializer.Serialize(new
            {
                phase = phase.ToString(), open = phase != RoundWritePhase.Closed,
                idle = phase == RoundWritePhase.Idle, maxSampleAgeMs = MaximumSampleAgeMilliseconds
            }));
        }, true, "");
        Sample();
    }

    public async Task WaitAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(disposed, this);
            if (IsOpen) return;
            await Task.Delay(25, cancellationToken).ConfigureAwait(false);
        }
    }

    private void Tick()
    {
        if (Environment.TickCount64 >= nextSample) Sample();
    }

    private void MapLoad(IOnMapLoadEvent _)
    {
        mapUnloading = false;
        ResetMap();
        Sample();
    }

    private void MapUnload(IOnMapUnloadEvent _)
    {
        mapUnloading = true;
        ResetMap();
        Sample();
    }

    private void ResetMap()
    {
        rulesHandle = null;
        roundEnded = false;
        freezeEnded = false;
    }

    private void BeginRound()
    {
        roundEnded = false;
        freezeEnded = false;
        Sample();
    }

    private void ClientConnected(IOnClientConnectedEvent e)
    {
        connecting.Add(e.PlayerId);
        Sample();
    }

    private void ClientReady(IOnClientPutInServerEvent e)
    {
        connecting.Remove(e.PlayerId);
        Sample();
    }

    private void ClientDisconnected(IOnClientDisconnectedEvent e) => connecting.Remove(e.PlayerId);

    private void Sample()
    {
        if (disposed) return;
        long now = Environment.TickCount64;
        nextSample = now + RefreshMilliseconds;
        RoundWritePhase phase = RoundWritePhase.Closed;
        try
        {
            bool human = connecting.Count != 0 || core.PlayerManager.GetAllValidPlayers()
                .Any(p => p is { IsValid: true, IsFakeClient: false });
            if (!human) phase = RoundWritePhase.Idle;
            else if (mapUnloading) phase = RoundWritePhase.BetweenRounds;
            else if (CurrentRules() is {} rules)
                phase = Classify(human, rules.WarmupPeriod, rules.FreezePeriod, freezeEnded, roundEnded);
        }
        catch (InvalidOperationException) { rulesHandle = null; }
        Publish(phase, now);
    }

    private CCSGameRules? CurrentRules()
    {
        // Resolve an entity handle for this map. The framework-wide GetGameRules
        // proxy cache on older Swiftly builds can retain an outgoing map's proxy.
        var proxy = rulesHandle?.Value;
        if (proxy is not { IsValid: true, DesignerName: "cs_gamerules" })
        {
            proxy = core.EntitySystem.GetAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules")
                .FirstOrDefault(p => p is { IsValid: true, DesignerName: "cs_gamerules" });
            rulesHandle = proxy is null ? null : core.EntitySystem.GetRefEHandle(proxy);
        }
        return proxy?.GameRules is { } rules && rules.Address != nint.Zero ? rules : null;
    }

    internal static RoundWritePhase Classify(bool human, bool warmup, bool freeze, bool freezeEnded, bool roundEnded)
    {
        if (!human) return RoundWritePhase.Idle;
        if (warmup) return RoundWritePhase.Closed;
        if (freeze && !freezeEnded) return RoundWritePhase.FreezeTime;
        return roundEnded ? RoundWritePhase.BetweenRounds : RoundWritePhase.Closed;
    }

    internal static long EncodeSample(RoundWritePhase phase, long now) => (now << 2) | (long)phase;

    internal static RoundWritePhase ReadSample(long value, long now)
    {
        var age = now - (value >> 2);
        return age is >= 0 and <= MaximumSampleAgeMilliseconds
            ? (RoundWritePhase)(value & 3) : RoundWritePhase.Closed;
    }

    private void Publish(RoundWritePhase phase, long now)
    {
        long previous = Interlocked.Exchange(ref sample, EncodeSample(phase, now));
        bool wasOpen = (previous & 3) != 0;
        bool open = phase != RoundWritePhase.Closed;
        if (wasOpen != open) Changed?.Invoke(open);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Publish(RoundWritePhase.Closed, Environment.TickCount64);
        if (!attached) return;
        core.Event.OnTick -= Tick;
        core.Event.OnMapLoad -= MapLoad;
        core.Event.OnMapUnload -= MapUnload;
        core.Event.OnClientConnected -= ClientConnected;
        core.Event.OnClientPutInServer -= ClientReady;
        core.Event.OnClientDisconnected -= ClientDisconnected;
        foreach (var hook in gameHooks) core.GameEvent.Unhook(hook);
        if (statusCommand is {} command) core.Command.UnregisterCommand(command);
        gameHooks.Clear();
        connecting.Clear();
        rulesHandle = null;
        Changed = null;
    }
}
