using System.Collections;
using TMPro;
using UnityEngine;

public class TeleporterEnemyFSM2D : MonoBehaviour
{
    public enum State { Idle, Patrol, Chase, Attack, Search, Teleport }

    [Header("Привязки")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private TMP_Text stateText;

    [Header("Движение и сканирование 360°")]
    [SerializeField] private float moveSpeed = 2.8f;
    [SerializeField] private float scanRadius = 1f;
    [SerializeField] private float scanInterval = 0.4f;

    [Header("Погоня, атака, поиск и телепорт")]
    [SerializeField] private float chaseLoseDistance = 5f;
    [SerializeField] private float attackRange = 1.5f;
    [SerializeField] private float attackCooldown = 1.2f;
    [SerializeField] private float searchTime = 3f;
    [SerializeField] private float teleportCooldown = 4f;
    [SerializeField] private float maxTeleportDist = 4.5f;
    [SerializeField] private float minDistForTeleport = 2.5f;

    [Header("Границы арены")]
    [SerializeField] private Vector2 minBounds = new Vector2(-7.5f, -3.8f);
    [SerializeField] private Vector2 maxBounds = new Vector2(7.5f, 3.8f);

    private State state = State.Idle;
    private Transform player;
    private int pointIndex;
    private float scanTimer;
    private float attackTimer;
    private float searchTimer;
    private float tpTimer;
    private bool seesPlayer360;
    private Vector2 lastSeenPos;

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();

        SetState(patrolPoints.Length > 0 ? State.Patrol : State.Idle);
    }

    private void Update()
    {
        if (attackTimer > 0f) attackTimer -= Time.deltaTime;
        if (tpTimer > 0f) tpTimer -= Time.deltaTime;

        scanTimer -= Time.deltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = scanInterval;
            seesPlayer360 = Scan360();
        }

        switch (state)
        {
            case State.Idle:
                if (seesPlayer360) SetState(State.Chase);
                else if (patrolPoints.Length > 0) SetState(State.Patrol);
                break;

            case State.Patrol:
                if (seesPlayer360) { SetState(State.Chase); break; }
                if (patrolPoints.Length == 0) { SetState(State.Idle); break; }

                Vector2 target = patrolPoints[pointIndex].position;
                MoveTo(target, moveSpeed);
                if (Vector2.Distance(transform.position, target) < 0.35f)
                    pointIndex = (pointIndex + 1) % patrolPoints.Length;
                break;

            case State.Chase:
                if (player == null) break;
                float d = Vector2.Distance(transform.position, player.position);

                if (d <= attackRange && HasClearLine(player.position))
                {
                    SetState(State.Attack);
                    break;
                }

                if (tpTimer <= 0f && d >= minDistForTeleport && TryGetSafePoint(out Vector2 dest))
                {
                    SetState(State.Teleport);
                    StartCoroutine(DoTeleport(dest));
                    break;
                }

                bool stillTracks = seesPlayer360 || (d <= chaseLoseDistance && HasClearLine(player.position));

                if (stillTracks)
                {
                    lastSeenPos = player.position;
                    MoveTo(player.position, moveSpeed);
                }
                else
                {
                    searchTimer = searchTime;
                    SetState(State.Search);
                }
                break;

            case State.Attack:
                if (player == null) { SetState(State.Search); break; }
                if (Vector2.Distance(transform.position, player.position) > attackRange * 1.15f)
                {
                    SetState(State.Chase);
                    break;
                }
                if (attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    StartCoroutine(BlinkAttack());
                }
                break;

            case State.Search:
                if (seesPlayer360) { SetState(State.Chase); break; }
                MoveTo(lastSeenPos, moveSpeed * 0.8f);
                searchTimer -= Time.deltaTime;
                if (searchTimer <= 0f)
                    SetState(patrolPoints.Length > 0 ? State.Patrol : State.Idle);
                break;

            case State.Teleport:
                break;
        }
    }

    private void LateUpdate()
    {
        if (stateText != null)
            stateText.transform.rotation = Quaternion.identity;
    }

    private bool Scan360()
    {
        if (player == null) return false;
        if (Vector2.Distance(transform.position, player.position) > scanRadius) return false;
        return HasClearLine(player.position);
    }

    private bool HasClearLine(Vector2 worldTarget)
    {
        Vector2 from = transform.position;
        Vector2 delta = worldTarget - from;
        float dist = delta.magnitude;
        if (dist <= 0.001f) return true;

        RaycastHit2D hit = Physics2D.Raycast(from, delta.normalized, dist, obstacleMask);
        return hit.collider == null;
    }

    private bool TryGetSafePoint(out Vector2 point)
    {
        point = transform.position;
        for (int i = 0; i < 20; i++)
        {
            Vector2 rnd = Random.insideUnitCircle * maxTeleportDist;
            Vector2 candidate = (Vector2)transform.position + rnd;
            candidate.x = Mathf.Clamp(candidate.x, minBounds.x, maxBounds.x);
            candidate.y = Mathf.Clamp(candidate.y, minBounds.y, maxBounds.y);

            if (Vector2.Distance(transform.position, candidate) < 1f) continue;
            if (Physics2D.OverlapCircle(candidate, 0.55f, obstacleMask) != null) continue;

            point = candidate;
            return true;
        }
        return false;
    }

    private IEnumerator DoTeleport(Vector2 dest)
    {
        tpTimer = teleportCooldown;
        yield return new WaitForSeconds(0.25f);
        transform.position = dest;
        if (player != null) lastSeenPos = player.position;
        SetState(State.Chase);
    }

    private IEnumerator BlinkAttack()
    {
        bodyRenderer.color = Color.white;
        yield return new WaitForSeconds(0.15f);
        if (state == State.Attack) bodyRenderer.color = Color.red;
        else SetState(state);
    }

    private void MoveTo(Vector2 goal, float speed)
    {
        Vector2 dir = goal - (Vector2)transform.position;
        if (dir.sqrMagnitude < 0.001f) return;
        transform.position += (Vector3)(dir.normalized * speed * Time.deltaTime);
    }

    private void SetState(State next)
    {
        state = next;
        if (stateText != null) stateText.text = state.ToString();
        if (bodyRenderer == null) return;

        bodyRenderer.color = state switch
        {
            State.Idle => Color.gray,
            State.Patrol => Color.green,
            State.Chase => Color.yellow,
            State.Attack => Color.red,
            State.Search => new Color(1f, 0.5f, 0f),
            State.Teleport => Color.cyan,
            _ => Color.white
        };
    }
}