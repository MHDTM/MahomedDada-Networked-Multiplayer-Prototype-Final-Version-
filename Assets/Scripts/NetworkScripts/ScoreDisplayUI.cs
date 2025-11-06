using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Unity.Netcode;

public class ScoreDisplayUI : MonoBehaviour
{
    public Text scoreText;
    private NetworkPlayer localPlayer;

    private void Start()
    {
        StartCoroutine(WaitForPlayer());
    }

    private IEnumerator WaitForPlayer()
    {
        yield return new WaitUntil(() => NetworkManager.Singleton != null && NetworkManager.Singleton.LocalClient != null && NetworkManager.Singleton.LocalClient.PlayerObject != null);
        localPlayer = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
    }

    private void Update()
    {
        if (localPlayer != null)
        {
            scoreText.text = $"Your Score: {localPlayer.Score.Value}";
        }
    }
}