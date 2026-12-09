using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LemonadeWars.Unity
{
    /// <summary>
    /// The voices players' cards speak in, loaded from Resources/voices/&lt;voice&gt; (synced from
    /// game-assets/audio by tools/sync_unity.sh), and this player's settings for them: whether
    /// they hear the other players' voices, which voice their own cards use, how loud voices are
    /// here, and whether explicit lines may play.
    /// </summary>
    public static class VoiceLines
    {
        /// <summary>The voice setting for a player who speaks with none.</summary>
        public const string NoVoice = "";

        // The key predates the split into "others' voices" and "your voice": it was the master switch.
        private const string HearOtherVoicesPref = "lw_voices_on";
        private const string MyVoicePref = "lw_voice";
        private const string ExplicitPref = "lw_voice_explicit";
        private const string VolumePref = "lw_voice_volume";
        /// <summary>In percent, like the Sound Effects level.</summary>
        public const int VolumeStep = 5;
        /// <summary>One voice id per line: Resources folders cannot be listed at runtime.</summary>
        private const string IndexResource = "voices/index";

        /// <summary>After a line ends, the table stays quiet of new ones this long: cards land in bursts, and line after line is noise.</summary>
        private const float QuietAfterLineSeconds = 3f;

        private static List<string> _available;
        private static AudioSource _channel;
        /// <summary>When the line now in the air, and the quiet owed after it, will be over.</summary>
        private static float _quietUntil = float.NegativeInfinity;
        private static readonly Dictionary<string, VoiceLineBank> Banks = new Dictionary<string, VoiceLineBank>();

        /// <summary>Every voice that shipped with this build, by id (its folder name).</summary>
        public static IReadOnlyList<string> Available
        {
            get
            {
                if (_available == null)
                {
                    var index = Resources.Load<TextAsset>(IndexResource);
                    _available = (index == null ? "" : index.text)
                        .Split('\n')
                        .Select(line => line.Trim())
                        .Where(line => line.Length > 0)
                        .ToList();
                }
                return _available;
            }
        }

        /// <summary>
        /// Whether this player hears the other players' lines; on until they turn it off. Their own
        /// voice is not its business: that is silenced by choosing <see cref="NoVoice"/>.
        /// </summary>
        public static bool HearOtherVoices
        {
            get => PlayerPrefs.GetInt(HearOtherVoicesPref, 1) != 0;
            set => SaveFlag(HearOtherVoicesPref, value);
        }

        /// <summary>
        /// The voice this player has chosen for their cards, which is also what the table is told
        /// they sound like; <see cref="NoVoice"/> until they pick one. A saved voice this build no
        /// longer ships counts as none.
        /// </summary>
        public static string MyVoice
        {
            get
            {
                string saved = PlayerPrefs.GetString(MyVoicePref, NoVoice);
                return Available.Contains(saved) ? saved : NoVoice;
            }
            set
            {
                PlayerPrefs.SetString(MyVoicePref, value ?? NoVoice);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Lets the explicit takes into the mix for this listener. Off until they ask for it.</summary>
        public static bool ExplicitMode
        {
            get => PlayerPrefs.GetInt(ExplicitPref, 0) != 0;
            set => SaveFlag(ExplicitPref, value);
        }

        /// <summary>
        /// 0-100 in steps of <see cref="VolumeStep"/>: how loud every voice is on this client only,
        /// under the Sound Effects level. A line already being said changes with it.
        /// </summary>
        public static int Volume
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(VolumePref, 100) / VolumeStep * VolumeStep, 0, 100);
            set
            {
                PlayerPrefs.SetInt(VolumePref, Mathf.Clamp(value, 0, 100));
                PlayerPrefs.Save();
                if (_channel != null)
                {
                    _channel.volume = Volume / 100f;
                }
            }
        }

        /// <summary>A line is being said right now.</summary>
        public static bool IsSpeaking => _channel != null && _channel.isPlaying;

        /// <summary>"kevin" as the settings screen spells it.</summary>
        public static string DisplayName(string voice) =>
            string.IsNullOrEmpty(voice) ? "None" : char.ToUpperInvariant(voice[0]) + voice.Substring(1);

        /// <summary>
        /// Says the voice's line for a card, if this listener hears that speaker and the voice has
        /// one, and no line is still being said or ended in the last few seconds: this one then
        /// goes unsaid, not said late.
        /// </summary>
        /// <param name="isOwnVoice">The speaker is this player, who always hears the voice they chose.</param>
        /// <returns>Whether a line was said, for sounds a spoken line stands in for.</returns>
        public static bool Speak(string voice, string cardId, bool isOwnVoice)
        {
            bool isTooSoon = Time.unscaledTime < _quietUntil;
            if (!IsHeard(isOwnVoice) || isTooSoon || !(BankOf(voice) is VoiceLineBank bank))
            {
                return false;
            }
            var line = bank.PickFor(cardId, ExplicitMode);
            Say(line);
            return line != null;
        }

        /// <summary>Plays any one clean line in place of whatever is being said, so a voice can be judged as it is chosen.</summary>
        public static void Audition(string voice)
        {
            if (BankOf(voice) is VoiceLineBank bank)
            {
                if (_channel != null)
                {
                    _channel.Stop(); // samples follow clicks: they must not pile up
                }
                Say(bank.PickSample());
            }
        }

        /// <summary>Lines overlap when players talk over each other, as they would. Null says nothing.</summary>
        private static void Say(AudioClip line)
        {
            if (line == null)
            {
                return;
            }
            if (_channel == null)
            {
                _channel = Sfx.CreateChannel("Voices");
            }
            _channel.volume = Volume / 100f;
            Sfx.EnsureLoaded(line);
            _channel.PlayOneShot(line);
            _quietUntil = Time.unscaledTime + line.length + QuietAfterLineSeconds;
        }

        /// <summary>Loads a voice's clips ahead of its first line, which would otherwise hitch as it is said.</summary>
        public static void Preload(string voice, bool isOwnVoice)
        {
            if (IsHeard(isOwnVoice))
            {
                BankOf(voice);
            }
        }

        private static bool IsHeard(bool isOwnVoice) => isOwnVoice || HearOtherVoices;

        /// <summary>Null for no voice, and for one this build does not ship (a newer client's, say).</summary>
        private static VoiceLineBank BankOf(string voice)
        {
            if (string.IsNullOrEmpty(voice) || !Available.Contains(voice))
            {
                return null;
            }
            if (!Banks.TryGetValue(voice, out var bank))
            {
                Banks[voice] = bank = new VoiceLineBank(Resources.LoadAll<AudioClip>("voices/" + voice));
            }
            return bank;
        }

        private static void SaveFlag(string pref, bool isOn)
        {
            PlayerPrefs.SetInt(pref, isOn ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
