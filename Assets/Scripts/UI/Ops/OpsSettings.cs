using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Sector.UI
{
    // The settings window (2026-12-24): the four volumes (Sfx.SetVolume, saved in PlayerPrefs) and the screen mode.
    // Opened from the title's 설정 and the HUD menu's 설정; layout Resources/UI/Settings.uxml, styles Settings.uss (st-*).
    // Time holds while it is open and runs again as before when it closes.
    public partial class OpsScreen
    {
        [NonSerialized] VisualElement settingsEl;
        [NonSerialized] bool settingsWasPaused;

        static readonly SoundChannel[] SettingsChannels = { SoundChannel.Master, SoundChannel.Music, SoundChannel.Ambience, SoundChannel.Sfx };

        void ShowSettings()
        {
            // a script reload in play mode builds a new document: build the window again in it
            if (settingsEl == null || settingsEl.panel == null)
                BuildSettings();
            if (settingsEl == null)
                return;
            foreach (var ch in SettingsChannels)
            {
                var row = settingsEl.Q("vol-" + ch);
                float v = Mathf.Round(Sfx.GetVolume(ch) * 100f);
                row.Q<Slider>("slider").SetValueWithoutNotify(v);
                row.Q<Label>("value").text = $"{v:0}%";
            }
            RefreshScreenMode();
            settingsWasPaused = paused;
            paused = true;
            if (pauseButton != null) RefreshTime();
            settingsEl.AddToClassList("st--on");
            settingsEl.BringToFront();
        }

        void CloseSettings()
        {
            if (settingsEl == null || !settingsEl.ClassListContains("st--on"))
                return;
            settingsEl.RemoveFromClassList("st--on");
            paused = settingsWasPaused;
            if (pauseButton != null) RefreshTime();
        }

        void BuildSettings()
        {
            var tree = Resources.Load<VisualTreeAsset>("UI/Settings");
            var sheet = Resources.Load<StyleSheet>("UI/Settings");
            if (tree == null || sheet == null)
                return;
            if (!root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
            tree.CloneTree(root);
            settingsEl = root.Q("settings");

            foreach (var ch in SettingsChannels)
            {
                var channel = ch;
                var row = settingsEl.Q("vol-" + ch);
                var slider = row.Q<Slider>("slider");
                var value = row.Q<Label>("value");
                slider.RegisterValueChangedCallback(e =>
                {
                    sfx.SetVolume(channel, e.newValue / 100f);
                    value.text = $"{e.newValue:0}%";
                });
                // a press to hear the new level of the effects (music and ambience are heard as they play)
                if (channel == SoundChannel.Sfx || channel == SoundChannel.Master)
                    slider.RegisterCallback<PointerUpEvent>(_ => sfx.Play(Cue.Click), TrickleDown.TrickleDown);
            }

            settingsEl.Q<Button>("screen-full").clicked += () => SetScreenMode(true);
            settingsEl.Q<Button>("screen-window").clicked += () => SetScreenMode(false);
            settingsEl.Q<Button>("settings-close").clicked += () => { sfx.Play(Cue.Click); CloseSettings(); };
            // a click on the dark around the panel closes it too
            settingsEl.RegisterCallback<ClickEvent>(e => { if (e.target == settingsEl) CloseSettings(); });
        }

        static bool IsFullScreen => Screen.fullScreenMode != FullScreenMode.Windowed;

        void SetScreenMode(bool full)
        {
            sfx.Play(Cue.Tab);
            var d = Display.main;
            if (full)
                Screen.SetResolution(d.systemWidth, d.systemHeight, FullScreenMode.FullScreenWindow);
            else
                Screen.SetResolution(Mathf.RoundToInt(d.systemWidth * 0.75f), Mathf.RoundToInt(d.systemHeight * 0.75f), FullScreenMode.Windowed);
            // the mode changes at the end of the frame; mark the choice now
            settingsEl.Q<Button>("screen-full").EnableInClassList("st-seg-item--on", full);
            settingsEl.Q<Button>("screen-window").EnableInClassList("st-seg-item--on", !full);
        }

        void RefreshScreenMode()
        {
            bool full = IsFullScreen;
            settingsEl.Q<Button>("screen-full").EnableInClassList("st-seg-item--on", full);
            settingsEl.Q<Button>("screen-window").EnableInClassList("st-seg-item--on", !full);
        }
    }
}
