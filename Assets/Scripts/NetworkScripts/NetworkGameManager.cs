using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;

public class NetworkGameManager : NetworkBehaviour
{
    public static NetworkGameManager Instance;

    [Header("References")]
    public GameObject projectilePrefab;
    public Transform[] spawnPoints; // assign in inspector: spawn point 0 -> player slot 1, spawn point 1 -> slot 2
    public AudioClip enemyDeathClip, throwClip;

    [Header("Gameplay")]
    public int respawnDelay = 5;

    [Header("Audio Clips")]
    public AudioSource sfxSource;
    public AudioClip jumpClip;
    public AudioClip collectClip;

    private HashSet<ulong> deadPlayers = new HashSet<ulong>();
    private string currentSceneName;

    // Server-only connected clients order = slot assignment
    private List<ulong> connectedClients = new List<ulong>();

    private void Start()
    {
        if (NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.OnLoadComplete += OnSceneLoadComplete;
        }
    }

    private void OnSceneLoadComplete(ulong clientId, string sceneName, LoadSceneMode loadMode)
    {
        if (IsServer)
            AssignSpawnPositions();
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    // Assign a slot to the client and teleport to spawn
    public void AssignSlotToClient(ulong clientId)
    {
        if (!IsServer) return;

        if (!connectedClients.Contains(clientId))
            connectedClients.Add(clientId);

        int slot = connectedClients.IndexOf(clientId) + 1; // 1-based

        if (NetworkManager.Singleton.ConnectedClients.ContainsKey(clientId))
        {
            var client = NetworkManager.Singleton.ConnectedClients[clientId];
            if (client.PlayerObject != null)
            {
                var player = client.PlayerObject.GetComponent<NetworkPlayer>();
                if (player != null)
                {
                    // PlayerID is already handled in NetworkPlayer as a property
                    // Teleport player to spawn point
                    if (slot - 1 < spawnPoints.Length)
                    {
                        Vector3 spawnPos = spawnPoints[slot - 1].position;
                        spawnPos.z = 0;
                        client.PlayerObject.transform.SetPositionAndRotation(spawnPos, Quaternion.identity);

                        // Force network sync
                        var netTransform = client.PlayerObject.GetComponent<Unity.Netcode.Components.NetworkTransform>();
                        if (netTransform != null)
                        {
                            netTransform.Teleport(spawnPos, Quaternion.identity, Vector3.one);
                        }
                    }
                }
            }
        }
    }

    // Spawn projectile server-side
    public void SpawnProjectileServer(Vector3 spawnPos, Vector2 dir)
    {
        if (!IsServer) return;

        GameObject projectile = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        projectile.GetComponent<NetworkObject>().Spawn(true);

        var proj = projectile.GetComponent<NetworkProjectile>();
        if (proj != null) proj.SetDirectionServer(dir);
    }

    // Handle player death
    public void HandlePlayerDied(ulong clientId)
    {
        if (!IsServer) return;

        if (!NetworkManager.Singleton.ConnectedClients.ContainsKey(clientId))
            return;

        var client = NetworkManager.Singleton.ConnectedClients[clientId];
        if (client.PlayerObject == null) return;

        var player = client.PlayerObject.GetComponent<NetworkPlayer>();
        if (player == null) return;

        // Disable player
        player.gameObject.SetActive(false);
        deadPlayers.Add(clientId);

        // 🧩 Check if all connected players are dead
        if (AllPlayersDead())
        {
            Debug.Log("💀 All players dead — triggering Game Over...");
            StartCoroutine(GameOverCoroutine());
            return;
        }

        // Start respawn coroutine
        var rpcParams = new ClientRpcParams { Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } } };
        player.ShowRespawnTimerClientRpc(5f, rpcParams);
        StartCoroutine(RespawnCoroutine(player));
    }

    public void AssignSpawnPositions()
    {
        if (!IsServer) return;

        var spawnPoints = GameObject.FindGameObjectsWithTag("SpawnPoint");
        if (spawnPoints.Length == 0) return;

        var players = NetworkManager.Singleton.ConnectedClientsList;
        for (int i = 0; i < players.Count; i++)
        {
            var playerObject = players[i].PlayerObject;
            if (playerObject != null)
            {
                int spawnIndex = i % spawnPoints.Length;
                Vector3 spawnPos = spawnPoints[spawnIndex].transform.position;
                spawnPos.z = 0;
                playerObject.transform.position = spawnPos;
            }
        }
    }

    private bool AllPlayersDead()
    {
        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject != null && client.PlayerObject.gameObject.activeSelf)
            {
                // Found someone still alive
                return false;
            }
        }
        return true;
    }

    [ClientRpc]
    private void DisableAllPlayersClientRpc()
    {
        foreach (var player in GameObject.FindGameObjectsWithTag("Player"))
        {
            player.SetActive(false);
        }
    }


    private IEnumerator GameOverCoroutine()
    {
        yield return new WaitForSeconds(1f);

        // Disable all players to prevent falling
        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.PlayerObject != null)
                client.PlayerObject.gameObject.SetActive(false);
        }

        DisableAllPlayersClientRpc();

        // Ensure everyone transitions together
        if (NetworkManager.Singleton.SceneManager != null)
        {
            NetworkManager.Singleton.SceneManager.LoadScene("Game Over", UnityEngine.SceneManagement.LoadSceneMode.Single);
        }
    }

    private IEnumerator RespawnCoroutine(NetworkPlayer player)
    {
        int countdown = respawnDelay;
        var ui = FindObjectOfType<GameUIManager>();

        // Show countdown UI if exists
        if (ui != null)
            ui.StartRespawnCountdown(player.PlayerID, countdown);

        while (countdown > 0)
        {
            yield return new WaitForSeconds(1f);
            countdown--;

            if (ui != null)
                ui.UpdateRespawnCountdown(player.PlayerID, countdown);
        }

        foreach (var renderer in player.GetComponentsInChildren<SpriteRenderer>())
        {
            renderer.enabled = false;
        }

        // Teleport to spawn
        int slot = player.PlayerID;
        Transform spawnPoint = (slot - 1 >= 0 && slot - 1 < spawnPoints.Length) ? spawnPoints[slot - 1] : null;
        Vector3 respawnPos = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        respawnPos.z = 0;
        player.transform.position = respawnPos;

        // Reset velocity
        var rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
            rb.velocity = Vector2.zero;

        // Restore health
        player.Health.Value = player.maxHealth;

        // Hide countdown UI
        if (ui != null)
            ui.EndRespawnCountdown(player.PlayerID);

        // Force network sync
        var netTransform = player.GetComponent<Unity.Netcode.Components.NetworkTransform>();
        if (netTransform != null)
            netTransform.Teleport(respawnPos, Quaternion.identity, Vector3.one);

        // Re-enable player
        player.gameObject.SetActive(true);

        foreach (var renderer in player.GetComponentsInChildren<SpriteRenderer>())
        {
            renderer.enabled = true;
        }

    }

    // Client RPC to play jump sound
    [ClientRpc]
    public void PlayJumpAudioClientRpc()
    {
        if (sfxSource && jumpClip) sfxSource.PlayOneShot(jumpClip);
    }

    // Client RPC to play collect sound
    [ClientRpc]
    public void PlayCollectAudioClientRpc()
    {
        if (sfxSource && collectClip) sfxSource.PlayOneShot(collectClip);
    }
}