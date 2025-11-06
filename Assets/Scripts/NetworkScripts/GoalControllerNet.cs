using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;

public class GoalControllerNet : NetworkBehaviour
{
    private HashSet<ulong> playersInZone = new HashSet<ulong>();

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsServer) return;

        if (other.CompareTag("Player"))
        {
            var netPlayer = other.GetComponent<NetworkPlayer>();
            if (netPlayer != null)
            {
                playersInZone.Add(netPlayer.OwnerClientId);
                CheckVictory();
            }
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!IsServer) return;

        if (other.CompareTag("Player"))
        {
            var netPlayer = other.GetComponent<NetworkPlayer>();
            if (netPlayer != null)
                playersInZone.Remove(netPlayer.OwnerClientId);
        }
    }

    private void CheckVictory()
    {
        if (playersInZone.Count >= 2) // Both players in
        {
            string currentScene = SceneManager.GetActiveScene().name;
            string nextScene = "";

            if (CompareTag("LevelUp"))
            {
                nextScene = "Level 2";
            }
            else if (CompareTag("Goal"))
            {
                nextScene = "VictoryScene";
            }

            if (!string.IsNullOrEmpty(nextScene))
            {
                Debug.Log($"✅ Both players reached goal in {currentScene}. Loading {nextScene}...");
                NetworkManager.Singleton.SceneManager.LoadScene(nextScene, LoadSceneMode.Single);
            }
        }
    }
}