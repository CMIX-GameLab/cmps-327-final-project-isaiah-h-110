using UnityEngine;
using TMPro;

public class EndCondition : MonoBehaviour
{
    public int totalCollectibles = 5;

    private int collectedCount = 0;

    public TextMeshProUGUI collectibleText;
    public GameObject winMessage;

    void Start()
    {
        Time.timeScale = 1f;

        if (winMessage != null)
            winMessage.SetActive(false);

        UpdateCollectibleText();
    }

    public void CollectItem()
    {
        collectedCount++;

        UpdateCollectibleText();

        if (collectedCount >= totalCollectibles)
        {
            WinGame();
        }
    }

    void UpdateCollectibleText()
    {
        if (collectibleText != null)
        {
            collectibleText.text =
                "Meteorite Fragments: " + collectedCount
                + " / " + totalCollectibles;
        }
    }

    void WinGame()
    {
        if (winMessage != null)
            winMessage.SetActive(true);

        Time.timeScale = 0f;

        Debug.Log("All five pills collected! You win!");
    }
}
