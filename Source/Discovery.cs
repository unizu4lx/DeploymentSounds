using System;
using System.Collections.Generic;
using UnityEngine;
using ModuleWheels;

namespace DeploymentSounds
{
    internal sealed class Mechanism
    {
        public readonly Part Part;
        public readonly PartModule Module;
        public readonly string Name;
        public readonly Category Category;
        public readonly Profile Override;
        public readonly float Volume, Pitch;
        public readonly MotionState Motion = new MotionState();
        public bool Suspended, SilentRun;
        private readonly Func<MotionSample> read;

        public Mechanism(PartModule module, string name, Category category, Rule rule, Func<MotionSample> read)
        {
            Module = module;
            Part = module.part;
            Name = name;
            Category = category;
            Override = rule?.Profile;
            Volume = rule?.Volume ?? 1f;
            Pitch = rule?.Pitch ?? 1f;
            this.read = read;
        }

        public MotionSample Sample() => read();
    }

    internal static class Discovery
    {
        public static List<Mechanism> Find(Part part, Catalog catalog)
        {
            var result = new List<Mechanism>();
            var bays = new Dictionary<int, float>();
            var docking = new HashSet<int>();
            var bound = new HashSet<(int animator, string clip)>();
            for (int i = 0; i < part.Modules.Count; i++)
            {
                if (part.Modules[i] is ModuleCargoBay bay && bay.DeployModuleIndex >= 0)
                    bays[bay.DeployModuleIndex] = bay.closedPosition;
                if (part.Modules[i] is ModuleDockingNode node && node.deployAnimationController >= 0)
                    docking.Add(node.deployAnimationController);
            }

            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule module = part.Modules[i];
                if (module == null || module is DeploymentSoundRule) continue;
                string clip = AnimationName(module);
                Rule rule = catalog.Match(part, module, i, clip, false);
                bool cargo = bays.TryGetValue(i, out float closedPosition);
                string category = rule?.Category ?? Identify(module, cargo, docking.Contains(i));
                if (rule?.Exclude != true && category != null && catalog.Categories.TryGetValue(category, out Category definition))
                {
                    float closed = rule?.Closed ?? (cargo ? closedPosition : 0f);
                    float opened = rule?.Opened ?? (closed > 0.5f ? 0f : 1f);
                    Add(result, bound, module, clip, definition, rule, closed, opened);
                }

            }

            // Prefer a clip's native controller before considering additional bindings.
            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule module = part.Modules[i];
                if (module == null || module is DeploymentSoundRule) continue;
                foreach (string extra in catalog.ExtraClips(part, module, i, AnimationName(module)))
                {
                    Rule explicitRule = catalog.Match(part, module, i, extra, true);
                    if (explicitRule == null || explicitRule.Exclude || explicitRule.Category == null ||
                        !catalog.Categories.TryGetValue(explicitRule.Category, out Category custom)) continue;
                    Add(result, bound, module, extra, custom, explicitRule,
                        explicitRule.Closed ?? 0f, explicitRule.Opened ?? 1f, true);
                }
            }

            return result;
        }

        private static string Identify(PartModule module, bool cargo, bool docking)
        {
            if (cargo) return "CargoBays";
            if (docking && module is ModuleAnimateGeneric) return "DockingPorts";
            if (module is ModuleDeployableSolarPanel) return "SolarPanels";
            if (module is ModuleDeployableAntenna) return "Antennas";
            if (module is ModuleDeployableRadiator) return "Radiators";
            if (module is ModuleWheelDeployment) return "LandingGear";
            if (module is ModuleAnimationGroup || module is ModuleDeployablePart || module is RetractableLadder)
                return "Mechanisms";
            // Stock generic animations are specified by part and clip in the shipped CFG.
            return null;
        }

        private static string AnimationName(PartModule module)
        {
            if (module is ModuleDeployablePart deployable) return deployable.animationName;
            if (module is ModuleAnimateGeneric generic) return generic.animationName;
            if (module is ModuleWheelDeployment wheel) return wheel.animationStateName;
            if (module is ModuleAnimationGroup group) return group.deployAnimationName;
            if (module is RetractableLadder ladder) return ladder.ladderRetractAnimationName;
            return null;
        }

        private static Animation FindAnimation(Part part, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Animation[] matches = part.FindModelAnimators(name);
            foreach (Animation animation in matches)
                if (animation != null && animation[name] != null) return animation;
            return null;
        }

        private static void Add(List<Mechanism> result, HashSet<(int animator, string clip)> bound, PartModule module,
            string clip, Category category, Rule rule, float closed, float opened, bool explicitClip = false)
        {
            if (Mathf.Abs(opened - closed) < 0.01f)
            {
                Log.WarnOnce("limits:" + module.part.name + ":" + clip, "Identical open and closed positions for " + module.part.name + "/" + clip);
                return;
            }

            Animation animation = !explicitClip && module is ModuleAnimateGeneric generic && !string.IsNullOrEmpty(clip)
                ? generic.GetAnimation() : null;
            if (animation == null || animation[clip] == null) animation = FindAnimation(module.part, clip);
            AnimationState state = animation == null ? null : animation[clip];
            Func<MotionSample> read = null;
            AnimationState retractState = null;
            Animation retractAnimation = null;
            string retractClip = null;
            if (!explicitClip && module is ModuleWheelDeployment wheel)
            {
                float wheelClosed = rule?.Closed ?? wheel.retractedPosition;
                float wheelOpened = rule?.Opened ?? wheel.deployedPosition;
                if (Mathf.Abs(wheelOpened - wheelClosed) >= 0.01f)
                    read = () => ReadWheel(wheel, wheelClosed, wheelOpened);
            }
            else if (!explicitClip && module is ModuleDeployablePart deployable && state != null)
                read = () => ReadDeployable(deployable, animation, state, closed, opened);
            else if (!explicitClip && module is ModuleAnimationGroup group && state != null)
            {
                retractClip = group.deactivateAnimationName;
                retractAnimation = FindAnimation(module.part, retractClip);
                retractState = retractAnimation == null ? null : retractAnimation[retractClip];
                if (retractAnimation == animation && retractClip == clip) retractState = null;
                AnimationState secondary = retractState;
                read = () => ReadGroup(group, animation, state, retractAnimation, secondary, clip, closed, opened);
            }
            else if (!explicitClip && module is RetractableLadder ladder && state != null &&
                rule?.Closed == null && rule?.Opened == null)
            {
                var ladderMotion = new LadderMotion(ladder, animation, state);
                read = ladderMotion.Read;
            }
            else if (state != null)
            {
                var motion = Compatibility.BindMotion(module, rule);
                if (rule == null || string.IsNullOrEmpty(rule.MotionField) || motion != null)
                    read = () => ReadLegacy(module, animation, state, clip, closed, opened, motion);
            }

            if (read == null)
            {
                if (rule != null || !string.IsNullOrEmpty(clip))
                    Log.WarnOnce("binding:" + module.part.name + ":" + clip, "No supported motion source on " +
                        module.part.name + "/" + module.moduleName + "/" + (clip ?? "-"));
                return;
            }

            var key = (animation == null ? 0 : animation.GetInstanceID(), clip);
            var retractKey = (retractAnimation == null ? 0 : retractAnimation.GetInstanceID(), retractClip);
            if ((state != null && bound.Contains(key)) || (retractState != null && bound.Contains(retractKey))) return;
            if (state != null) bound.Add(key);
            if (retractState != null) bound.Add(retractKey);
            string label = string.IsNullOrEmpty(clip) ? module.moduleName : clip;
            if (retractState != null) label += " / " + retractClip;
            result.Add(new Mechanism(module, label, category, rule, read));
        }

        private sealed class LadderMotion
        {
            private readonly RetractableLadder ladder;
            private readonly Animation animation;
            private readonly AnimationState state;
            private float closed = 1f;

            public LadderMotion(RetractableLadder ladder, Animation animation, AnimationState state)
            {
                this.ladder = ladder;
                this.animation = animation;
                this.state = state;
            }

            public MotionSample Read()
            {
                if (animation == null) return new MotionSample(0, false, false, false, true);
                bool playing = IsPlaying(animation, state, ladder.ladderRetractAnimationName);
                float time = state.normalizedTime;
                if (!playing && (time < 0.001f || time > 0.999f))
                {
                    float endpoint = time < 0.5f ? 0f : 1f;
                    if (string.Equals(ladder.StateName, "Retracted", StringComparison.OrdinalIgnoreCase)) closed = endpoint;
                    if (string.Equals(ladder.StateName, "Extended", StringComparison.OrdinalIgnoreCase)) closed = 1f - endpoint;
                }
                float p = Normalize(time, closed, 1f - closed);
                return new MotionSample(p, playing, !playing && p <= 0.0005f, !playing && p >= 0.9995f);
            }
        }

        private static MotionSample ReadLegacy(PartModule module, Animation animation, AnimationState state,
            string clip, float closed, float opened, Func<bool> manualMotion)
        {
            if (animation == null)
                return new MotionSample(0, false, false, false, true);
            float progress = Normalize(state.normalizedTime, closed, opened);
            bool playing = manualMotion?.Invoke() ?? IsPlaying(animation, state, clip);
            bool disabled = false;
            if (module is ModuleAnimateGeneric generic && generic.animationName == clip)
            {
                disabled = generic.AnimationIsDisabledByVariant;
                playing |= generic.IsMoving();
                if (!playing) progress = Normalize(generic.GetScalar, closed, opened);
            }
            bool endpointValid = !playing;
            return new MotionSample(progress, playing, endpointValid && progress <= 0.0005f,
                endpointValid && progress >= 0.9995f, disabled);
        }

        private static MotionSample ReadDeployable(ModuleDeployablePart module, Animation animation,
            AnimationState state, float closed, float opened)
        {
            var status = module.deployState;
            bool broken = status == ModuleDeployablePart.DeployState.BROKEN || animation == null;
            if (broken) return new MotionSample(0, false, false, false, true);
            if (status == ModuleDeployablePart.DeployState.RETRACTED) return new MotionSample(0, false, true, false);
            if (status == ModuleDeployablePart.DeployState.EXTENDED) return new MotionSample(1, false, false, true);
            return new MotionSample(Normalize(state.normalizedTime, closed, opened),
                status == ModuleDeployablePart.DeployState.EXTENDING || status == ModuleDeployablePart.DeployState.RETRACTING,
                false, false);
        }

        private static MotionSample ReadGroup(ModuleAnimationGroup group, Animation deploy, AnimationState state,
            Animation retract, AnimationState retractState, string clip, float closed, float opened)
        {
            if (deploy == null) return new MotionSample(0, false, false, false, true);
            if (retract != null && retractState != null && IsPlaying(retract, retractState, group.deactivateAnimationName))
                return new MotionSample(1f - Mathf.Clamp01(retractState.normalizedTime), true, false, false);
            if (IsPlaying(deploy, state, clip))
                return new MotionSample(Normalize(state.normalizedTime, closed, opened), true, false, false);
            return new MotionSample(group.isDeployed ? 1f : 0f, false, !group.isDeployed, group.isDeployed);
        }

        private static MotionSample ReadWheel(ModuleWheelDeployment wheel, float closed, float opened)
        {
            float value = Normalize(wheel.Position, closed, opened);
            var state = wheel.fsm?.CurrentState;
            bool broken = state != null && state == wheel.st_inoperable;
            bool moving = state != null && (state == wheel.st_deploying || state == wheel.st_retracting);
            return new MotionSample(value, moving, (state == null || state == wheel.st_retracted) && value <= 0.001f,
                (state == null || state == wheel.st_deployed) && value >= 0.999f, broken);
        }

        private static bool IsPlaying(Animation animation, AnimationState state, string name)
        {
            return state.enabled && Mathf.Abs(state.speed) > 0.00001f && animation.IsPlaying(name);
        }

        private static float Normalize(float time, float closed, float opened)
        {
            return Mathf.Clamp01((time - closed) / (opened - closed));
        }
    }
}
