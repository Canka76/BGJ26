using System;
using System.Collections.Generic;
using BGJ26.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BGJ26.Audio
{
    /// <summary>One 2D music, effect, and story-cue channel shared by the menu and shop.</summary>
    public sealed class ShopAudio : MonoBehaviour
    {
        private const string Root = "ShopAudio/";
        private static ShopAudio s_instance;

        private readonly Dictionary<string, AudioClip> _effects = new(StringComparer.Ordinal);
        private readonly Dictionary<string, AudioClip> _story = new(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _lastEffectTime = new(StringComparer.Ordinal);
        private AudioSource _musicSource;
        private AudioSource _effectsSource;
        private AudioSource _storySource;
        private AudioClip _mainTheme;
        private AudioClip _brewingTheme;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (s_instance != null) return;
            var root = new GameObject("Shop Audio");
            DontDestroyOnLoad(root);
            s_instance = root.AddComponent<ShopAudio>();
        }

        private void Awake()
        {
            _musicSource = CreateSource("Music", loop: true);
            _effectsSource = CreateSource("One Shots");
            _storySource = CreateSource("Story Cue");
            _mainTheme = Resources.Load<AudioClip>(Root + "Themes/main_theme");
            _brewingTheme = Resources.Load<AudioClip>(Root + "Themes/brewing_theme");
            foreach (var clip in Resources.LoadAll<AudioClip>(Root + "Effects")) _effects.Add(clip.name, clip);
            foreach (var clip in Resources.LoadAll<AudioClip>(Root + "Story")) _story.Add(clip.name, clip);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private AudioSource CreateSource(string channel, bool loop = false)
        {
            var child = new GameObject(channel);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            return source;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (s_instance == this) s_instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            StopStoryCue();
            _lastEffectTime.Clear();
            if (scene.name == GameScenes.Menu || scene.name == GameScenes.Game || scene.name == "Shop")
                SetBrewingMusic(false);
            else
            {
                _musicSource.Stop();
                _musicSource.clip = null;
            }
        }

        public static void SetBrewingMusic(bool brewing)
        {
            if (s_instance == null) return;
            var source = s_instance._musicSource;
            var clip = brewing ? s_instance._brewingTheme : s_instance._mainTheme;
            if (source.clip == clip) return;
            source.Stop();
            source.clip = clip;
            source.volume = brewing ? 0.42f : 0.22f;
            if (clip != null) source.Play();
        }

        public static void PlayEffect(string name, float minInterval = 0f)
        {
            var audio = s_instance;
            if (audio == null || !audio._effects.TryGetValue(name, out var clip)) return;
            if (minInterval > 0f)
            {
                float now = Time.unscaledTime;
                if (audio._lastEffectTime.TryGetValue(name, out var last) && now - last < minInterval) return;
                audio._lastEffectTime[name] = now;
            }
            float gain = name == "GeneralButtonPress" ? 0.35f : 0.75f;
            audio._effectsSource.PlayOneShot(clip, gain);
        }

        public static void PlayStoryCue(string name)
        {
            var audio = s_instance;
            if (audio == null || string.IsNullOrEmpty(name) || !audio._story.TryGetValue(name, out var clip))
            {
                Debug.LogWarning($"[ShopAudio] Missing story clip '{name}'.");
                return;
            }
            audio._storySource.clip = clip;
            audio._storySource.Play();
        }

        public static bool StoryCuePlaying => s_instance != null && s_instance._storySource.isPlaying;

        public static void StopStoryCue()
        {
            if (s_instance != null) s_instance._storySource.Stop();
        }
    }
}
