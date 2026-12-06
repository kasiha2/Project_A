using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>바꿀 수 있는 행동.</summary>
public enum GameAction
{
    MoveLeft, MoveRight, Up, Jump, Charge, Slam,
    Attack, Aim, Shield, ShieldSwitch,
    Pull, AxeDash, Recall, UseItem,
    AttackKey, ThrowKey,
}

/// <summary>
/// 키 설정: 행동마다 키보드 키 하나 또는 마우스 버튼 하나. 바꾸면 PlayerPrefs에 남는다(다음 실행에도 유지).
/// 한 키를 두 행동에 겹쳐 써도 막지 않는다 (메뉴에서 경고만, 桜井 #121).
/// 방향키 이동, 화살표 위/아래(내려찍기) 같은 보조 키는 고정으로 함께 동작한다 (PlayerInput).
/// </summary>
public static class KeyBindings
{
    /// <summary>키 하나 또는 마우스 버튼 하나 (mouse: 0 왼쪽, 1 오른쪽, 2 가운데, 3 뒤로, 4 앞으로, -1 없음).</summary>
    public struct Binding
    {
        public Key key;
        public int mouse;
        public static Binding Of(Key k) => new() { key = k, mouse = -1 };
        public static Binding Mouse(int b) => new() { key = Key.None, mouse = b };
        public bool IsMouse => mouse >= 0;
        public bool SameAs(Binding o) => IsMouse ? o.mouse == mouse : !o.IsMouse && o.key == key;
    }

    public static readonly GameAction[] All = (GameAction[])System.Enum.GetValues(typeof(GameAction));

    static readonly Dictionary<GameAction, Binding> defaults = new()
    {
        { GameAction.MoveLeft, Binding.Of(Key.A) },
        { GameAction.MoveRight, Binding.Of(Key.D) },
        { GameAction.Up, Binding.Of(Key.W) },
        { GameAction.Jump, Binding.Of(Key.Space) },
        { GameAction.Charge, Binding.Of(Key.LeftShift) },
        { GameAction.Slam, Binding.Of(Key.S) },
        { GameAction.Attack, Binding.Mouse(0) },
        { GameAction.Aim, Binding.Of(Key.LeftCtrl) },
        { GameAction.Shield, Binding.Mouse(1) },
        { GameAction.ShieldSwitch, Binding.Of(Key.R) },
        { GameAction.Pull, Binding.Of(Key.E) },
        { GameAction.AxeDash, Binding.Of(Key.Q) },
        { GameAction.Recall, Binding.Of(Key.F) },
        { GameAction.UseItem, Binding.Of(Key.G) },
        { GameAction.AttackKey, Binding.Of(Key.J) },
        { GameAction.ThrowKey, Binding.Of(Key.K) },
    };

    static readonly Dictionary<GameAction, Binding> current = new();
    static bool loaded;

    public static string Name(GameAction a) => a switch
    {
        GameAction.MoveLeft => "왼쪽으로 이동",
        GameAction.MoveRight => "오른쪽으로 이동",
        GameAction.Up => "위 (위로 던지기, 가장자리 오르기)",
        GameAction.Jump => "점프 (길게: 슈퍼 점프)",
        GameAction.Charge => "관성 돌진 (누른 채 이동)",
        GameAction.Slam => "내려찍기 (공중에서)",
        GameAction.Attack => "공격 (길게: 차지 내리찍기)",
        GameAction.Aim => "조준 (누른 채 공격: 도끼 던지기)",
        GameAction.Shield => "방패 (짧게: 패링, 길게: 가드)",
        GameAction.ShieldSwitch => "방패 등 ↔ 손",
        GameAction.Pull => "E: 박힌 도끼로 튕겨 오르기",
        GameAction.AxeDash => "Q: 박힌 도끼로 돌진",
        GameAction.Recall => "도끼 회수 / 상호작용",
        GameAction.UseItem => "정화 부적 쓰기",
        GameAction.AttackKey => "공격 (키보드 대체)",
        GameAction.ThrowKey => "도끼 던지기 (키보드 대체)",
        _ => a.ToString(),
    };

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        foreach (var a in All)
        {
            var b = defaults[a];
            string s = PlayerPrefs.GetString(PrefKey(a), "");
            if (s.StartsWith("m:") && int.TryParse(s.Substring(2), out int m)) b = Binding.Mouse(m);
            else if (s.StartsWith("k:") && System.Enum.TryParse(s.Substring(2), out Key k)) b = Binding.Of(k);
            current[a] = b;
        }
    }

    static string PrefKey(GameAction a) => "Anathema.Key." + a;

    public static Binding Get(GameAction a)
    {
        EnsureLoaded();
        return current[a];
    }

    /// <summary>키 설정이 바뀔 때마다 1씩 는다. 키 이름을 넣어 만든 글(조작 설명 등)을 다시 만들지 판단한다.</summary>
    public static int Version { get; private set; }

    public static void Set(GameAction a, Binding b)
    {
        EnsureLoaded();
        current[a] = b;
        Version++;
        PlayerPrefs.SetString(PrefKey(a), b.IsMouse ? "m:" + b.mouse : "k:" + b.key);
        PlayerPrefs.Save();
    }

    public static void ResetDefaults()
    {
        EnsureLoaded();
        foreach (var a in All)
        {
            current[a] = defaults[a];
            PlayerPrefs.DeleteKey(PrefKey(a));
        }
        Version++;
        PlayerPrefs.Save();
    }

    /// <summary>같은 키를 쓰는 다른 행동 (없으면 null).</summary>
    public static GameAction? Conflict(GameAction a)
    {
        var b = Get(a);
        foreach (var o in All)
            if (o != a && Get(o).SameAs(b)) return o;
        return null;
    }

    static ButtonControl Control(Binding b)
    {
        if (b.IsMouse)
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return null;
            return b.mouse switch
            {
                0 => m.leftButton,
                1 => m.rightButton,
                2 => m.middleButton,
                3 => m.backButton,
                4 => m.forwardButton,
                _ => null,
            };
        }
        var kb = Keyboard.current;
        if (kb == null || b.key == Key.None) return null;
        return kb[b.key];
    }

    public static bool Held(GameAction a)
    {
        var c = Control(Get(a));
        return c != null && c.isPressed;
    }

    public static bool Pressed(GameAction a)
    {
        var c = Control(Get(a));
        return c != null && c.wasPressedThisFrame;
    }

    /// <summary>화면에 보일 이름 (예: "F", "좌클릭").</summary>
    public static string Label(GameAction a) => Label(Get(a));

    public static string Label(Binding b)
    {
        if (b.IsMouse) return b.mouse switch { 0 => "좌클릭", 1 => "우클릭", 2 => "휠 클릭", 3 => "마우스 뒤로", 4 => "마우스 앞으로", _ => "마우스" };
        return b.key switch
        {
            Key.Space => "Space",
            Key.LeftShift or Key.RightShift => "Shift",
            Key.LeftCtrl or Key.RightCtrl => "Ctrl",
            Key.LeftAlt or Key.RightAlt => "Alt",
            Key.None => "없음",
            _ => b.key.ToString().Replace("Digit", ""),
        };
    }

    /// <summary>이번 프레임에 새로 눌린 키나 마우스 버튼 (키 바꾸기). Esc는 취소라서 고르지 않는다.</summary>
    public static bool TryCapture(out Binding b)
    {
        b = default;
        var kb = Keyboard.current;
        if (kb != null)
        {
            foreach (var k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame || k.keyCode == Key.Escape) continue;
                b = Binding.Of(k.keyCode);
                return true;
            }
        }
        var m = UnityEngine.InputSystem.Mouse.current;
        if (m != null)
        {
            ButtonControl[] buttons = { m.leftButton, m.rightButton, m.middleButton, m.backButton, m.forwardButton };
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null && buttons[i].wasPressedThisFrame) { b = Binding.Mouse(i); return true; }
        }
        return false;
    }
}
