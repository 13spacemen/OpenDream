using OpenDreamShared.Dream;
using OpenDreamShared.Rendering;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;

namespace OpenDreamRuntime.Rendering;

public sealed partial class DMISpriteSystem : EntitySystem {
    /// <summary>How often to forget the animations that are over</summary>
    private static readonly TimeSpan AnimationPruneInterval = TimeSpan.FromSeconds(5);

    [Dependency] private ServerAppearanceSystem _appearance = default!;
    [Dependency] private ServerDreamLightsSystem _lights = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    /// <summary>Sprites given a new appearance since the last <see cref="RegisterChangedAppearances"/></summary>
    private readonly HashSet<Entity<DMISpriteComponent>> _changedSprites = new();

    private readonly HashSet<Entity<DMISpriteComponent>> _animatedSprites = new();
    private TimeSpan _nextAnimationPrune;
    private uint _animateCallCount;

    public override void Initialize() {
        SubscribeLocalEvent<DMISpriteComponent, ComponentGetState>(GetComponentState);
    }

    private void GetComponentState(EntityUid uid, DMISpriteComponent component, ref ComponentGetState args) {
        uint? appearanceId = (component.Appearance != null)
            ? _appearance.AddAppearance(component.Appearance).MustGetId()
            : null;

        args.State = new SharedDMISpriteComponent.DMISpriteComponentState(appearanceId, component.ScreenLocation, component.Animations?.GetCalls());
    }

    public override void Update(float frameTime) {
        if (_gameTiming.CurTime < _nextAnimationPrune)
            return;

        _nextAnimationPrune = _gameTiming.CurTime + AnimationPruneInterval;
        _animatedSprites.RemoveWhere(ent => {
            if (!ent.Comp.Deleted && ent.Comp.Animations?.Prune(_gameTiming.CurTime) is true)
                return false;

            ent.Comp.Animations = null;
            return true;
        });
    }

    public void SetSpriteAppearance(Entity<DMISpriteComponent> ent, MutableAppearance appearance) {
        DMISpriteComponent component = ent.Comp;
        var oldAppearance = component.Appearance;
        // An equal appearance that's already registered, or a new one that gets registered once it's needed
        component.Appearance = _appearance.AddAppearance(appearance, registerAppearance: false);
        _lights.MovableChanged(ent, oldAppearance, component.Appearance);
        if (component.Animations != null && oldAppearance?.Equals(component.Appearance) is not true)
            component.Animations.ChangedSince = true;

        Dirty(ent, component);
        _changedSprites.Add(ent);
    }

    /// <summary>
    /// Changes a sprite's appearance with animate()
    /// </summary>
    /// <param name="ent">The sprite</param>
    /// <param name="start">The appearance it has now</param>
    /// <param name="call">How to animate it. This fills in the rest.</param>
    /// <param name="animate">Changes the appearance</param>
    public void Animate(Entity<DMISpriteComponent> ent, ImmutableAppearance start, AnimateCall call, Action<MutableAppearance> animate) {
        using var end = start.ToMutable();

        // Like BYOND, this only goes on from what an earlier animation is showing if DM didn't set anything since then
        var restart = ent.Comp.Animations is { ChangedSince: true } animations && animations.LastTime < call.Time;

        if (ent.Comp.Animations?.GetReplacedStart(call) is { } replacedStart) {
            start = replacedStart;
            restart = true;
        }

        animate(end);
        SetSpriteAppearance(ent, end);

        var registeredStart = _appearance.AddAppearance(start);
        var registeredEnd = _appearance.AddAppearance(ent.Comp.Appearance!);

        ent.Comp.Animations ??= new();
        ent.Comp.Animations.Prune(call.Time);
        ent.Comp.Animations.Add(call with {
            Number = ++_animateCallCount,
            StartAppearanceId = registeredStart.MustGetId(),
            EndAppearanceId = registeredEnd.MustGetId(),
            Restart = restart
        }, registeredStart, registeredEnd);
        _animatedSprites.Add(ent);
    }

    /// <summary>
    /// Registers the appearances that sprites ended up with since the last call, which queues the new ones to be sent to clients.
    /// </summary>
    /// <remarks>
    /// Appearances otherwise only get registered when the sprite's state is sent, which is too late to send them that same tick.
    /// Clients would then show the change a tick after it happened: a mob's new glide_size would only apply after its move began.
    /// Only the final appearance of the tick is registered, not every step DM code took to get there.
    /// </remarks>
    public void RegisterChangedAppearances() {
        foreach (var ent in _changedSprites) {
            if (ent.Comp.Deleted || ent.Comp.Appearance == null)
                continue;

            _appearance.AddAppearance(ent.Comp.Appearance);
        }

        _changedSprites.Clear();
    }

    public void SetSpriteScreenLocation(Entity<DMISpriteComponent> ent, ScreenLocation screenLocation) {
        DMISpriteComponent component = ent.Comp;
        component.ScreenLocation = screenLocation;
        Dirty(ent, component);
    }
}
