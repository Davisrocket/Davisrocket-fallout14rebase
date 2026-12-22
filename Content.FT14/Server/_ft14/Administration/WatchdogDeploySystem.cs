// #Cythisiax Added - ported from fork Content.Server/_Misfits/Administration/WatchdogDeployManager.cs
// #Cythisiax Edited - now an entity system, so no IoC registration in Wizden's ServerContentIoC is needed.
// It also tracks the "update staged" flag the fork kept as a property on Wizden's ServerUpdateManager,
// by listening to IWatchdogApi.UpdateReceived itself.
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Content.Server.Chat.Managers;
using Content.Shared._ft14.CCVar;
using Robust.Server.ServerStatus;
using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Server._ft14.Administration;

/// <summary>
/// Server-side bridge to the SS14.Watchdog instance update endpoint.
/// </summary>
public sealed partial class WatchdogDeploySystem : EntitySystem
{
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private IWatchdogApi _watchdog = default!;
    [Dependency] private IChatManager _chat = default!;

    private readonly HttpClient _http = new();
    private readonly object _requestLock = new();
    private Task<bool>? _pendingRequest;

    /// <summary>
    /// True once the watchdog has told this server that a new build is staged and the server should restart.
    /// </summary>
    public bool UpdatePending { get; private set; }

    public override void Initialize()
    {
        base.Initialize();
        _watchdog.UpdateReceived += OnWatchdogUpdateReceived;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _watchdog.UpdateReceived -= OnWatchdogUpdateReceived;
        _http.Dispose();
    }

    private void OnWatchdogUpdateReceived()
    {
        UpdatePending = true;
        _chat.SendAdminAnnouncement(Loc.GetString("misfits-server-update-pending-admin"));
    }

    public Task<bool> RequestDeployAsync()
    {
        // Prevent button double-clicks and repeated console invocations from issuing
        // concurrent update checks to the watchdog.
        lock (_requestLock)
        {
            if (_pendingRequest != null)
                return _pendingRequest;

            var request = RequestDeployInnerAsync();
            _pendingRequest = request;
            _ = ClearCompletedRequestAsync(request);
            return request;
        }
    }

    /// <summary>
    /// Clears only the request this call created. This runs after <see cref="_pendingRequest"/>
    /// has been assigned, including when configuration validation fails synchronously.
    /// </summary>
    private async Task ClearCompletedRequestAsync(Task<bool> request)
    {
        try
        {
            await request;
        }
        finally
        {
            lock (_requestLock)
            {
                if (ReferenceEquals(_pendingRequest, request))
                    _pendingRequest = null;
            }
        }
    }

    private async Task<bool> RequestDeployInnerAsync()
    {
        try
        {
            var token = _configuration.GetCVar(AdminOpsCVars.WatchdogDeployApiToken);
            var key = _configuration.GetCVar(CVars.WatchdogKey);
            var baseUrl = _configuration.GetCVar(CVars.WatchdogBaseUrl);

            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(key))
            {
                Log.Warning("Deploy request refused: watchdog deploy token or instance key is not configured.");
                return false;
            }

            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            {
                Log.Warning("Deploy request refused: watchdog base URL is invalid.");
                return false;
            }

            var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{key}:{token}"));
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(baseUri, $"instances/{Uri.EscapeDataString(key)}/update"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);

            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                Log.Warning($"Watchdog deploy request failed with HTTP status {response.StatusCode}.");
                return false;
            }

            Log.Info("Watchdog deploy check requested successfully.");
            return true;
        }
        catch (HttpRequestException e)
        {
            Log.Warning($"Watchdog deploy request could not reach the watchdog: {e.Message}");
            return false;
        }
        catch (Exception e)
        {
            // The command must not crash the invoking admin's console task. Do not include
            // request headers or configuration values here: they contain the API token.
            Log.Error($"Watchdog deploy request failed unexpectedly: {e.Message}");
            return false;
        }
    }
}
