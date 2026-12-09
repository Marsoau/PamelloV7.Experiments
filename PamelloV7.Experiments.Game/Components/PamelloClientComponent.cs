using System;
using JetBrains.Annotations;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using PamelloV7.Wrapper;
using PamelloV7.Wrapper.Entities;
using PamelloV7.Wrapper.Entities.Base;
using PamelloV7.Wrapper.Extensions;

namespace PamelloV7.Experiments.Game.Components;

public partial class PamelloClientComponent : Component
{
    public PamelloClient Client { get; } = new();

    public Bindable<EConnectionState> ConnectionState { get; } = new();

    public BindableBool IsConnected { get; } = new();
    public BindableBool IsAuthorized { get; } = new();

    public Bindable<RemoteUser> User { get; } = new();
    public Bindable<RemotePlayer> SelectedPlayer { get; } = new();
    public Bindable<RemoteSong> CurrentSong { get; } = new();

    /// <summary>
    /// Calls <paramref name="handler"/> whenever any of the entities <paramref name="entities"/> returns (re-evaluated on
    /// every update) changes on the server. Dispose the result when the caller goes away (e.g. in a drawable's Dispose):
    /// the wrapper's own watches can never be removed.
    /// </summary>
    public PamelloWatch Watch(Action handler, Func<IRemoteEntity[]> entities) {
        var watch = new PamelloWatch(handler, entities);
        Client.Events.Watch(watch.Invoke, watch.Entities);
        return watch;
    }

    private void IsAuthorizedChanged(ValueChangedEvent<bool> e) {
        User.Value = Client.User;
    }

    private void UserChanged([CanBeNull] RemoteUser user) {
        if (user is null || user.SelectedPlayer.Id == 0) {
            SelectedPlayer.Value = null;
            return;
        }

        if (user.SelectedPlayer.Id == (SelectedPlayer.Value?.Id ?? 0)) return;

        user.SelectedPlayer.LoadAsync().ContinueWith(t => {
            SelectedPlayer.Value = t.Result;
        });
    }

    private void SelectedPlayerChanged([CanBeNull] RemotePlayer player)
    {
        if (player is null || player.Queue.CurrentSong.Id == 0) {
            CurrentSong.Value = null;
            return;
        }

        if (player.Queue.CurrentSong.Id == (CurrentSong.Value?.Id ?? 0)) return;

        player.Queue.CurrentSong.LoadAsync().ContinueWith(t => {
            CurrentSong.Value = t.Result;
        });
    }

    protected override void LoadComplete() {
        base.LoadComplete();

        IsAuthorized.BindValueChanged(IsAuthorizedChanged);

        User.BindValueChanged(v => Scheduler.Add(() => UserChanged(v.NewValue)));
        SelectedPlayer.BindValueChanged(v => Scheduler.Add(() => SelectedPlayerChanged(v.NewValue)));

        Client.OnConnectionStateChanged += () => ConnectionState.Value = Client.ConnectionState;

        Client.OnConnected += _ => IsConnected.Value = true;
        Client.OnDisconnected += _ => IsConnected.Value = false;

        Client.OnAuthorized += _ => IsAuthorized.Value = true;
        Client.OnUnauthorized += _ => IsAuthorized.Value = false;

        Client.Events.Watch(() => {
            UserChanged(User.Value);
        }, () => [User.Value]);

        Client.Events.Watch(() => {
            SelectedPlayerChanged(SelectedPlayer.Value);
        }, () => [SelectedPlayer.Value]);
    }

    protected override void Dispose(bool isDisposing) {
        base.Dispose(isDisposing);

        Client.DisconnectAsync();
    }
}
