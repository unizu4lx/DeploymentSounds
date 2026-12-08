using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeploymentSounds
{
    internal sealed class ClipCache
    {
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        public AudioClip Get(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            if (clips.TryGetValue(url, out AudioClip value)) return value;
            value = GameDatabase.Instance.GetAudioClip(url);
            clips.Add(url, value);
            if (value == null) Log.WarnOnce("clip:" + url, "Audio clip could not be loaded: " + url);
            return value;
        }
    }

    internal sealed class AudioLayer
    {
        private readonly AudioSource air, hull;
        private float gain, target;
        private double finish;
        private bool held;

        public AudioLayer(GameObject host, GameObject structure)
        {
            air = AddSource(host);
            hull = AddSource(structure);
            var filter = structure.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 570f;
            filter.lowpassResonanceQ = 1.05f;
        }

        public bool Active => air.clip != null;

        private static AudioSource AddSource(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0;
            source.ignoreListenerVolume = true;
            source.ignoreListenerPause = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.volume = 0f;
            return source;
        }

        public void Play(AudioClip clip, bool loop, float pitch, double now)
        {
            Reset();
            if (clip == null) return;
            air.clip = hull.clip = clip;
            air.loop = hull.loop = loop;
            air.pitch = hull.pitch = pitch;
            finish = loop ? double.PositiveInfinity : now + clip.length / pitch;
            target = 1f;
            double start = AudioSettings.dspTime + 0.015;
            air.PlayScheduled(start);
            hull.PlayScheduled(start);
        }

        public void Fade() => target = 0;

        public void Pause(bool pause)
        {
            if (!Active || held == pause) return;
            held = pause;
            if (pause)
            {
                air.Pause();
                hull.Pause();
            }
            else
            {
                air.UnPause();
                hull.UnPause();
            }
        }

        public float Render(double now, float dt, float fade, float airGain, float hullGain, float spatial, float distance)
        {
            if (!Active) return 0f;
            float envelope = (float)Math.Min(1, Math.Max(0, (finish - now) / Math.Max(0.018, fade * 0.5)));
            gain = Mathf.MoveTowards(gain, Mathf.Min(target, envelope), dt / Mathf.Max(0.02f, fade));
            if (now >= finish || (target == 0f && gain <= 0.0001f))
            {
                Reset();
                return 0f;
            }

            air.spatialBlend = spatial;
            air.maxDistance = distance;
            hull.spatialBlend = spatial * 0.28f;
            hull.maxDistance = distance;
            air.volume = Mathf.Clamp01(airGain * gain);
            hull.volume = Mathf.Clamp01(hullGain * gain);
            return gain * (airGain + hullGain);
        }

        public void Reset()
        {
            if (Active)
            {
                air.Stop();
                hull.Stop();
                air.clip = hull.clip = null;
            }
            air.volume = hull.volume = 0;
            held = false;
            gain = target = 0;
        }
    }

    internal sealed class Voice
    {
        private readonly GameObject root;
        private readonly AudioLayer transient, motor;
        private ClipSet clips;
        private AudioClip pendingEnd;
        private float pitch, variance;
        private double loopAt, previewEnd, releaseEndAt;
        private bool winding, ending;
        public Mechanism Mechanism { get; private set; }
        public Category Category { get; private set; }
        public Profile Profile { get; private set; }
        public bool Opening { get; private set; }
        public bool Live => Category != null;
        public bool Running => Live && !ending;
        public bool Preview => Live && Mechanism == null;
        public float Weight { get; private set; }

        public Voice(Transform parent)
        {
            root = new GameObject("DeploymentSounds voice");
            root.transform.SetParent(parent, false);
            transient = new AudioLayer(Child("Transient"), Child("Transient hull"));
            motor = new AudioLayer(Child("Motor"), Child("Motor hull"));
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child;
        }

        public void Begin(Mechanism mechanism, Category category, Profile profile, bool opening,
            Settings settings, ClipCache cache, double now)
        {
            Reset();
            Mechanism = mechanism;
            Category = category;
            Profile = profile;
            Opening = opening;
            variance = 1 + UnityEngine.Random.Range(-settings.GainRandom, settings.GainRandom);
            pitch = Mathf.Clamp(profile.Pitch * (mechanism?.Pitch ?? 1f) *
                (1 + UnityEngine.Random.Range(-settings.PitchRandom, settings.PitchRandom)), 0.25f, 3f);
            clips = opening ? profile.Opening : profile.Closing;
            if (mechanism != null) root.transform.position = mechanism.Part.transform.position;
            AudioClip start = cache.Get(clips.Start);
            transient.Play(start, false, pitch, now);
            loopAt = start == null ? now : now + Math.Max(0, start.length / pitch - Math.Min(0.08f, settings.Fade));
            winding = true;
            previewEnd = now + 1.45;
        }

        public void Release(bool completed, ClipCache cache, float fade, double now)
        {
            if (!Live) return;
            if (ending)
            {
                if (!completed)
                {
                    pendingEnd = null;
                    transient.Fade();
                    motor.Fade();
                }
                return;
            }
            ending = true;
            winding = false;
            motor.Fade();
            bool wasPlayingTransient = transient.Active;
            transient.Fade();
            pendingEnd = completed ? cache.Get(clips.End) : null;
            releaseEndAt = now + (wasPlayingTransient ? Math.Min(fade, 0.04f) : 0f);
        }

        public void Pause(bool pause)
        {
            transient.Pause(pause);
            motor.Pause(pause);
        }

        public float Gain(Settings settings)
        {
            CategorySettings category = settings.For(Category.Id);
            return settings.Master * category.Volume * (Opening ? category.Open : category.Close) *
                Profile.Gain * (Mechanism?.Volume ?? 1f) * variance;
        }

        public void Frame(Settings settings, ClipCache cache, double now, float dt, float limiter,
            Vector3 ear, bool iva, Vessel active)
        {
            if (Preview && Running && now >= previewEnd) Release(true, cache, settings.Fade, now);
            if (winding && now >= loopAt)
            {
                winding = false;
                motor.Play(cache.Get(clips.Loop), true, pitch, now);
            }
            if (pendingEnd != null && now >= releaseEndAt)
            {
                var clip = pendingEnd;
                pendingEnd = null;
                transient.Play(clip, false, pitch, now);
            }

            float air = 1f;
            float hull = 0f;
            if (Mechanism != null)
            {
                Part part = Mechanism.Part;
                if (part == null || part.vessel == null)
                {
                    Reset();
                    return;
                }
                root.transform.position = part.transform.position;
                float squared = (root.transform.position - ear).sqrMagnitude;
                float distance = Mathf.Sqrt(squared);
                float attenuation = Mathf.Clamp01(1f - distance / settings.Distance);
                float pressure = Mathf.Clamp01((float)part.staticPressureAtm);
                bool sameVessel = part.vessel == active;
                bool internalView = iva && sameVessel;
                float floor = settings.Vacuum ? 0.21f : 0f;
                float airTransmission = settings.Vacuum
                    ? Mathf.Lerp(1f, Mathf.Lerp(floor, 1f, Mathf.Sqrt(pressure)), settings.Pressure)
                    : pressure <= 0.00001f ? 0f : Mathf.Lerp(1f, Mathf.Sqrt(pressure), settings.Pressure);
                air = airTransmission * (internalView ? 0.43f : 1f) *
                    (internalView ? settings.Interior : settings.Exterior);
                air *= Mathf.Pow(attenuation, 1.1f - 0.75f * settings.Spatial);
                hull = sameVessel && (settings.Vacuum || pressure > 0.00001f)
                    ? settings.Vibration * (internalView ? 0.82f * settings.Interior : 0.40f * settings.Exterior) *
                        Mathf.Lerp(settings.Vacuum ? 1f : airTransmission, 0.65f, pressure) * attenuation
                    : 0f;
            }

            float factor = 0.16f * Gain(settings) * limiter;
            float spatial = Preview ? 0f : settings.Spatial;
            Weight = transient.Render(now, dt, Mathf.Min(settings.Fade, 0.065f), air * factor, hull * factor, spatial, settings.Distance) +
                motor.Render(now, dt, settings.Fade, air * factor, hull * factor, spatial, settings.Distance);
            if (ending && pendingEnd == null && !transient.Active && !motor.Active) Reset();
        }

        public void Reset()
        {
            transient.Reset();
            motor.Reset();
            clips = null;
            pendingEnd = null;
            winding = ending = false;
            Mechanism = null;
            Profile = null;
            Category = null;
            Weight = 0;
        }

        public void Destroy() => Object.Destroy(root);
    }

    internal sealed class Playback
    {
        private readonly List<Voice> pool = new List<Voice>();
        private readonly ClipCache cache = new ClipCache();
        private readonly Catalog catalog;
        private readonly Transform root;
        private bool paused;
        private float limiter = 1f;
        public double Now { get; private set; }

        public Playback(Transform root, Catalog catalog)
        {
            this.root = root;
            this.catalog = catalog;
        }

        public void Begin(Mechanism mechanism, bool opening, Settings settings)
        {
            if (!settings.Enabled || settings.Muted || settings.Master <= 0 ||
                !settings.For(mechanism.Category.Id).Enabled || paused) return;
            foreach (Voice voice in pool)
                if (voice.Mechanism == mechanism && voice.Running) return;
            Camera camera = HighLogic.LoadedSceneIsFlight ? CameraManager.GetCurrentCamera() : Camera.main;
            Vector3 ear = camera == null ? (Vector3)FlightGlobals.camera_position : camera.transform.position;
            if ((mechanism.Part.transform.position - ear).sqrMagnitude >= settings.Distance * settings.Distance) return;

            Profile profile = mechanism.Override ?? settings.Select(mechanism.Category, catalog);
            Voice next = Rent(settings.Voices, false);
            if (next == null)
            {
                Trace(mechanism, profile, "silent", "voice limit");
                return;
            }
            next.Begin(mechanism, mechanism.Category, profile, opening, settings, cache, Now);
            Trace(mechanism, profile, "start", opening ? "opening" : "closing");
        }

        public void End(Mechanism mechanism, bool complete, string reason, Settings settings)
        {
            foreach (Voice voice in pool)
            {
                if (voice.Mechanism != mechanism || (!voice.Running && complete)) continue;
                voice.Release(complete, cache, settings.Fade, Now);
                Trace(mechanism, voice.Profile, complete ? "end" : "fade", reason);
            }
        }

        public void Forget(Part part)
        {
            foreach (Voice voice in pool)
            {
                if (voice.Mechanism == null || !ReferenceEquals(voice.Mechanism.Part, part)) continue;
                Trace(voice.Mechanism, voice.Profile, "stopped", "part removed");
                voice.Reset();
            }
        }

        public void Preview(Category category, bool opening, Settings settings)
        {
            StopPreview();
            if (!settings.Enabled || settings.Muted || paused || !settings.For(category.Id).Enabled) return;
            Voice next = Rent(settings.Voices, true);
            next?.Begin(null, category, settings.Select(category, catalog), opening, settings, cache, Now);
        }

        public void StopPreview()
        {
            foreach (Voice voice in pool)
                if (voice.Preview) voice.Reset();
        }

        private Voice Rent(int limit, bool preview)
        {
            Voice available = null;
            Voice tail = null;
            int active = 0;
            foreach (Voice voice in pool)
            {
                if (!voice.Live)
                {
                    if (available == null) available = voice;
                    continue;
                }
                active++;
                if ((!voice.Running || preview) && (tail == null || voice.Weight < tail.Weight))
                    tail = voice;
            }
            if (active >= limit)
            {
                tail?.Reset();
                return tail;
            }
            if (available != null) return available;
            var created = new Voice(root);
            pool.Add(created);
            return created;
        }

        public void Pause(bool value)
        {
            if (paused == value) return;
            paused = value;
            foreach (Voice voice in pool)
                if (voice.Live) voice.Pause(value);
        }

        public void StopAll(bool includePreview = true)
        {
            foreach (Voice voice in pool)
                if (includePreview || !voice.Preview) voice.Reset();
        }

        public void Update(Settings settings, float dt, bool iva, Vessel active)
        {
            if (!settings.Enabled || settings.Muted)
            {
                StopAll();
                return;
            }
            if (paused) return;

            Now += dt;
            int used = 0;
            float requested = 0;
            foreach (Voice voice in pool)
            {
                if (!voice.Live) continue;
                if (!settings.For(voice.Category.Id).Enabled || used >= settings.Voices)
                {
                    voice.Reset();
                    continue;
                }
                used++;
                float sceneGain = voice.Preview ? 1f : iva && voice.Mechanism.Part != null &&
                    voice.Mechanism.Part.vessel == active ? settings.Interior : settings.Exterior;
                requested += voice.Gain(settings) * sceneGain;
            }
            if (used == 0) return;

            Camera camera = HighLogic.LoadedSceneIsFlight ? CameraManager.GetCurrentCamera() : Camera.main;
            Vector3 ear = camera == null ? (Vector3)FlightGlobals.camera_position : camera.transform.position;
            float target = Mathf.Min(1 / Mathf.Sqrt(used), 5f / Mathf.Max(1f, requested));
            limiter = Mathf.MoveTowards(limiter, target, dt * (target < limiter ? 16f : 2f));
            foreach (Voice voice in pool)
                if (voice.Live)
                    voice.Frame(settings, cache, Now, dt, limiter, ear, iva, active);
        }

        public void Dispose()
        {
            StopAll();
            foreach (Voice voice in pool) voice.Destroy();
            pool.Clear();
        }

        private static void Trace(Mechanism m, Profile profile, string phase, string reason)
        {
            if (Log.DebugEnabled)
                Log.Trace(m.Part.name + " " + m.Module.moduleName + " " + m.Category.Id + "/" + m.Name + " profile=" + profile.Id +
                    " audio=" + phase + " reason=" + reason);
        }
    }
}
