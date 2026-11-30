using System.Collections;
using TMPro;
using UnityEngine;

public class NormalEnemyFSM2D : MonoBehaviour
{
    public enum State { Idle, Patrol, Chase, Attack, Search }

    [Header("Привязки")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private TMP_Text stateText;

    [Header("Настройки")]
    [SerializeField] private float patrolSpeed = 2.2f;
    [SerializeField] private float chaseSpeed = 4f;
    [SerializeField] private float viewRadius = 5f;
    [SerializeField] private float viewAngle = 180f;
    [SerializeField] private float attackRange = 1.5f;
    [SerializeField] private float attackCooldown = 1.2f;
    [SerializeField] private float searchTime = 3f;
    [SerializeField] private float wallCheckDistance = 0.55f;

    private State state = State.Idle;
    private Transform player;
    private int pointIndex;
    private float timer;
    private float attackTimer;
    private Vector2 lastSeenPos;
    private bool wentToLastSeen;

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();

        timer = 1f;
        SetState(State.Idle);
    }

    private void Update()
    {
        if (attackTimer > 0f) attackTimer -= Time.deltaTime;

        switch (state)
        {
            case State.Idle:
                if (CanSeePlayer()) { SetState(State.Chase); break; }
                timer -= Time.deltaTime;
                if (timer <= 0f && patrolPoints.Length > 0) SetState(State.Patrol);
                break;

            case State.Patrol:
                if (CanSeePlayer()) { SetState(State.Chase); break; }
                if (patrolPoints.Length == 0) { SetState(State.Idle); break; }

                Vector2 target = patrolPoints[pointIndex].position;
                Move8Dir(target, patrolSpeed);

                if (Vector2.Distance(transform.position, target) < 0.35f)
                {
                    pointIndex = (pointIndex + 1) % patrolPoints.Length;
                    timer = 1f;
                    SetState(State.Idle);
                }
                break;

            case State.Chase:
                if (player == null) break;
                if (!CanSeePlayer())
                {
                    lastSeenPos = player.position;
                    wentToLastSeen = false;
                    timer = searchTime;
                    SetState(State.Search);
                    break;
                }

                lastSeenPos = player.position;
                if (Vector2.Distance(transform.position, player.position) <= attackRange)
                {
                    SetState(State.Attack);
                    break;
                }

                Move8Dir(player.position, chaseSpeed);
                break;

            case State.Attack:
                if (player == null) { SetState(State.Search); break; }
                if (!CanSeePlayer())
                {
                    lastSeenPos = player.position;
                    wentToLastSeen = false;
                    timer = searchTime;
                    SetState(State.Search);
                    break;
                }

                // Небольшой зазор (1.35x), чтобы не дёргался на границе Attack и Chase
                if (Vector2.Distance(transform.position, player.position) > attackRange * 1.35f)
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
                if (CanSeePlayer()) { SetState(State.Chase); break; }

                if (!wentToLastSeen)
                {
                    Move8Dir(lastSeenPos, patrolSpeed);
                    if (Vector2.Distance(transform.position, lastSeenPos) < 0.4f)
                        wentToLastSeen = true;
                }

                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    SetState(patrolPoints.Length > 0 ? State.Patrol : State.Idle);
                }
                break;
        }
    }

    private void LateUpdate()
    {
        if (stateText != null)
            stateText.transform.rotation = Quaternion.identity;
    }

    private void Move8Dir(Vector2 goal, float speed)
    {
        Vector2 dir = goal - (Vector2)transform.position;
        if (dir.magnitude < 0.25f) return;

        float angle = Vector2.SignedAngle(Vector2.up, dir);
        float snapped = Mathf.Round(angle / 45f) * 45f;
        Vector2 dir8 = (Quaternion.Euler(0f, 0f, snapped) * Vector2.up).normalized;

        transform.up = dir8;

        // Без Rigidbody2D проверяем стену впереди, чтобы не заходить в препятствие
        float step = speed * Time.deltaTime;
        RaycastHit2D wallHit = Physics2D.Raycast(transform.position, dir8, wallCheckDistance + step, obstacleMask);
        if (wallHit.collider == null)
        {
            transform.position += (Vector3)(dir8 * step);
        }
    }

    private bool CanSeePlayer()
    {
        if (player == null) return false;

        Vector2 from = transform.position;
        Vector2 to = player.position;
        Vector2 delta = to - from;
        float dist = delta.magnitude;

        if (dist > viewRadius) return false;

        float angle = Vector2.Angle(transform.up, delta.normalized);
        if (angle > viewAngle * 0.5f) return false;

        RaycastHit2D hit = Physics2D.Raycast(from, delta.normalized, dist, obstacleMask);
        if (hit.collider != null) return false;

        return true;
    }

    private IEnumerator BlinkAttack()
    {
        bodyRenderer.color = Color.white;
        yield return new WaitForSeconds(0.15f);
        if (state == State.Attack) bodyRenderer.color = Color.red;
        else SetState(state);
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
            _ => Color.white
        };
    }
}