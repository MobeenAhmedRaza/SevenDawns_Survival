using System;
using System.Collections.Generic;
using UnityEngine;

namespace SevenDawns
{
    /// <summary>
    /// Music with crossfade, looping ambience, one-shot effects and voice-over. A clip saved as
    /// Resources/Audio/&lt;id&gt; is used when it exists; until then effects, music and ambience are
    /// simple generated tones, so the mix can be judged before real audio arrives.
    /// </summary>
    static class Sound
    {
        // Effect ids the game itself plays. Story data can name any id in a node's "sfx".
        public const string Tap = "SFX_TAP", Hit = "SFX_HIT", Miss = "SFX_MISS", Success = "SFX_SUCCESS",
            Fail = "SFX_FAIL", Gain = "SFX_GAIN", Loss = "SFX_LOSS", Toast = "SFX_TOAST", Alarm = "SFX_ALARM";

        const float CrossfadeSeconds = 1.2f, MusicVolume = 0.35f, AmbienceVolume = 0.25f, EffectVolume = 0.8f;
        const int Rate = 22050;

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static AudioSource musicA, musicB, ambience, effects, voice;
        static string musicId, ambienceId;
        static bool musicOnA;

        public static void Init(GameObject host)
        {
            cache.Clear();
            musicId = ambienceId = null;
            musicA = Source(host, true);
            musicB = Source(host, true);
            ambience = Source(host, true);
            effects = Source(host, false);
            voice = Source(host, false);
        }

        static AudioSource Source(GameObject host, bool loop)
        {
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0f;
            return source;
        }

        /// <summary>Call once a frame: moves the crossfade along and applies the mute settings.</summary>
        public static void Tick(float seconds)
        {
            if (musicA == null) return;
            var profile = ProfileStore.Current;
            var step = seconds / CrossfadeSeconds;
            var musicOn = profile.music ? MusicVolume : 0f;

            Approach(musicA, musicOnA ? musicOn : 0f, step * MusicVolume);
            Approach(musicB, musicOnA ? 0f : musicOn, step * MusicVolume);
            Approach(ambience, profile.sound && ambienceId != null ? AmbienceVolume : 0f, step * AmbienceVolume);
            effects.volume = profile.sound ? EffectVolume : 0f;
            voice.volume = profile.sound ? 1f : 0f;
        }

        static void Approach(AudioSource source, float target, float step)
        {
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (source.volume <= 0f && target <= 0f && source.isPlaying) source.Stop();
            else if (target > 0f && !source.isPlaying && source.clip != null) source.Play();
        }

        /// <summary>Crossfades to a music track. Null or empty fades the music out.</summary>
        public static void Music(string id)
        {
            if (musicA == null) return;
            id = string.IsNullOrEmpty(id) ? null : id;
            if (id == musicId) return;
            musicId = id;

            // The idle source takes the new track and the two swap roles.
            musicOnA = !musicOnA;
            var incoming = musicOnA ? musicA : musicB;
            incoming.clip = id == null ? null : Clip(id);
            incoming.volume = 0f;
        }

        public static void Ambience(string id)
        {
            if (ambience == null) return;
            id = string.IsNullOrEmpty(id) ? null : id;
            if (id == ambienceId) return;
            ambienceId = id;
            ambience.Stop();
            ambience.clip = id == null ? null : Clip(id);
            ambience.volume = 0f;
        }

        public static void Play(string id)
        {
            if (effects == null || string.IsNullOrEmpty(id) || !ProfileStore.Current.sound) return;
            var clip = Clip(id);
            if (clip != null) effects.PlayOneShot(clip);
        }

        /// <summary>Plays a voice-over line, cutting off the one before. Silent when there is no recording.</summary>
        public static void Voice(string id)
        {
            if (voice == null) return;
            voice.Stop();
            if (string.IsNullOrEmpty(id)) return;
            var clip = Resources.Load<AudioClip>("Audio/" + id);
            if (clip == null) return;
            voice.clip = clip;
            voice.Play();
        }

        public static string CurrentMusic => musicId;
        public static string CurrentAmbience => ambienceId;

        static AudioClip Clip(string id)
        {
            if (cache.TryGetValue(id, out var clip)) return clip;
            clip = Resources.Load<AudioClip>("Audio/" + id);
            if (clip == null) clip = StandIn(id);
            return cache[id] = clip;
        }

        // ---------- generated stand-ins ----------

        static AudioClip StandIn(string id)
        {
            if (id.StartsWith("MUS_", StringComparison.Ordinal)) return Pad(id);
            if (id.StartsWith("AMB_", StringComparison.Ordinal)) return Wind(id);
            switch (id)
            {
                case Tap: return Notes(id, 0.05f, 880f);
                case Hit: return Notes(id, 0.07f, 1320f);
                case Miss: return Notes(id, 0.16f, 160f);
                case Success: return Notes(id, 0.11f, 660f, 880f, 1320f);
                case Fail: return Notes(id, 0.16f, 330f, 247f, 165f);
                case Gain: return Notes(id, 0.07f, 990f, 1320f);
                case Loss: return Notes(id, 0.09f, 440f, 330f);
                case Toast: return Notes(id, 0.09f, 784f, 1047f);
                case Alarm: return Notes(id, 0.12f, 740f, 370f, 740f, 370f);
                default: return Notes(id, 0.1f, 300f + Hash(id) % 600);
            }
        }

        static uint Hash(string id)
        {
            uint hash = 2166136261;
            foreach (var c in id) hash = (hash ^ c) * 16777619;
            return hash;
        }

        // A run of short notes, each fading out.
        static AudioClip Notes(string name, float noteSeconds, params float[] frequencies)
        {
            var perNote = (int)(noteSeconds * Rate);
            var data = new float[perNote * frequencies.Length];
            for (var n = 0; n < frequencies.Length; n++)
                for (var i = 0; i < perNote; i++)
                {
                    var fade = 1f - (float)i / perNote;
                    data[n * perNote + i] = Mathf.Sin(2f * Mathf.PI * frequencies[n] * i / Rate) * fade * fade * 0.5f;
                }
            return Make(name, data);
        }

        // A slow three-note chord that loops cleanly; the id picks the key and whether it is minor.
        static AudioClip Pad(string id)
        {
            const float seconds = 8f;
            var hash = Hash(id);
            var root = 110f * Mathf.Pow(2f, (hash % 7) / 12f);
            var third = root * (hash % 2 == 0 ? 1.189f : 1.26f);
            var data = new float[(int)(seconds * Rate)];
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / Rate;
                // Whole cycles of the swell fit the clip, so the loop point is silent on both sides.
                var swell = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / (seconds / 2f));
                data[i] = (Mathf.Sin(2f * Mathf.PI * root * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * third * t) +
                           0.5f * Mathf.Sin(2f * Mathf.PI * root * 1.498f * t)) * swell * 0.2f;
            }
            return Make(id, data);
        }

        // Soft filtered noise that rises and falls: wind, a street, a room.
        static AudioClip Wind(string id)
        {
            const float seconds = 6f;
            var random = new System.Random((int)Hash(id));
            var data = new float[(int)(seconds * Rate)];
            var smooth = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                smooth += ((float)random.NextDouble() * 2f - 1f - smooth) * 0.04f;
                var t = (float)i / Rate;
                var swell = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / seconds);
                data[i] = smooth * (0.3f + 0.7f * swell) * 1.5f;
            }
            return Make(id, data);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>What the player feels and hears for a right or wrong move in a minigame.</summary>
    static class Feedback
    {
        public static void Hit()
        {
            Haptics.Hit();
            Sound.Play(Sound.Hit);
        }

        public static void Miss()
        {
            Haptics.Miss();
            Sound.Play(Sound.Miss);
        }
    }
}
