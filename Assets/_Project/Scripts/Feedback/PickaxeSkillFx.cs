using UnityEngine;

// 타격 시에는 미리 만든 선을 순환 재사용하고, 수명은 광석 시뮬레이션에서 한꺼번에 갱신한다.
public sealed class PickaxeSkillFx : MonoBehaviour
{
    private const float Lifetime = 0.22f;
    private const int Capacity = 64;

    [Header("연쇄 스킬 선 재질")]
    [SerializeField] private Material _material;

    private readonly LineRenderer[] _lines = new LineRenderer[Capacity];
    private readonly float[] _remaining = new float[Capacity];
    private int _next;

    public void Initialize()
    {
        if (_lines[0] != null || _material == null)
        {
            return;
        }

        for (int i = 0; i < Capacity; i++)
        {
            var line = new GameObject("SkillLine").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.enabled = false;
            line.useWorldSpace = true;
            line.sharedMaterial = _material;
            line.sortingOrder = 12;
            _lines[i] = line;
        }
    }

    public void Show(PickaxeSkill skill, Vector2 from, Vector2 to, float radius)
    {
        if (_lines[0] == null)
        {
            return;
        }

        switch (skill)
        {
            case PickaxeSkill.Lightning:
                LineRenderer bolt = Take(Color.cyan, radius * 0.09f, 7);
                Vector2 offset = Vector2.Perpendicular(to - from) * 0.12f;
                for (int i = 0; i <= 6; i++)
                {
                    Vector2 point = Vector2.Lerp(from, to, i / 6f);
                    bolt.SetPosition(i, i == 0 || i == 6 ? point : point + (i % 2 == 0 ? offset : -offset));
                }
                break;
            case PickaxeSkill.Beam:
                Segment(from, to, new Color(1f, 0.18f, 0.45f), radius * 2f);
                Segment(from, to, Color.white, radius * 0.35f);
                break;
            case PickaxeSkill.Rockfall:
                Color orange = new Color(1f, 0.39f, 0.08f);
                Segment(from + Vector2.up * radius * 2f, from, orange, radius * 0.24f);
                Ring(from, radius, orange, skill);
                break;
            case PickaxeSkill.Vortex:
                Ring(from, radius, new Color(0.83f, 0.42f, 1f), skill);
                break;
            case PickaxeSkill.Shatter:
                Ring(from, radius, new Color(0.38f, 1f, 0.52f), skill);
                break;
            case PickaxeSkill.Strike:
                Ring(from, radius, new Color(1f, 0.83f, 0.15f), skill);
                break;
        }
    }

    private void Ring(Vector2 center, float radius, Color color, PickaxeSkill skill)
    {
        const int steps = 32;
        LineRenderer line = Take(color, radius * 0.065f, steps + 1);
        for (int i = 0; i <= steps; i++)
        {
            float t = (float)i / steps;
            float angle = t * Mathf.PI * (skill == PickaxeSkill.Vortex ? 5f : 2f);
            float scale = 1f;
            if (skill == PickaxeSkill.Vortex)
            {
                scale = t;
            }
            else if (skill == PickaxeSkill.Shatter && i % 2 == 1)
            {
                scale = 0.46f;
            }
            else if (skill == PickaxeSkill.Strike && i % 8 == 4)
            {
                scale = 0.62f;
            }
            line.SetPosition(i, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * scale));
        }
    }

    private void Segment(Vector2 from, Vector2 to, Color color, float width)
    {
        LineRenderer line = Take(color, width, 2);
        line.SetPosition(0, from);
        line.SetPosition(1, to);
    }

    private LineRenderer Take(Color color, float width, int points)
    {
        LineRenderer line = _lines[_next];
        _remaining[_next] = Lifetime;
        _next = (_next + 1) % Capacity;
        line.positionCount = points;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = color;
        line.enabled = true;
        return line;
    }

    public void Tick(float deltaTime)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_remaining[i] <= 0f)
            {
                continue;
            }
            _remaining[i] -= deltaTime;
            LineRenderer line = _lines[i];
            Color color = line.startColor;
            color.a = Mathf.Clamp01(_remaining[i] / Lifetime);
            line.startColor = line.endColor = color;
            line.enabled = _remaining[i] > 0f;
        }
    }

    public void Clear()
    {
        Tick(Lifetime);
    }
}
