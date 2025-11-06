using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class RespawnUIManager : MonoBehaviour
{
    public static RespawnUIManager Instance;
    public Text respawnText;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        respawnText.gameObject.SetActive(false);
    }

    public void ShowRespawnTimer(float duration)
    {
        StartCoroutine(RespawnCountdown(duration));
    }

    private IEnumerator RespawnCountdown(float duration)
    {
        respawnText.gameObject.SetActive(true);
        float time = duration;

        while (time > 0)
        {
            respawnText.text = $"Respawning in {time:F0}...";
            yield return new WaitForSeconds(1f);
            time -= 1f;
        }

        respawnText.gameObject.SetActive(false);
    }
}