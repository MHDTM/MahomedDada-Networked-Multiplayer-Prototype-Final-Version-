using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyChase2D_Net : NetworkBehaviour
{
    public float speed = 2f;
    public float detectionRange = 5f;
    public Transform groundCheckPoint;
    public LayerMask groundLayer;
    public float groundCheckDistance = 0.3f;

    private Rigidbody2D rb;
    private Transform targetPlayer;
    private SpriteRenderer spriteRenderer;
    private float moveDir = 1f;
    private float turnCooldown = 0f;

    // Syncs facing direction across clients
    private NetworkVariable<bool> facingRight = new NetworkVariable<bool>(
        true,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void FixedUpdate()
    {
        if (!IsServer) return;

        if (turnCooldown > 0) turnCooldown -= Time.fixedDeltaTime;

        bool groundAhead = Physics2D.Raycast(groundCheckPoint.position, Vector2.down, groundCheckDistance, groundLayer);

        if (!groundAhead && turnCooldown <= 0f)
        {
            moveDir *= -1f;
            turnCooldown = 0.25f;
        }

        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        float shortestDistance = Mathf.Infinity;
        Transform nearest = null;

        foreach (var p in players)
        {
            float distance = Vector2.Distance(transform.position, p.transform.position);
            if (distance < shortestDistance)
            {
                shortestDistance = distance;
                nearest = p.transform;
            }
        }

        if (nearest != null && shortestDistance <= detectionRange)
        {
            targetPlayer = nearest;
            moveDir = Mathf.Sign(targetPlayer.position.x - transform.position.x);
        }

        bool shouldFaceRight = moveDir > 0;
        if (facingRight.Value != shouldFaceRight)
        {
            facingRight.Value = shouldFaceRight;
        }

        // Actual movement
        rb.velocity = new Vector2(moveDir * speed, rb.velocity.y);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!IsServer) return;

        NetworkPlayer player = collision.collider.GetComponentInParent<NetworkPlayer>();
        if (player != null)
        {
            // Get collision normal to determine direction of impact
            ContactPoint2D contact = collision.GetContact(0);
            bool playerHitFromAbove = contact.normal.y < -0.5f; // top-down collision

            Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();

            if (playerHitFromAbove)
            {
                // ✅ Player stomped the enemy
                EnemyHealth_Net enemyHealth = GetComponent<EnemyHealth_Net>();
                if (enemyHealth != null)
                {
                    enemyHealth.TakeDamageServer(enemyHealth.maxHealth); // instant kill
                }

                // Small bounce for player
                if (playerRb != null)
                {
                    playerRb.velocity = new Vector2(playerRb.velocity.x, 7f);
                }
            }
            else
            {
                // ❌ Player got hit from side or below
                player.TakeDamageServerRpc(1);
            }
        }
    }

    public override void OnNetworkSpawn()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        facingRight.OnValueChanged += (oldVal, newVal) =>
        {
            spriteRenderer.flipX = newVal; // If sprite faces left by default, this is correct
        };

        spriteRenderer.flipX = facingRight.Value;
    }
}