using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 현상금 표식 (머리 위): 붉은 현상금 표식이 뜬다. 화면 끝에서 잡몹이 추가로 스폰되어 달려들고, 원거리 적의 공격이 빨라진다.
/// 해제: 패링 충격파로 표식을 날려 버린다.
/// </summary>
[CreateAssetMenu(menuName = "Anathema/Debuff/Bounty", fileName = "Bounty")]
public class BountyDef : DebuffDef
{
    [Tooltip("추가로 스폰할 잡몹 (다시 나타나지 않는 적)")]
    public GameObject gruntPrefab;
    public float spawnInterval = 2.2f;
    [Tooltip("표식 하나로 동시에 살아 있을 수 있는 추가 잡몹 수")]
    public int maxAlive = 4;
    [Tooltip("원거리 적 공격 속도 배율")]
    public float rangedTempo = 1.7f;
    public Color markColor = new(0.95f, 0.15f, 0.12f);

    void Reset()
    {
        displayName = "현상금 표식";
        part = BodyPart.Head;
    }

    public override Debuff Create() => new BountyDebuff(this);
}

public class BountyDebuff : Debuff
{
    readonly BountyDef def;
    readonly List<GameObject> spawned = new();
    SpriteRenderer mark;
    float timer;
    int side = 1;

    public BountyDebuff(BountyDef def) => this.def = def;

    public int SpawnedAlive
    {
        get
        {
            spawned.RemoveAll(g => !g);
            return spawned.Count;
        }
    }

    public override void OnApply(DebuffContext ctx)
    {
        mark = Effects.Quad(Vector2.zero, new Vector2(0.42f, 0.42f), def.markColor, 12);
        mark.name = "BountyMark";
        mark.transform.SetParent(P.transform, false);
        mark.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        if (PropArt.Apply(mark, "fx_bounty")) mark.transform.localRotation = Quaternion.identity; // 현상금 밀랍 봉인 그림 (21)
        EnemyAttacker.RangedTempo = def.rangedTempo;
        timer = 0.6f;
        WorldText.Say("현상금이다!", (Vector2)P.transform.position + new Vector2(0f, 2.8f), def.markColor, 1.2f);
    }

    public override void OnRemove()
    {
        EnemyAttacker.RangedTempo = 1f;
        if (mark)
        {
            // 패링 충격파에 표식이 튕겨 날아간다
            FxPiece.Spawn(mark.transform.position, new Vector2(0.42f, 0.42f), def.markColor, 12, 45f).Fade(0.8f).Throw(new Vector2(Random.Range(-3f, 3f), 9f), 900f);
            Object.Destroy(mark.gameObject);
        }
    }

    public override void OnParryShockwave() => Release();

    public override void Tick(float dt)
    {
        if (mark) mark.transform.localPosition = new Vector3(0f, 2.35f + 0.08f * Mathf.Sin(Time.time * 4f), 0f);
        timer -= dt;
        if (timer > 0f) return;
        timer = def.spawnInterval;
        if (def.gruntPrefab && SpawnedAlive < def.maxAlive) Spawn();
    }

    /// <summary>
    /// 잡몹 하나. 스테이지가 정한 잡몹(StageFlow.bountyGrunt, 왕국은 기사)이 있으면 그 데이터로 바꿔 끼운다:
    /// 꺼진 그릇 아래에 만들어 Awake 전에 데이터를 바꾼 뒤 꺼낸다 (컴포넌트들이 Awake에서 데이터를 읽는다).
    /// </summary>
    GameObject SpawnGrunt(Vector2 at)
    {
        var data = StageFlow.Instance ? StageFlow.Instance.bountyGrunt : null;
        if (!data) return Object.Instantiate(def.gruntPrefab, at, Quaternion.identity);
        var holder = new GameObject("BountySpawn");
        holder.SetActive(false);
        var go = Object.Instantiate(def.gruntPrefab, at, Quaternion.identity, holder.transform);
        go.name = data.name;
        if (go.TryGetComponent(out Enemy e)) e.data = data;
        go.transform.SetParent(null, true);
        Object.Destroy(holder);
        return go;
    }

    /// <summary>화면 끝(번갈아 양쪽)의 땅 위에 잡몹을 스폰한다.</summary>
    void Spawn()
    {
        var cam = Camera.main;
        if (!cam) return;
        float halfW = cam.orthographicSize * cam.aspect;
        for (int tries = 0; tries < 2; tries++, side = -side)
        {
            float x = cam.transform.position.x + side * (halfW - 0.8f);
            var hit = Physics2D.Raycast(new Vector2(x, cam.transform.position.y + cam.orthographicSize), Vector2.down, cam.orthographicSize * 2f, P.groundMask);
            if (!hit.collider || hit.collider.usedByEffector) continue;
            var go = SpawnGrunt(hit.point + Vector2.up * 0.6f);
            spawned.Add(go);
            Effects.Flash(hit.point + Vector2.up * 0.6f, new Vector2(0.8f, 1.4f), def.markColor, 0.15f);
            side = -side;
            return;
        }
    }
}
