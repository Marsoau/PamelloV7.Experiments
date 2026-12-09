using System;
using PamelloV7.Wrapper.Entities.Base;

namespace PamelloV7.Experiments.Game.Components;

/// <summary>
/// A watch on Pamello entities (see <see cref="PamelloClientComponent.Watch"/>) that can be stopped.
/// The wrapper's own Watch can't be removed, so stopping just turns it inert: it watches no entities, never calls the
/// handler again, and drops its references to the handler and entities (so the drawable using it can be collected).
/// Dispose it when whatever uses it goes away, e.g. in the drawable's Dispose.
/// </summary>
public sealed class PamelloWatch : IDisposable
{
    private volatile Action handler;
    private volatile Func<IRemoteEntity[]> entities;

    internal PamelloWatch(Action handler, Func<IRemoteEntity[]> entities) {
        this.handler = handler;
        this.entities = entities;
    }

    internal void Invoke() => handler?.Invoke();

    internal IRemoteEntity[] Entities() => entities?.Invoke() ?? [];

    public void Dispose() {
        handler = null;
        entities = null;
    }
}
