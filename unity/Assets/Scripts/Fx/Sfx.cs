using System.Collections.Generic;
using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// One-shot sound effects through a single hidden AudioSource, loaded from
    /// Resources/sounds (synced from game-assets/sound-effects). Clip names are the file
    /// names without extension.
    /// </summary>
    public static class Sfx
    {
        public const string CardDraw = "card-draw";
        public const string TitleClaim = "title-claim";
        public const string AttackCard = "attack-card";
        public const string ButtonClick = "button-click";
        public const string CashRegister = "cash-register";
        public const string Coins = "coins";
        public const string WhinyBaby = "whiny-baby";
        public const string YourTurn = "your-turn-notification";
        public const string SaleRoll = "sale-roll";
        public const string RefreshMarket = "refresh-black-market";
        public const string LemonLordDraw = "lemon-lord-draw";
        public const string CardPlay = "card-play";
        public const string PageTurn = "page-turn";

        /// <summary>The spoken pace for a bot-speed setting ("slow"/"medium"/"fast").</summary>
        public static string BotSpeed(string speed) => "bot-speeds/bot-speed-" + speed;

        /// <summary>In percent: the whole volume model moves in fives.</summary>
        public const int VolumeStep = 5;

        private const string VolumePref = "lw_sfx_volume";
        private const string LegacyMutePref = "lw_sound"; // pre-slider on/off toggle

        private static AudioSource _source;
        private static readonly Dictionary<string, AudioClip> Clips =
            new Dictionary<string, AudioClip>();

        /// <summary>0-100 in steps of <see cref="VolumeStep"/>. Persisted and applied globally.</summary>
        public static int Volume
        {
            get
            {
                int stored = PlayerPrefs.GetInt(VolumePref,
                    PlayerPrefs.GetInt(LegacyMutePref, 1) == 0 ? 0 : 100);
                return Mathf.Clamp(Mathf.RoundToInt(stored / (float)VolumeStep) * VolumeStep, 0, 100);
            }
            set
            {
                int level = Mathf.Clamp(Mathf.RoundToInt(value / (float)VolumeStep) * VolumeStep, 0, 100);
                PlayerPrefs.SetInt(VolumePref, level);
                PlayerPrefs.Save();
                ApplySavedVolume();
            }
        }

        /// <summary>Push the saved level onto the listener; call once at boot.</summary>
        public static void ApplySavedVolume()
        {
            AudioListener.volume = Volume / 100f;
        }

        public static void Play(string name, float volume = 1f)
        {
            if (_source == null)
            {
                _source = CreateChannel("Sfx");
            }
            var clip = ClipOf(name);
            if (clip != null)
            {
                EnsureLoaded(clip);
                _source.PlayOneShot(clip, volume);
            }
        }

        /// <summary>How long a sound runs, for motion timed to it; 0 when the build has no such sound.</summary>
        public static float SoundDurationSeconds(string name)
        {
            var clip = ClipOf(name);
            return clip != null ? clip.length : 0f;
        }

        private static AudioClip ClipOf(string name)
        {
            if (!Clips.TryGetValue(name, out var clip))
            {
                Clips[name] = clip = Resources.Load<AudioClip>("sounds/" + name);
            }
            return clip;
        }

        /// <summary>
        /// The project imports its clips without "Preload Audio Data", so a clip arrives as a name
        /// with no samples behind it. Asking for it to be played does not reliably wait for them:
        /// the first play of a clip in a session could come out silent, which for a sound heard
        /// once a game (the Black Market refresh) meant never hearing it at all.
        /// </summary>
        public static void EnsureLoaded(AudioClip clip)
        {
            if (clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        /// <summary>
        /// A hidden AudioSource that outlives scene changes, for a kind of sound that needs its own
        /// volume or needs stopping apart from the rest (voice lines). The saved Sound Effects
        /// level still applies on top: that one sits on the listener.
        /// </summary>
        public static AudioSource CreateChannel(string name)
        {
            var go = new GameObject(name, typeof(AudioSource));
            Object.DontDestroyOnLoad(go);
            var channel = go.GetComponent<AudioSource>();
            channel.playOnAwake = false;
            if (Object.FindFirstObjectByType<AudioListener>() == null)
            {
                go.AddComponent<AudioListener>(); // code-built scene may lack one
            }
            return channel;
        }
    }
}
