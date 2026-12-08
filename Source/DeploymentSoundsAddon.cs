using KSP.UI.Screens;
using UnityEngine;

namespace DeploymentSounds
{
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public sealed class DeploymentSoundsAddon : MonoBehaviour
    {
        private ApplicationLauncherButton button;
        private Texture2D activeIcon, inactiveIcon;
        private Playback playback;
        private FlightMonitor flight;
        private SettingsWindow window;
        private bool hideUi, dirty, lastIconActive, initialized;
        private float saveAt;
        internal Settings Options { get; private set; }
        internal bool WindowOpen { get; private set; }

        private void Start()
        {
            if (!(HighLogic.LoadedSceneIsFlight || HighLogic.LoadedSceneIsEditor ||
                HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.TRACKSTATION))
            {
                Destroy(this);
                return;
            }

            Options = SettingsStore.Load();
            Log.DebugEnabled = Options.Debug;
            var catalog = new Catalog();
            playback = new Playback(transform, catalog);
            if (HighLogic.LoadedSceneIsFlight) flight = new FlightMonitor(catalog, playback);
            window = new SettingsWindow(this, catalog, new Localization());
            activeIcon = GameDatabase.Instance.GetTexture("DeploymentSounds/Textures/gear", false);
            inactiveIcon = GameDatabase.Instance.GetTexture("DeploymentSounds/Textures/gear-disabled", false);
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(LauncherDestroyed);
            GameEvents.onHideUI.Add(HideUi);
            GameEvents.onShowUI.Add(ShowUi);
            initialized = true;
            AddButton();
        }

        private void AddButton()
        {
            if (button != null || ApplicationLauncher.Instance == null || !ApplicationLauncher.Ready) return;
            lastIconActive = Options.Enabled && !Options.Muted;
            var scenes = ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW |
                ApplicationLauncher.AppScenes.VAB | ApplicationLauncher.AppScenes.SPH |
                ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION;
            button = ApplicationLauncher.Instance.AddModApplication(OpenWindow, ClosedByToolbar, null, null,
                null, null, scenes, lastIconActive ? activeIcon : inactiveIcon);
        }

        private void LauncherDestroyed()
        {
            button = null;
            ClosedByToolbar();
        }

        private void OpenWindow() => WindowOpen = true;

        private void ClosedByToolbar()
        {
            WindowOpen = false;
            window?.Unlock();
            StopPreview();
        }

        internal void CloseWindow()
        {
            ClosedByToolbar();
            button?.SetFalse(false);
        }

        private void HideUi()
        {
            hideUi = true;
            window?.Unlock();
            StopPreview();
        }

        private void ShowUi() => hideUi = false;

        internal void SettingsChanged()
        {
            Log.DebugEnabled = Options.Debug;
            dirty = true;
            saveAt = Time.unscaledTime + 0.45f;
            bool iconActive = Options.Enabled && !Options.Muted;
            if (button != null && iconActive != lastIconActive)
                button.SetTexture(iconActive ? activeIcon : inactiveIcon);
            lastIconActive = iconActive;
        }

        internal void RestoreDefaults()
        {
            Options = new Settings();
            StopPreview();
            SettingsChanged();
        }

        internal void Preview(Category category, bool opening) => playback?.Preview(category, opening, Options);
        internal void StopPreview() => playback?.StopPreview();

        private void LateUpdate()
        {
            if (!initialized) return;
            if (dirty && Time.unscaledTime >= saveAt)
            {
                dirty = !SettingsStore.Save(Options);
                if (dirty) saveAt = Time.unscaledTime + 10f;
            }

            flight?.Update(Options, Time.unscaledTime);
            var camera = CameraManager.Instance;
            bool iva = HighLogic.LoadedSceneIsFlight && camera != null &&
                (camera.currentCameraMode == CameraManager.CameraMode.IVA ||
                    camera.currentCameraMode == CameraManager.CameraMode.Internal);
            playback.Update(Options, Time.unscaledDeltaTime, iva, flight == null ? null : FlightGlobals.ActiveVessel);
        }

        private void OnGUI()
        {
            if (WindowOpen && !hideUi) window?.Draw();
        }

        private void OnDestroy()
        {
            if (!initialized) return;
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Remove(LauncherDestroyed);
            GameEvents.onHideUI.Remove(HideUi);
            GameEvents.onShowUI.Remove(ShowUi);
            if (button != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(button);
            flight?.Dispose();
            playback?.Dispose();
            window?.Dispose();
            if (dirty) SettingsStore.Save(Options);
        }
    }
}
