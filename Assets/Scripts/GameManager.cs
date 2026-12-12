using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    public TMP_Text coinText;
    public Transform player;
    public int coins;
    Vector3 checkpoint;

    void Awake()
    {
        Instance = this;
        if (player != null) checkpoint = player.position;
        Refresh();
    }

    public void AddCoin()
    {
        coins++;
        Refresh();
    }

    public void SetCheckpoint(Vector3 pos)
    {
        checkpoint = pos + Vector3.up * 0.2f;
    }

    public void Respawn()
    {
        if (player == null) return;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.position = checkpoint;
        if (cc != null) cc.enabled = true;
    }

    void Refresh()
    {
        if (coinText != null) coinText.text = "Coins: " + coins;
    }
}
