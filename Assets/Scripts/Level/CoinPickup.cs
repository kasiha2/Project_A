using UnityEngine;

/// <summary>
/// 적이 쓰러지며 떨어뜨린 금화. 튀어 올랐다가 땅에 떨어지고, 주인공이 가까이 오면 끌려와 주워진다.
/// 등급이 높을수록, 압사로 잡을수록 많이 떨어뜨린다 (수치 초안). 물리 엔진을 쓰지 않고 스스로 움직인다.
/// </summary>
public class CoinPickup : MonoBehaviour
{
    public static Color CoinColor = new(1f, 0.82f, 0.25f);
    const float Gravity = 30f, MagnetRange = 3f, MagnetDelay = 0.35f, PickRange = 0.6f, Life = 20f;

    Vector2 velocity;
    float age, spin;
    bool resting, art;

    /// <summary>금화가 도는 것처럼 가로로 줄었다 늘었다 한다 (바닥에 놓이면 천천히, 반짝이듯).</summary>
    void LateUpdate()
    {
        if (!art) return;
        spin += Time.deltaTime * (resting ? 3f : 12f);
        float sx = Mathf.Abs(Mathf.Cos(spin));
        sx = Mathf.Round(Mathf.Max(0.2f, sx) * 5f) / 5f; // 픽셀 그림이라 몇 단계로만
        transform.localScale = new Vector3(sx, 1f, 1f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        EnemyHealth.AnyDied -= OnEnemyDied;
        EnemyHealth.AnyDied += OnEnemyDied;
    }

    /// <summary>등급별 금화 (잡몹 1, 베테랑 2, 엘리트 3, 네임드 10), 압사면 +1.</summary>
    static void OnEnemyDied(Enemy e, bool crushed)
    {
        if (!e || StageFlow.Instance == null) return; // 시험 필드에서는 떨어뜨리지 않는다
        int n = e.Grade switch { EnemyGrade.Grunt => 1, EnemyGrade.Veteran => 2, EnemyGrade.Elite => 3, _ => 10 };
        if (crushed) n++;
        Drop(e.Col ? (Vector2)e.Col.bounds.center : (Vector2)e.transform.position, n);
    }

    public static void Drop(Vector2 at, int count)
    {
        for (int i = 0; i < count; i++)
        {
            // 금화 그림 (17). 그림이 없을 때만 예전 마름모 (사슬 관절과 헷갈리지 않게 그림을 먼저 쓴다)
            var sr = PropArt.Spawn("coin", at, new Vector2(0.22f, 0.22f), CoinColor, 12);
            sr.name = "Coin";
            bool art = PropArt.Get("coin");
            if (!art) sr.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            var c = sr.gameObject.AddComponent<CoinPickup>();
            c.art = art;
            c.spin = Random.Range(0f, 6.28f);
            c.velocity = new Vector2(Random.Range(-3f, 3f), Random.Range(5f, 9f));
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age > Life) { Destroy(gameObject); return; }
        var p = PlayerController.Current;
        Vector2 pos = transform.position;
        if (p && age > MagnetDelay)
        {
            Vector2 target = p.Col.bounds.center;
            Vector2 to = target - pos;
            if (to.magnitude < PickRange)
            {
                PlayerProgress.AddCoins(1);
                Sfx.Play("coin", 0.5f, 1f, 0.1f);
                Destroy(gameObject);
                return;
            }
            if (to.magnitude < MagnetRange)
            {
                transform.position = Vector2.MoveTowards(pos, target, (8f + age * 10f) * dt);
                return;
            }
        }
        if (resting) return;
        velocity.y -= Gravity * dt;
        Vector2 step = velocity * dt;
        var hit = Physics2D.Raycast(pos, step.normalized, step.magnitude + 0.11f, Layers.GroundMask);
        if (hit.collider && !hit.collider.isTrigger && velocity.y < 0f)
        {
            transform.position = hit.point + Vector2.up * (art ? 0.16f : 0.11f); // 그림은 가운데 피벗, 높이 10px
            resting = true;
            return;
        }
        transform.position = pos + step;
    }
}
