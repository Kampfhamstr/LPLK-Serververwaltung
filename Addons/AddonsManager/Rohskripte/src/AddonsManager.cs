using SwiftlyS2.Shared.Plugins;
using SwiftlyS2.Shared;
using AddonsManager.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using AddonsManager.Utils;
using AddonsManager.SteamWorkshop;
using AddonsManager.Commands;
using AddonsManager.Hooks;
using AddonsManager.Clients;
using LPLK.Common;

namespace AddonsManager;

[PluginMetadata(Id = "AddonsManager", Version = "2.0.3-lplk.8", Name = "Addons Manager", Author = "Swiftly Development Team; LPLK", Description = "Workshop mounts and game-data correction for CS2 2000930", MinimumAPIVersion = "1.4.13")]
public class AddonsManager(ISwiftlyCore core) : BasePlugin(core)
{
    public IServiceProvider? ServiceProvider;
    private CancellationTokenSource? progressTimer;
    private RoundWriteWindow? downloadWindow;

    public override void ConfigureSharedInterface(IInterfaceManager interfaceManager)
    {
        interfaceManager.AddSharedInterface<IReadOnlyDictionary<string, Delegate>, Dictionary<string, Delegate>>(
            "LPLK.Steam.Downloads.v1", new()
            {
                ["connected"] = (Func<bool>)(() => ServiceProvider?.GetService<AddonsWorkshopManager>()?.SteamConnected() == true),
                ["canStart"] = (Func<bool>)(() => ServiceProvider?.GetService<AddonsWorkshopManager>()?.CanStartDownload() == true),
                ["request"] = (Func<ulong, bool>)(id => ServiceProvider?.GetService<AddonsWorkshopManager>()?.RequestNativeDownload(id) == true)
            });
    }

    public override void UseSharedInterface(IInterfaceManager interfaceManager)
    {
    }

    public override void Load(bool hotReload)
    { ChatTheme.Initialize("AddonsManager",()=>Core.PlayerManager.GetAllPlayers().Where(p=>p.IsValid&&!p.IsFakeClient).Select(p=>p.Name));
        Core.Configuration
            .InitializeJsonWithModel<AddonsConfig>("config.jsonc", "Main")
            .Configure(builder =>
            {
                builder.AddJsonFile("config.jsonc", optional: false, reloadOnChange: false);
            });

        var window = new RoundWriteWindow(Core);
        downloadWindow = window;
        ServiceCollection services = new();
        services.AddSingleton<Func<bool>>(() => window.IsOpen);
        services.AddSwiftly(Core)
                .AddSingleton<AddonsUtilities>()
                .AddSingleton<AddonsWorkshopManager>()
                .AddSingleton<AddonsCommands>()
                .AddSingleton<AddonsClients>()
                .AddSingleton<AddonsHooks>()
                .AddOptionsWithValidateOnStart<AddonsConfig>()
                .BindConfiguration("Main");

        ServiceProvider = services.BuildServiceProvider();

        _ = ServiceProvider.GetRequiredService<AddonsUtilities>();
        var workshopManager = ServiceProvider.GetRequiredService<AddonsWorkshopManager>();
        _ = ServiceProvider.GetRequiredService<AddonsCommands>();
        _ = ServiceProvider.GetRequiredService<AddonsClients>();
        _ = ServiceProvider.GetRequiredService<AddonsHooks>();

        window.Changed += workshopManager.DownloadWindowChanged;
        window.Attach();
        progressTimer = Core.Scheduler.RepeatBySeconds(1.0f, workshopManager.PrintDownloadProgress);
        // A hot load may occur after the Steam activation event has already fired.
        if (hotReload) workshopManager.InitializeSteamCallbacks(apiAvailable: true);
    }

    public override void Unload()
    {
        progressTimer?.Cancel();
        progressTimer?.Dispose();
        downloadWindow?.Dispose();
        downloadWindow = null;
        var provider = ServiceProvider;
        ServiceProvider = null;
        (provider as IDisposable)?.Dispose();
        // Keep Steam suspension in place across a hot reload. The replacement
        // reconciles it with the current phase when the Steam API is available.
    }
}
