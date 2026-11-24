using UnityEngine;

/// <summary>
/// 방패병의 정면 방패. 바라보는 쪽(Enemy.FacingX)에서 오는 평타와 던진 도끼를 막는다 (데미지 없음, 쨍 하고 튕긴다).
/// 방패를 깨는 방법은 두 가지: 차지 공격(도끼를 강하게 내리찍어 반으로 가른다, HitInfo.splitsShield)과 Q 도끼 돌진(PlayerPlow가 부른다).
/// 갈라지면 두 조각으로 떨어지고 잠깐 휘청인다. 그 뒤로는 보통 적처럼 맞는다. 다시 나타나면 방패도 되살아난다.
/// 위에서 떨어지는 충격파(내려찍기, 착지)는 방패로 막지 못한다.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class EnemyShield : MonoBehaviour
{
    public Color shieldColor = new(0.5f, 0.46f, 0.4f);
    [Tooltip("방패 크기 (몸 앞에 세운 판)")]
    public Vector2 size = new(0.24f, 1.3f);
    [Tooltip("방패가 갈라진 뒤 휘청이는 시간")]
    public float splitStun = 0.8f;

    public bool Intact { get; private set; } = true;
    /// <summary>방패가 갈라진 순간.</summary>
    public event System.Action Split;

    Enemy self;
    SpriteRenderer plate;
    float flashTimer;

    void Awake()
    {
        self = GetComponent<Enemy>();
        plate = Effects.Quad(transform.position, size, shieldColor, 7);
        plate.name = "Shield";
        plate.transform.SetParent(transform, true);
    }

    void Start() => self.Respawned += Restore;

    void OnDestroy()
    {
        if (self) self.Respawned -= Restore;
    }

    void LateUpdate()
    {
        if (!Intact) return;
        Bounds b = self.Col.bounds;
        var tr = plate.transform;
        tr.position = new Vector3(b.center.x + self.FacingX * (b.extents.x + size.x * 0.5f), b.center.y - 0.05f, 0f);
        flashTimer -= Time.unscaledDeltaTime;
        plate.color = flashTimer > 0f ? Color.white : shieldColor;
        plate.enabled = self.Health.IsLiving;
    }

    /// <summary>
    /// 이 공격을 방패가 막는가. 방패를 가르는 공격(차지 공격, 도끼 돌진)이면 방패를 가르고 false (공격은 그대로 들어간다).
    /// </summary>
    public bool Blocks(HitInfo hit)
    {
        if (!Intact) return false;
        if (hit.splitsShield || hit.type == HitType.Pull)
        {
            SplitShield(hit.knockback.x >= 0f ? 1 : -1);
            return false;
        }
        if (hit.type == HitType.Slam || hit.type == HitType.Shockwave) return false; // 위에서 오는 충격파
        if (!FromFront(hit)) return false;
        Clang(PlateFace());
        return true;
    }

    /// <summary>앞에서 온 공격인가. 던진 도끼는 도끼 위치, 나머지는 주인공 위치로 가린다.</summary>
    bool FromFront(HitInfo hit)
    {
        float from = hit.point.x;
        var p = PlayerController.Current;
        if (hit.type != HitType.Axe && p) from = p.transform.position.x;
        float dx = from - transform.position.x;
        return Mathf.Abs(dx) < 0.05f || Mathf.Sign(dx) == self.FacingX;
    }

    Vector2 PlateFace() => (Vector2)plate.transform.position + new Vector2(self.FacingX * size.x * 0.5f, 0.2f);

    /// <summary>막았다: 쨍 하고 불꽃이 튄다 (관성 돌진을 막았을 때도 ChargeBlocker가 부른다).</summary>
    public void Clang(Vector2 point, float strength = 1f)
    {
        Effects.HitMark(point, new Vector2(self.FacingX, 0.3f), 1.5f * strength, new Color(0.75f, 0.9f, 1f, 1f));
        CameraRig.Shake(0.08f * strength, 0.08f);
        CameraRig.HitStop(0.03f * strength);
        flashTimer = 0.06f;
    }

    /// <summary>Q 도끼 돌진으로 들이받았을 때 (PlayerPlow).</summary>
    public void SplitBy(int dirX)
    {
        if (Intact) SplitShield(dirX);
    }

    /// <summary>방패가 반으로 갈라져 두 조각으로 떨어진다. 적은 잠깐 휘청인다.</summary>
    void SplitShield(int dirX)
    {
        Intact = false;
        plate.enabled = false;
        Vector2 c = plate.transform.position;
        Vector2 half = new(size.x, size.y * 0.5f);
        // 위 조각은 뒤로 튕겨 날아가고, 아래 조각은 앞으로 쓰러진다
        FxPiece.Spawn(c + Vector2.up * size.y * 0.25f, half, shieldColor, 8, -dirX * 10f).Fade(1.2f)
            .Throw(new Vector2(dirX * 3f, 7f), dirX * -420f);
        FxPiece.Spawn(c - Vector2.up * size.y * 0.25f, half, shieldColor, 8, dirX * 10f).Fade(1.2f)
            .Throw(new Vector2(-dirX * 2f, 3f), dirX * 300f);
        Effects.Flash(c, new Vector2(0.12f, size.y * 1.3f), Color.white, 0.12f);
        Effects.Debris(new Bounds(c, new Vector3(size.x, size.y, 0f)), shieldColor, 8, new Vector2(dirX * 2f, 2f), 0.8f);
        CameraRig.Shake(0.3f, 0.2f);
        CameraRig.HitStop(0.08f);
        self.Stun(splitStun);
        Split?.Invoke();
    }

    void Restore()
    {
        Intact = true;
        plate.enabled = true;
    }
}
