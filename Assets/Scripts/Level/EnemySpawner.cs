using UnityEngine;

/// <summary>
/// 끊임없이 몰려오는 적 (메탈 슬러그식): 주인공이 [fromX, toX] 구간에 있는 동안 화면 가장자리 밖에서 적을 내보낸다.
/// 살아 있는 수는 maxAlive까지, 모두 합쳐 total까지. 다 내보내면 끝난다 (스테이지가 막히지 않게).
/// 내보낸 적은 처음부터 교전 상태(EnemyBrain.startAlerted)로 달려든다.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    public GameObject prefab;
    public float fromX, toX;
    [Tooltip("어느 쪽 화면 밖에서 나오는가 (1 오른쪽, -1 왼쪽, 0 양쪽 번갈아)")]
    public int side = 1;
    public int total = 6;
    public int maxAlive = 3;
    public float interval = 1.2f;
    [Tooltip("화면 가장자리에서 이만큼 바깥에서 나온다")]
    public float edgeOffset = 1.5f;
    [Tooltip("땅을 찾는 광선을 이 높이에서 쏜다 (천장이 있는 방 안에서 쓸 때). NaN이면 화면 위에서")]
    public float castFromY = float.NaN;

    int spawned, alive, flip = 1;
    float timer;

    public int Spawned => spawned;
    public bool Done => spawned >= total && alive == 0;

    void Update()
    {
        var p = PlayerController.Current;
        if (!p || !prefab || spawned >= total) return;
        float x = p.transform.position.x;
        if (x < fromX || x > toX) return;
        timer -= Time.deltaTime;
        if (timer > 0f || alive >= maxAlive) return;
        timer = interval;
        TrySpawn(p);
    }

    void TrySpawn(PlayerController p)
    {
        var cam = Camera.main;
        if (!cam) return;
        int dir = side != 0 ? side : (flip = -flip);
        float halfW = cam.orthographicSize * cam.aspect;
        float x = cam.transform.position.x + dir * (halfW + edgeOffset);
        // 그 자리의 땅 위에 세운다 (땅이 없으면 이번에는 건너뛴다)
        Vector2 top = new(x, float.IsNaN(castFromY) ? cam.transform.position.y + cam.orthographicSize : castFromY);
        var hit = Physics2D.Raycast(top, Vector2.down, cam.orthographicSize * 2f + 4f, Layers.GroundMask);
        if (!hit.collider || hit.collider.usedByEffector) return;
        var go = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        var box = go.GetComponent<BoxCollider2D>();
        float half = box ? box.size.y * 0.5f : 0.5f;
        go.transform.position = new Vector3(x, hit.point.y + half + 0.02f, 0f);
        spawned++;
        alive++;
        var e = go.GetComponent<Enemy>();
        if (e) e.FacingX = -dir;
        var h = go.GetComponent<EnemyHealth>();
        if (h) h.Died += () => alive--;
    }
}
