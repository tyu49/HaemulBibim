using System.Collections.Generic;
using UnityEngine;

namespace SoundSystem
{
    public enum ReferenceType { SoundData, SoundID }

    public sealed class AudioEmitter : MonoBehaviour
    {
        public ReferenceType referenceType;
        public SoundData sound;
        public string soundID;
        public bool stopOnDisable = true;
        [SerializeReference] public List<EmitterModule> modules = new List<EmitterModule>();
        readonly List<AudioHandle> handles = new List<AudioHandle>();
        readonly HashSet<SoundEvent> channels = new HashSet<SoundEvent>();
        double next;

        T Get<T>() where T : EmitterModule
        {
            foreach (var module in modules)
                if (module is T value && value.enabled) return value;
            return null;
        }

        void Awake() => LifecycleAction(LifecycleEvent.Awake);
        void Start() => LifecycleAction(LifecycleEvent.Start);
        void OnEnable()
        {
            foreach (var module in modules)
            {
                if (module is EventListener listener && listener.channel && channels.Add(listener.channel))
                    listener.channel.Raised += Receive;
                if (module is UITrigger && !TryGetComponent<AudioPointerRelay>(out _))
                    gameObject.AddComponent<AudioPointerRelay>();
            }
            Schedule(Get<Interval>());
            LifecycleAction(LifecycleEvent.Enable);
        }

        void OnDisable()
        {
            foreach (var channel in channels) if (channel) channel.Raised -= Receive;
            channels.Clear();
            LifecycleAction(LifecycleEvent.Disable);
            if (stopOnDisable) Stop();
        }

        void Schedule(Interval interval)
        {
            if (interval == null) return;
            next = Time.unscaledTimeAsDouble + Mathf.Max(.01f, Random.Range(interval.seconds.x, interval.seconds.y));
        }

        void Update()
        {
            var interval = Get<Interval>();
            if (interval == null || Time.unscaledTimeAsDouble < next) return;
            Schedule(interval);
            Play();
        }

        void Receive(SoundEvent channel)
        {
            foreach (var module in modules)
                if (module is EventListener listener && listener.channel == channel) Trigger(listener);
        }

        void LifecycleAction(LifecycleEvent when)
        {
            foreach (var module in modules)
                if (module is Lifecycle life && life.when == when) Trigger(life);
        }

        internal void Pointer(PointerEvent when)
        {
            foreach (var module in modules)
                if (module is UITrigger ui && ui.when == when) Trigger(ui);
        }

        void PhysicsAction(GameObject other, PhysicsEvent when, bool twoD)
        {
            if (!isActiveAndEnabled) return;
            foreach (var module in modules)
                if (module is PhysicsTrigger p && p.when == when && p.use2D == twoD &&
                    (p.layers.value & (1 << other.layer)) != 0 &&
                    (string.IsNullOrEmpty(p.requiredTag) || other.tag == p.requiredTag)) Trigger(p);
        }

        void OnTriggerEnter(Collider c) => PhysicsAction(c.gameObject, PhysicsEvent.TriggerEnter, false);
        void OnTriggerExit(Collider c) => PhysicsAction(c.gameObject, PhysicsEvent.TriggerExit, false);
        void OnCollisionEnter(Collision c) => PhysicsAction(c.gameObject, PhysicsEvent.CollisionEnter, false);
        void OnCollisionExit(Collision c) => PhysicsAction(c.gameObject, PhysicsEvent.CollisionExit, false);
        void OnTriggerEnter2D(Collider2D c) => PhysicsAction(c.gameObject, PhysicsEvent.TriggerEnter, true);
        void OnTriggerExit2D(Collider2D c) => PhysicsAction(c.gameObject, PhysicsEvent.TriggerExit, true);
        void OnCollisionEnter2D(Collision2D c) => PhysicsAction(c.gameObject, PhysicsEvent.CollisionEnter, true);
        void OnCollisionExit2D(Collision2D c) => PhysicsAction(c.gameObject, PhysicsEvent.CollisionExit, true);

        void Trigger(TriggerModule trigger)
        {
            if (!trigger.enabled || (trigger.once && trigger.fired) || Time.unscaledTimeAsDouble < trigger.ready) return;
            trigger.fired = true;
            trigger.ready = Time.unscaledTimeAsDouble + trigger.cooldown;
            switch (trigger.action)
            {
                case AudioAction.Play: Play(); break;
                case AudioAction.Stop: Stop(); break;
                case AudioAction.Pause: Pause(); break;
                case AudioAction.Resume: Resume(); break;
                case AudioAction.Restart: Restart(); break;
            }
        }

        void Notify(bool started)
        {
            if (!this) return;
            foreach (var module in modules)
                if (module is PlaybackEvents events && events.enabled)
                    (started ? events.started : events.ended)?.Invoke();
        }

        AudioHandle Emit(float fade)
        {
            var data = referenceType == ReferenceType.SoundID ? AudioManager.Resolve(soundID) : sound;
            if (!data || !AudioManager.Instance) return default;
            var follow = Get<Follow>();
            Transform target = follow == null ? null : follow.target ? follow.target : transform;
            var handle = AudioManager.Instance.Emit(data, transform.position, target, Get<PlaybackOverride>(), Notify, fade);
            handles.RemoveAll(h => !h.IsValid);
            if (handle.IsValid) handles.Add(handle);
            return handle;
        }

        public void Play() => Emit(-1);
        public AudioHandle PlayWithHandle() => Emit(-1);
        public void FadeIn(float seconds) => Emit(seconds);
        public void Restart() { foreach (var h in handles) h.Stop(); Play(); }
        public void Stop() { foreach (var h in handles) if (h.IsValid) h.FadeOut(h.voice.fadeOut); }
        public void Pause() { foreach (var h in handles) h.Pause(); }
        public void Resume() { foreach (var h in handles) h.Resume(); }
        public void FadeOut(float seconds) { foreach (var h in handles) h.FadeOut(seconds); }
        public void SetVolume(float value) { foreach (var h in handles) h.SetVolume(value); }
        public void SetPitch(float value) { foreach (var h in handles) h.SetPitch(value); }
    }
}
