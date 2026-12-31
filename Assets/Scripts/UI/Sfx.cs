using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

namespace Sector.UI
{
    public enum Cue
    {
        Click,
        Select,
        Assign,
        Deny,
        Alert,
        Choose,
        Type,
        EndCycle,
        Reveal,
        Success,
        Fail,
        Glitch,
        Concept,
        Settle,
        Tab,        // moving between pages and tabs (2026-12-24: Assign's wall switch, quieter)
    }

    // The mixer's channels under Master (Resources/Audio/Mixer.mixer; each group's volume is exposed as <name>Vol).
    public enum SoundChannel
    {
        Master,
        Music,
        Ambience,
        Sfx,
    }

    // The game's sound (2026-12-23): recorded effects instead of the old synthesized sine tones (the user found them
    // unnatural). Effects are Resources/Audio/Sfx/<Cue>.wav, picked and levelled by Tools/Audio/sfx_install.py.
    // Background music is every clip in Resources/Audio/Music (the user makes them with Suno), played in name order
    // and faded into each other; ambience is the first clip in Resources/Audio/Ambience, looped. Each goes through its
    // own mixer group, so the volumes can be set apart (SetVolume, kept in PlayerPrefs for the settings menu to come).
    public class Sfx : MonoBehaviour
    {
        const float MusicFade = 4f;     // seconds a track fades in and out
        const float MusicGap = 3f;      // silence between tracks

        [SerializeField, Range(0f, 1f)] float volume = 0.8f;

        readonly Dictionary<Cue, AudioClip> clips = new Dictionary<Cue, AudioClip>();
        AudioMixer mixer;
        AudioSource source, music, ambience;
        AudioClip[] tracks = new AudioClip[0];
        int track = -1;
        float musicLevel = 0.7f, nextTrackAt;

        void Awake()
        {
            mixer = Resources.Load<AudioMixer>("Audio/Mixer");
            source = MakeSource(SoundChannel.Sfx, false);
            music = MakeSource(SoundChannel.Music, false);
            ambience = MakeSource(SoundChannel.Ambience, true);

            foreach (Cue cue in System.Enum.GetValues(typeof(Cue)))
            {
                var clip = Resources.Load<AudioClip>("Audio/Sfx/" + cue);
                if (clip != null)
                    clips[cue] = clip;
            }
            tracks = Resources.LoadAll<AudioClip>("Audio/Music").OrderBy(c => c.name).ToArray();
            var amb = Resources.LoadAll<AudioClip>("Audio/Ambience").OrderBy(c => c.name).FirstOrDefault();
            if (amb != null)
            {
                ambience.clip = amb;
                ambience.volume = 0.5f;
                ambience.Play();
            }
            nextTrackAt = 1f;
        }

        void Start()
        {
            // the mixer can only be set once it is running
            foreach (SoundChannel ch in System.Enum.GetValues(typeof(SoundChannel)))
                Apply(ch, GetVolume(ch));
        }

        void Update()
        {
            if (tracks.Length == 0)
                return;
            float t = Time.unscaledTime;
            if (!music.isPlaying && t >= nextTrackAt)
            {
                track = (track + 1) % tracks.Length;
                music.clip = tracks[track];
                music.volume = 0f;
                music.Play();
            }
            if (music.isPlaying && music.clip != null)
            {
                float at = music.time, left = music.clip.length - at;
                music.volume = musicLevel * Mathf.Clamp01(Mathf.Min(at, left) / MusicFade);
                if (left < 0.1f)
                    nextTrackAt = t + MusicGap;
            }
        }

        AudioSource MakeSource(SoundChannel channel, bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            var group = mixer != null ? mixer.FindMatchingGroups(channel.ToString()).FirstOrDefault() : null;
            if (group != null)
                s.outputAudioMixerGroup = group;
            return s;
        }

        public void Play(Cue cue, float scale = 1f)
        {
            if (source != null && clips.TryGetValue(cue, out var clip))
                source.PlayOneShot(clip, volume * scale);
        }

        // 0..1 for each channel, saved between runs
        public static float GetVolume(SoundChannel channel) => PlayerPrefs.GetFloat("vol_" + channel, 1f);

        public void SetVolume(SoundChannel channel, float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat("vol_" + channel, value);
            Apply(channel, value);
        }

        void Apply(SoundChannel channel, float value)
        {
            if (mixer != null)
                mixer.SetFloat(channel + "Vol", value <= 0.0001f ? -80f : 20f * Mathf.Log10(value));
        }
    }
}
