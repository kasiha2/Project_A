using UnityEngine;

/// <summary>
/// 설정 (PlayerPrefs에 저장, 다음 실행에도 남는다): 화면 모드, 해상도, 수직 동기화, 음량(전체·음악·효과음), 화면 흔들림, 구간 안내.
/// 게임을 켤 때 한 번 적용하고, 설정 화면(SettingsMenu)에서 바꿀 때마다 저장·적용한다.
/// 음악·효과음 음량은 소리가 들어오면 SoundBus 같은 쪽이 읽는다 (지금은 전체 음량만 AudioListener에 건다).
/// </summary>
public static class GameSettings
{
    const string Prefix = "settings.";

    public static bool Fullscreen { get; private set; } = true;
    /// <summary>Resolutions 안의 번호 (-1이면 지금 해상도 그대로).</summary>
    public static int ResolutionIndex { get; private set; } = -1;
    public static bool VSync { get; private set; } = true;
    /// <summary>0~1</summary>
    public static float MasterVolume { get; private set; } = 0.8f;
    public static float MusicVolume { get; private set; } = 0.8f;
    public static float SfxVolume { get; private set; } = 0.8f;
    /// <summary>화면 흔들림 배율 0~1.5 (0이면 흔들리지 않는다, 멀미 대책)</summary>
    public static float ShakeScale { get; private set; } = 1f;
    /// <summary>왼쪽 위 구간 안내를 보여 줄지</summary>
    public static bool ShowGuide { get; private set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Load();
        Apply();
    }

    public static void Load()
    {
        Fullscreen = PlayerPrefs.GetInt(Prefix + "fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        // 번호가 아니라 크기로 저장한다: 해상도 목록은 모니터·드라이버마다 달라 번호가 다른 크기를 가리킬 수 있다
        ResolutionIndex = FindResolution(PlayerPrefs.GetString(Prefix + "resolution.size", ""));
        VSync = PlayerPrefs.GetInt(Prefix + "vsync", 1) == 1;
        MasterVolume = PlayerPrefs.GetFloat(Prefix + "master", 0.8f);
        MusicVolume = PlayerPrefs.GetFloat(Prefix + "music", 0.8f);
        SfxVolume = PlayerPrefs.GetFloat(Prefix + "sfx", 0.8f);
        ShakeScale = PlayerPrefs.GetFloat(Prefix + "shake", 1f);
        ShowGuide = PlayerPrefs.GetInt(Prefix + "guide", 1) == 1;
    }

    static void Save()
    {
        PlayerPrefs.SetInt(Prefix + "fullscreen", Fullscreen ? 1 : 0);
        PlayerPrefs.SetString(Prefix + "resolution.size", ResolutionIndex >= 0 && ResolutionIndex < Resolutions.Length
            ? Resolutions[ResolutionIndex].width + "x" + Resolutions[ResolutionIndex].height : "");
        PlayerPrefs.SetInt(Prefix + "vsync", VSync ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "master", MasterVolume);
        PlayerPrefs.SetFloat(Prefix + "music", MusicVolume);
        PlayerPrefs.SetFloat(Prefix + "sfx", SfxVolume);
        PlayerPrefs.SetFloat(Prefix + "shake", ShakeScale);
        PlayerPrefs.SetInt(Prefix + "guide", ShowGuide ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void Apply()
    {
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        AudioListener.volume = MasterVolume;
#if !UNITY_EDITOR
        var list = Resolutions;
        if (ResolutionIndex >= 0 && ResolutionIndex < list.Length)
        {
            var r = list[ResolutionIndex];
            Screen.SetResolution(r.width, r.height, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
        else Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
    }

    // ── 바꾸기 (저장하고 바로 적용) ──
    public static void SetFullscreen(bool v) { Fullscreen = v; Save(); Apply(); }
    public static void SetResolution(int i) { ResolutionIndex = i; Save(); Apply(); }
    public static void SetVSync(bool v) { VSync = v; Save(); Apply(); }
    public static void SetMaster(float v) { MasterVolume = Mathf.Clamp01(v); Save(); Apply(); }
    public static void SetMusic(float v) { MusicVolume = Mathf.Clamp01(v); Save(); }
    public static void SetSfx(float v) { SfxVolume = Mathf.Clamp01(v); Save(); }
    public static void SetShake(float v) { ShakeScale = Mathf.Clamp(v, 0f, 1.5f); Save(); }
    public static void SetGuide(bool v) { ShowGuide = v; Save(); }

    /// <summary>모든 설정을 기본값으로 (키 설정은 따로).</summary>
    public static void ResetDefaults()
    {
        Fullscreen = true;
        ResolutionIndex = -1;
        VSync = true;
        MasterVolume = MusicVolume = SfxVolume = 0.8f;
        ShakeScale = 1f;
        ShowGuide = true;
        Save();
        Apply();
    }

    static Resolution[] resolutions;
    /// <summary>
    /// 고를 수 있는 해상도: 같은 크기가 주사율마다 여러 번 들어 있어 바꿔도 그대로인 것처럼 보이므로 크기별로 하나씩만 (작은 것부터).
    /// </summary>
    public static Resolution[] Resolutions
    {
        get
        {
            if (resolutions != null) return resolutions;
            var seen = new System.Collections.Generic.HashSet<(int, int)>();
            var list = new System.Collections.Generic.List<Resolution>();
            foreach (var r in Screen.resolutions)
                if (seen.Add((r.width, r.height))) list.Add(r);
            list.Sort((a, b) => a.width != b.width ? a.width.CompareTo(b.width) : a.height.CompareTo(b.height));
            return resolutions = list.ToArray();
        }
    }

    /// <summary>"1920x1080" 같은 저장값 → Resolutions 안의 번호 (없으면 -1 = 지금 해상도 그대로).</summary>
    static int FindResolution(string size)
    {
        var parts = size.Split('x');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int w) || !int.TryParse(parts[1], out int h)) return -1;
        var list = Resolutions;
        for (int i = 0; i < list.Length; i++)
            if (list[i].width == w && list[i].height == h) return i;
        return -1;
    }

    /// <summary>해상도 이름 (설정 화면).</summary>
    public static string ResolutionLabel(int i)
    {
        var list = Resolutions;
        if (i < 0 || i >= list.Length) return Screen.width + " x " + Screen.height;
        return list[i].width + " x " + list[i].height;
    }
}
