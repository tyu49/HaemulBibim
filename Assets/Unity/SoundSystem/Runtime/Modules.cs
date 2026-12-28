using System;
using UnityEngine;
using UnityEngine.Events;

namespace SoundSystem
{
    [Serializable] public abstract class AudioModule { public bool enabled = true; }
    [Serializable] public abstract class SoundModule : AudioModule { }
    [Serializable] public abstract class EmitterModule : AudioModule { }

    public enum ClipOrder { Random, Sequential }
    public enum PlaybackMode { Overlap, Restart, Ignore, Limit }
    public enum Overflow { Ignore, ReplaceOldest }
    public enum AudioAction { Play, Stop, Pause, Resume, Restart }
    public enum PhysicsEvent { TriggerEnter, TriggerExit, CollisionEnter, CollisionExit }
    public enum PointerEvent { Click, Enter, Exit, Down, Up }
    public enum LifecycleEvent { Awake, Enable, Start, Disable }

    [Serializable] public sealed class Randomization : SoundModule
    {
        public Vector2 pitch = new Vector2(.95f, 1.05f);
        public Vector2 volume = Vector2.one;
    }

    [Serializable] public sealed class SpatialAudio : SoundModule
    {
        [Range(0, 1)] public float blend = 1;
        [Min(.01f)] public float minDistance = 1;
        [Min(.01f)] public float maxDistance = 40;
        public AudioRolloffMode rolloff = AudioRolloffMode.Logarithmic;
    }

    [Serializable] public sealed class Restrictions : SoundModule
    {
        public PlaybackMode mode = PlaybackMode.Limit;
        [Min(1)] public int maxInstances = 3;
        public Overflow overflow;
        [Min(0)] public float cooldown;
    }

    [Serializable] public sealed class Fade : SoundModule
    {
        [Min(0)] public float fadeIn = .2f, fadeOut = .2f;
    }

    [Serializable] public sealed class Delay : SoundModule
    {
        [Min(0)] public float seconds;
    }

    [Serializable] public sealed class PlaybackOverride : EmitterModule
    {
        [Range(0, 2)] public float volumeMultiplier = 1;
        [Range(.1f, 3)] public float pitchMultiplier = 1;
        public bool overrideLoop, loop, overrideSpatial;
        [Range(0, 1)] public float spatialBlend;
    }

    [Serializable] public sealed class Follow : EmitterModule { public Transform target; }
    [Serializable] public sealed class Interval : EmitterModule
    {
        public Vector2 seconds = new Vector2(2, 5);
    }

    [Serializable] public abstract class TriggerModule : EmitterModule
    {
        public AudioAction action;
        public bool once;
        [Min(0)] public float cooldown;
        [NonSerialized] internal bool fired;
        [NonSerialized] internal double ready;
    }

    [Serializable] public sealed class Lifecycle : TriggerModule { public LifecycleEvent when; }
    [Serializable] public sealed class PhysicsTrigger : TriggerModule
    {
        public bool use2D;
        public PhysicsEvent when;
        public LayerMask layers = ~0;
        public string requiredTag;
    }
    [Serializable] public sealed class UITrigger : TriggerModule { public PointerEvent when; }
    [Serializable] public sealed class EventListener : TriggerModule { public SoundEvent channel; }
    [Serializable] public sealed class PlaybackEvents : EmitterModule
    {
        public UnityEvent started = new UnityEvent(), ended = new UnityEvent();
    }
}
