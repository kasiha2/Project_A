using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 효과음과 배경음 (2026-12-06 초안). 소리는 Tools/sfx_gen.py로 직접 합성한 wav (Resources/Sfx, Resources/Music).
/// - Sfx.Play("hit"): 이름으로 효과음. 같은 소리는 짧은 간격 안에 한 번만 (여럿을 한꺼번에 벨 때 겹쳐 터지지 않게), 음높이를 조금씩 흔든다.
/// - 배경음은 씬 이름으로 고른다 (타이틀 title, 수장전 boss, 나머지 field). 음량은 GameSettings의 음악·효과음 음량.
/// 2D 사이드뷰라 위치 없이 모두 같은 크기로 들린다. 소리 파일이 없으면 조용히 넘어간다.
/// </summary>
public static class Sfx
{
    const int Voices = 16;
    const float SameClipGap = 0.035f;

    static AudioSource[] voices;
    static int next;
    static AudioSource music;
    static string musicName;
    static readonly Dictionary<string, AudioClip> clips = new();
    static readonly Dictionary<string, float> lastPlayed = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        clips.Clear();
        lastPlayed.Clear();
        var go = new GameObject("Sfx");
        Object.DontDestroyOnLoad(go);
        // 씬 빌더가 만든 카메라에는 AudioListener가 없다: 씬이 바뀌어도 남는 이 오브젝트가 귀가 된다 (2D라 위치는 상관없음)
        if (!Object.FindAnyObjectByType<AudioListener>()) go.AddComponent<AudioListener>();
        voices = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++)
        {
            voices[i] = go.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
        }
        music = go.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        go.AddComponent<SfxVolume>();
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    /// <summary>씬 이름 → 배경음 이름.</summary>
    public static string MusicFor(string scene) => scene switch
    {
        "Title" => "title",
        "Stage2" or "Stage4" => "boss",
        _ => "field",
    };

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) PlayMusic(MusicFor(scene.name));
    }

    static AudioClip Clip(string folder, string name)
    {
        string key = folder + "/" + name;
        if (!clips.TryGetValue(key, out var c))
        {
            c = Resources.Load<AudioClip>(key);
            clips[key] = c;
        }
        return c;
    }

    /// <summary>효과음. volume은 0~1, jitter는 음높이를 흔드는 폭.</summary>
    public static void Play(string name, float volume = 1f, float pitch = 1f, float jitter = 0.06f)
    {
        if (voices == null) return;
        var c = Clip("Sfx", name);
        if (!c) return;
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(name, out float last) && now - last < SameClipGap) return;
        lastPlayed[name] = now;
        var v = voices[next];
        next = (next + 1) % voices.Length;
        v.pitch = pitch * (1f + Random.Range(-jitter, jitter));
        v.PlayOneShot(c, Mathf.Clamp01(volume) * GameSettings.SfxVolume);
    }

    public static void PlayMusic(string name)
    {
        if (!music || musicName == name) return;
        var c = Clip("Music", name);
        musicName = name;
        music.Stop();
        if (!c) return;
        music.clip = c;
        music.Play();
    }

    /// <summary>음악 음량을 설정에 맞춘다 (설정 화면에서 바로 바뀌게 매 프레임).</summary>
    class SfxVolume : MonoBehaviour
    {
        void Update()
        {
            if (music) music.volume = GameSettings.MusicVolume * 0.6f;
        }
    }
}
