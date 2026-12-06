using UnityEngine;

/// <summary>
/// 적의 투사체 (방패 시험용). 물리 없이 직선으로 날아간다.
/// - 주인공에게 닿으면 PlayerShield.ReceiveAttack (가드: 소멸, 패링: Reflect로 되돌아감).
/// - 되돌려진 투사체는 쏜 쪽으로 날아가 적을 맞힌다.
/// - 지형에 닿으면 부서진다.
/// </summary>
public class Projectile : MonoBehaviour
{
    public float radius = 0.18f;
    public float life = 5f;

    Vector2 velocity;
    Enemy shooter;
    int reflectedDamage;
    DebuffDef payload;
    bool reflected, broken, pointed, art;
    SpriteRenderer sr;
    Color debrisColor;

    /// <param name="artName">소품 그림 이름 (arrow, harpoon, poison_vial, smoke_bomb, coin). 비우면 예전 색 사각형(마법 구체 등).</param>
    public static Projectile Fire(Vector2 origin, Vector2 velocity, Enemy shooter, int reflectedDamage, DebuffDef payload = null, Color? color = null, string artName = null)
    {
        Color c = color ?? new Color(0.95f, 0.45f, 0.95f);
        if (string.IsNullOrEmpty(artName)) artName = "fx_rune"; // 마법 구체: 도는 봉인 문양 (21)
        var sr = PropArt.Spawn(artName, origin, new Vector2(0.36f, 0.36f), c, 11);
        sr.name = "Projectile";
        var p = sr.gameObject.AddComponent<Projectile>();
        p.sr = sr;
        p.debrisColor = c;
        p.art = PropArt.Get(artName);
        if (p.art) sr.color = artName.StartsWith("fx_rune") ? Color.Lerp(Color.white, c, 0.7f) : Color.Lerp(Color.white, c, 0.35f); // 디버프가 실린 화살·약병은 그 색으로 물든다
        // 어두운 배경에서도 보이게 밝은 테두리 (2026-12-01 피드백: 화살이 묻힌다)
        if (p.art) PropArt.Outline(sr, new Color(Mathf.Lerp(c.r, 1f, 0.55f), Mathf.Lerp(c.g, 1f, 0.55f), Mathf.Lerp(c.b, 1f, 0.55f), 0.95f));
        // 화살과 작살은 날아가는 쪽을 향하고, 나머지(약병, 연막탄, 동전, 마법 구체)는 돌며 날아간다
        p.pointed = p.art && artName is "arrow" or "harpoon";
        if (p.pointed) sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        p.velocity = velocity;
        p.shooter = shooter;
        p.reflectedDamage = reflectedDamage;
        p.payload = payload;
        return p;
    }

    public bool Reflected => reflected;

    void Update()
    {
        float dt = Time.deltaTime;
        life -= dt;
        if (life <= 0f) { Destroy(gameObject); return; }

        Vector2 pos = transform.position;
        Vector2 step = velocity * dt;

        // 지형 (한쪽 방향 발판은 통과)
        int n = Phys.CircleCast(pos, radius, step.normalized, step.magnitude, Layers.GroundMask);
        for (int i = 0; i < n; i++)
        {
            var h = Phys.Hits[i];
            if (h.collider.usedByEffector) continue;
            transform.position = h.centroid;
            Break();
            return;
        }
        pos += step;
        transform.position = pos;
        if (pointed) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        else transform.Rotate(0f, 0f, (art ? 540f : 720f) * dt);

        if (!reflected)
        {
            if (Phys.OverlapCircle(pos, radius, Layers.PlayerMask) > 0 && Phys.Overlaps[0].TryGetComponent(out PlayerController player))
                player.Shield.ReceiveAttack(new EnemyAttack { origin = pos, projectile = true, source = shooter, proj = this, payload = payload });
        }
        else
        {
            int m = Phys.OverlapCircle(pos, radius + 0.1f, Layers.EnemyMask);
            for (int i = 0; i < m; i++)
            {
                if (!Phys.Overlaps[i].TryGetComponent(out Enemy e) || !e.Alive) continue;
                e.TakeHit(new HitInfo
                {
                    damage = reflectedDamage,
                    knockback = new Vector2(Mathf.Sign(velocity.x) * 6f, 3f),
                    type = HitType.Axe,
                    point = pos,
                });
                CameraRig.HitStop(0.05f);
                Break();
                return;
            }
        }
    }

    /// <summary>패링: 쏜 적 쪽으로 더 빠르게 되돌아간다 (쏜 적이 없으면 반대 방향).</summary>
    public void Reflect(Enemy toward)
    {
        if (reflected || broken) return;
        reflected = true;
        float speed = velocity.magnitude * 1.6f;
        Vector2 dir = toward && toward.Alive
            ? ((Vector2)toward.Col.bounds.center - (Vector2)transform.position).normalized
            : -velocity.normalized;
        velocity = dir * speed;
        life = 3f;
        sr.color = new Color(1f, 0.95f, 0.6f);
        debrisColor = sr.color;
    }

    /// <summary>가드에 막히거나 벽에 부딪혀 사라진다.</summary>
    public void Break()
    {
        if (broken) return;
        broken = true;
        Effects.Debris(new Bounds(transform.position, Vector3.one * 0.3f), debrisColor, 6, Vector2.zero, 0.6f);
        Destroy(gameObject);
    }
}
