using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using PamelloV7.Wrapper.Entities;

namespace PamelloV7.Experiments.Game.Components;

/// <summary>
/// Listening to the selected player in the app: connects an internet speaker to it and plays the speaker's stream
/// (see <see cref="LiveAudioStream"/>). <see cref="Listening"/> is true only while the server's audio is actually playing:
/// it goes off by itself when the stream ends, whoever ended it. Follows the selected player, and disconnects its speaker
/// when it stops (or the app closes).
/// </summary>
public partial class SpeakerListener : Component
{
    [Resolved]
    private PamelloClientComponent pamello { get; set; } = null!;

    private readonly BindableBool listening = new BindableBool();
    public IBindable<bool> Listening => listening;

    private readonly Bindable<RemotePlayer> selectedPlayer = new Bindable<RemotePlayer>();
    private readonly BindableBool authorized = new BindableBool();

    /// <summary>Connecting and disconnecting run one at a time.</summary>
    private readonly SemaphoreSlim busy = new SemaphoreSlim(1, 1);

    /// <summary>Whether listening was asked for (update thread).</summary>
    private bool wanted;

    // Only touched while holding busy.
    private int? speakerId;
    private string serverUrl;
    private Guid? token;
    private int playerId;
    private LiveAudioStream stream;

    protected override void LoadComplete() {
        base.LoadComplete();

        selectedPlayer.BindTo(pamello.SelectedPlayer);
        selectedPlayer.BindValueChanged(p => Schedule(() => selectedPlayerChanged(p.NewValue)));

        authorized.BindTo(pamello.IsAuthorized);
        authorized.BindValueChanged(a => Schedule(() => {
            if (!a.NewValue) Stop();
        }));
    }

    public void Toggle() {
        if (wanted || listening.Value) Stop();
        else Start();
    }

    public void Start() {
        if (wanted) return;

        wanted = true;
        run(connect);
    }

    public void Stop() {
        wanted = false;
        run(disconnect);
    }

    private void selectedPlayerChanged(RemotePlayer player) {
        if (!wanted) return;

        if (player == null) {
            Stop();
            return;
        }

        // A speaker belongs to one player: move to the new one.
        run(async () => {
            if (player.Id == playerId && stream != null) return;

            await disconnect();
            await connect();
        });
    }

    private async void run(Func<Task> action) {
        await busy.WaitAsync();

        try {
            await action();
        }
        catch (Exception e) {
            Logger.Error(e, "Speaker: couldn't change the connection");
        }
        finally {
            busy.Release();
        }
    }

    private async Task connect() {
        if (stream != null) return;

        var player = pamello.SelectedPlayer.Value;
        if (player == null || !pamello.IsAuthorized.Value) {
            Schedule(() => wanted = false);
            return;
        }

        try {
            // Connects to the user's selected player.
            speakerId = await pamello.Client.Commands.ExecuteCommandPathAsync<int>("SpeakerInternetConnect");
            playerId = player.Id;
            serverUrl = pamello.Client.Config.BaseUrl;
            token = pamello.Client.Config.Token;

            var response = await pamello.Client.Requests.GetAsync($"Data/speakers${speakerId}", true);
            using var speakers = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            string name = speakers.RootElement[0].GetProperty("Name").GetString();

            var newStream = new LiveAudioStream($"{pamello.Client.Config.BaseUrl}/Audio/Out/{Uri.EscapeDataString(name!)}");
            newStream.Started += () => Schedule(() => {
                if (stream == newStream) listening.Value = true;
            });
            newStream.Ended += () => Schedule(() => streamEnded(newStream));

            stream = newStream;
            await newStream.StartAsync();
        }
        catch {
            Schedule(() => wanted = false);
            await disconnect();
            throw;
        }
    }

    private async Task disconnect() {
        var oldStream = stream;
        stream = null;
        oldStream?.Dispose();

        Schedule(() => listening.Value = false);

        if (speakerId is not int id) return;

        speakerId = null;

        try {
            await pamello.Client.Commands.ExecuteCommandPathAsync($"SpeakerDisconnect?speaker={id}");
        }
        catch (Exception e) {
            // Usually it's already gone (removed elsewhere, which is what ended the stream).
            Logger.Log($"Speaker: speaker {id} wasn't disconnected ({e.Message})");
        }
    }

    /// <summary>The stream stopped without being asked to (the speaker was removed, the server went away, ...).</summary>
    private void streamEnded(LiveAudioStream endedStream) {
        if (stream != endedStream) return;

        listening.Value = false;
        Stop();
    }

    protected override void Dispose(bool isDisposing) {
        // Don't leave a speaker connected to the player once the app is gone.
        var oldStream = stream;
        stream = null;
        oldStream?.Dispose();

        // By now the client may already be signed out, so this goes over plain HTTP with what was used to connect.
        if (speakerId is int id && serverUrl != null && token is Guid userToken) {
            speakerId = null;

            try {
                using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(1500) };
                using var request = new HttpRequestMessage(HttpMethod.Get, $"{serverUrl}/Command/SpeakerDisconnect?speaker={id}");
                request.Headers.Add("user", userToken.ToString());
                Task.Run(() => http.SendAsync(request)).Wait();
            }
            catch (Exception e) {
                Logger.Error(e, "Speaker: couldn't disconnect the speaker on exit");
            }
        }

        base.Dispose(isDisposing);
    }
}
