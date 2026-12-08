using System.Collections.Generic;
using UnityEngine;

namespace DeploymentSounds
{
    internal sealed class FlightMonitor
    {
        private readonly Catalog catalog;
        private readonly Playback audio;
        private readonly Dictionary<Part, List<Mechanism>> parts = new Dictionary<Part, List<Mechanism>>();
        private readonly HashSet<Part> present = new HashSet<Part>();
        private readonly List<Part> removed = new List<Part>();
        private readonly HashSet<Part> dying = new HashSet<Part>();
        private readonly List<Mechanism> idle = new List<Mechanism>();
        private readonly List<Mechanism> moving = new List<Mechanism>();
        private float scanAt, idleAt;
        private double motionTime;
        private bool dirty = true, baseline = true, paused, warp;

        public FlightMonitor(Catalog catalog, Playback audio)
        {
            this.catalog = catalog;
            this.audio = audio;
            GameEvents.onVesselChange.Add(OnVesselChange);
            GameEvents.onVesselWasModified.Add(MarkDirty);
            GameEvents.onVesselLoaded.Add(MarkDirty);
            GameEvents.onVesselUnloaded.Add(MarkDirty);
            GameEvents.onVesselDestroy.Add(MarkDirty);
            GameEvents.onVesselGoOnRails.Add(OnRails);
            GameEvents.onVesselGoOffRails.Add(OnRails);
            GameEvents.onPartDie.Add(OnPartDie);
            GameEvents.onVariantApplied.Add(OnVariant);
            GameEvents.onPartRepaired.Add(Rebind);
            GameEvents.onGamePause.Add(Pause);
            GameEvents.onGameUnpause.Add(Unpause);
            GameEvents.onGameStateLoad.Add(OnGameLoad);
        }

        private void MarkDirty(Vessel _) => dirty = true;

        private void OnRails(Vessel vessel)
        {
            dirty = true;
            if (vessel == null) return;
            foreach (Part part in vessel.parts)
            {
                if (!parts.TryGetValue(part, out List<Mechanism> list)) continue;
                audio.Forget(part);
                foreach (Mechanism mechanism in list) mechanism.Suspended = true;
            }
        }

        private void OnVariant(Part part, PartVariant _) => Rebind(part);

        private void Rebind(Part part)
        {
            if (ReferenceEquals(part, null)) return;
            Forget(part);
            dirty = true;
        }

        private void OnPartDie(Part part)
        {
            if (ReferenceEquals(part, null)) return;
            dying.Add(part);
            Forget(part);
            dirty = true;
        }

        private void OnVesselChange(Vessel _) => ResetBaseline();
        private void OnGameLoad(ConfigNode _) => ResetBaseline();

        private void ResetBaseline()
        {
            baseline = true;
            dirty = true;
            audio.StopAll(false);
        }

        private void Pause()
        {
            paused = true;
            audio.Pause(true);
        }

        private void Unpause()
        {
            paused = false;
            audio.Pause(false);
        }

        private void Forget(Part part)
        {
            audio.Forget(part);
            if (!parts.TryGetValue(part, out List<Mechanism> list)) return;
            foreach (Mechanism mechanism in list)
            {
                idle.Remove(mechanism);
                moving.Remove(mechanism);
            }
            parts.Remove(part);
        }

        public void Update(Settings settings, float time)
        {
            bool nowWarp = TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRateIndex > 0;
            if (nowWarp != warp)
            {
                warp = nowWarp;
                ResetBaseline();
            }
            if (paused || warp || !FlightGlobals.ready) return;
            motionTime += Time.unscaledDeltaTime;

            if (dirty || time >= scanAt)
            {
                Reconcile();
                scanAt = time + 2.5f;
                dirty = false;
            }

            if (baseline)
            {
                foreach (Mechanism mechanism in idle) SetBaseline(mechanism, motionTime);
                foreach (Mechanism mechanism in moving)
                {
                    SetBaseline(mechanism, motionTime);
                    idle.Add(mechanism);
                }
                moving.Clear();
                baseline = false;
                return;
            }

            for (int i = moving.Count - 1; i >= 0; i--)
            {
                Mechanism mechanism = moving[i];
                Poll(mechanism, settings);
                if (mechanism.Motion.IsMoving && !mechanism.Suspended) continue;
                SwapRemove(moving, i);
                idle.Add(mechanism);
            }

            if (time < idleAt) return;
            idleAt = time + 1f / settings.IdleHz;
            for (int i = idle.Count - 1; i >= 0; i--)
            {
                Mechanism mechanism = idle[i];
                Poll(mechanism, settings);
                if (!mechanism.Motion.IsMoving || mechanism.Suspended) continue;
                SwapRemove(idle, i);
                moving.Add(mechanism);
            }
        }

        private static void SwapRemove(List<Mechanism> items, int index)
        {
            items[index] = items[items.Count - 1];
            items.RemoveAt(items.Count - 1);
        }

        private void Reconcile()
        {
            present.Clear();
            var loaded = FlightGlobals.VesselsLoaded;
            if (loaded == null) return;
            foreach (Vessel vessel in loaded)
            {
                if (vessel == null || !vessel.loaded) continue;
                foreach (Part part in vessel.parts)
                {
                    if (part == null || dying.Contains(part)) continue;
                    present.Add(part);
                    if (parts.ContainsKey(part)) continue;
                    List<Mechanism> mechanisms = Discovery.Find(part, catalog);
                    parts.Add(part, mechanisms);
                    foreach (Mechanism mechanism in mechanisms)
                    {
                        SetBaseline(mechanism, motionTime);
                        idle.Add(mechanism);
                    }
                }
            }

            removed.Clear();
            foreach (Part part in parts.Keys)
                if (!present.Contains(part)) removed.Add(part);
            foreach (Part part in removed) Forget(part);
            dying.RemoveWhere(IsDestroyed);
        }

        private static bool IsDestroyed(Part part) => part == null || part.vessel == null;

        private static bool Accessible(Mechanism mechanism)
        {
            Part part = mechanism.Part;
            return part != null && mechanism.Module != null && part.vessel != null &&
                part.vessel.loaded && !part.vessel.packed;
        }

        private static void SetBaseline(Mechanism mechanism, double time)
        {
            mechanism.Suspended = !Accessible(mechanism);
            if (!mechanism.Suspended) mechanism.Motion.Reset(mechanism.Sample(), time);
            mechanism.SilentRun = false;
        }

        private void Poll(Mechanism mechanism, Settings settings)
        {
            Part part = mechanism.Part;
            if (!Accessible(mechanism) || (!settings.Nearby && part.vessel != FlightGlobals.ActiveVessel))
            {
                if (!mechanism.Suspended)
                    audio.End(mechanism, false, "vessel suspended", settings);
                mechanism.Suspended = true;
                return;
            }

            if (mechanism.Suspended)
            {
                SetBaseline(mechanism, motionTime);
                return;
            }

            MechanismState before = mechanism.Motion.State;
            MotionSample sample = mechanism.Sample();
            MotionEvent change = mechanism.Motion.Observe(sample, motionTime);
            bool playing = settings.Enabled && !settings.Muted && part.vessel != null &&
                settings.For(mechanism.Category.Id).Enabled;
            if (!playing && mechanism.Motion.IsMoving) mechanism.SilentRun = true;

            if (Log.DebugEnabled && before != mechanism.Motion.State)
                Log.Trace(part.name + " " + mechanism.Module.moduleName + " " + mechanism.Category.Id + "/" +
                    mechanism.Name + " " + before + " -> " + mechanism.Motion.State + " motion=" + change);

            switch (change)
            {
                case MotionEvent.Start:
                    mechanism.SilentRun = !playing;
                    if (playing) audio.Begin(mechanism, mechanism.Motion.State == MechanismState.Opening, settings);
                    break;
                case MotionEvent.Reverse:
                    audio.End(mechanism, false, "movement reversed", settings);
                    if (playing && !mechanism.SilentRun)
                        audio.Begin(mechanism, mechanism.Motion.State == MechanismState.Opening, settings);
                    break;
                case MotionEvent.Complete:
                    audio.End(mechanism, playing && !mechanism.SilentRun, "endpoint reached", settings);
                    mechanism.SilentRun = false;
                    break;
                case MotionEvent.Break:
                case MotionEvent.Interrupt:
                    audio.End(mechanism, false, change == MotionEvent.Break ? "mechanism broken" : "movement stopped", settings);
                    mechanism.SilentRun = false;
                    break;
            }
        }

        public void Dispose()
        {
            GameEvents.onVesselChange.Remove(OnVesselChange);
            GameEvents.onVesselWasModified.Remove(MarkDirty);
            GameEvents.onVesselLoaded.Remove(MarkDirty);
            GameEvents.onVesselUnloaded.Remove(MarkDirty);
            GameEvents.onVesselDestroy.Remove(MarkDirty);
            GameEvents.onVesselGoOnRails.Remove(OnRails);
            GameEvents.onVesselGoOffRails.Remove(OnRails);
            GameEvents.onPartDie.Remove(OnPartDie);
            GameEvents.onVariantApplied.Remove(OnVariant);
            GameEvents.onPartRepaired.Remove(Rebind);
            GameEvents.onGamePause.Remove(Pause);
            GameEvents.onGameUnpause.Remove(Unpause);
            GameEvents.onGameStateLoad.Remove(OnGameLoad);
            parts.Clear();
            moving.Clear();
            idle.Clear();
            dying.Clear();
            present.Clear();
            removed.Clear();
        }
    }
}
