using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections.Generic;

public class RaceManager : MonoBehaviour
{
    public PlayerMove2 player;
    [Min(1)] public int totalLaps = 3;
    public RaceCheckpoint finishLine;
    public RaceCheckpoint[] checkpoints;
    [Min(0.1f)] public float finishDeceleration = 15f;
    public AudioSource raceAudio;
    public AudioClip lapCompleteSound, finalLapSound, raceCompleteSound;
    public GameObject resultsPanel;
    public TMP_Text resultsText, announcementText;
    public float announcementDuration = 2f;
    public int TotalLaps => Mathf.Max(1, totalLaps);
    public int CurrentLap => Mathf.Min(CompletedLaps + 1, TotalLaps);
    public int CompletedLaps { get; private set; }
    public int NextCheckpoint { get; private set; }
    public float Elapsed { get; private set; }
    public bool Finished { get; private set; }
    private bool valid;
    private float lastLapTime, announcementUntil;
    private readonly List<float> lapTimes = new List<float>();

    void Start()
    {
        if (resultsPanel != null) resultsPanel.SetActive(false);
        if (announcementText != null) announcementText.text = "";
        valid = player != null && finishLine != null && finishLine.race == this && checkpoints != null && checkpoints.Length > 0;
        var seen = new HashSet<RaceCheckpoint>();
        if (valid)
            foreach (RaceCheckpoint gate in checkpoints)
                if (gate == null || gate == finishLine || gate.race != this || !seen.Add(gate)) valid = false;
        if (!valid) Debug.LogError("Race Manager: assign player, finish line and unique ordered checkpoints linked to this manager.", this);
    }

    void FixedUpdate()
    {
        if (valid && !Finished) Elapsed += Time.fixedDeltaTime;
    }

    void Update()
    {
        if (!Finished && announcementText != null && Time.time >= announcementUntil) announcementText.text = "";
    }

    public void Cross(RaceCheckpoint gate, PlayerMove2 racer)
    {
        if (!valid || Finished || racer != player) return;
        if (gate == finishLine && NextCheckpoint == checkpoints.Length)
        {
            lapTimes.Add(Elapsed - lastLapTime);
            lastLapTime = Elapsed;
            CompletedLaps++;
            NextCheckpoint = 0;
            if (CompletedLaps >= TotalLaps) Finish();
            else Announce(CurrentLap == TotalLaps ? "FINAL LAP!" : $"LAP {CurrentLap}", CurrentLap == TotalLaps ? finalLapSound : lapCompleteSound);
        }
        else if (NextCheckpoint < checkpoints.Length && gate == checkpoints[NextCheckpoint]) NextCheckpoint++;
    }

    void Announce(string message, AudioClip clip)
    {
        if (announcementText != null) announcementText.text = message;
        announcementUntil = Time.time + announcementDuration;
        if (raceAudio != null && clip != null) raceAudio.PlayOneShot(clip);
    }

    void Finish()
    {
        Finished = true;
        player.FinishRace(finishDeceleration);
        Announce("RACE COMPLETE!", raceCompleteSound);
        if (resultsText != null)
        {
            string result = $"RACE COMPLETE!\nFINAL TIME: {FormatTime(Elapsed)}";
            for (int i = 0; i < lapTimes.Count; i++) result += $"\nLap {i + 1}: {FormatTime(lapTimes[i])}";
            var combat = player.GetComponent<PlayerCombat>();
            var gems = player.GetComponent<GemManager>();
            if (combat != null) result += $"\nEnemies defeated: {combat.enemiesKilled}\nHits taken: {combat.hitsTaken}";
            if (gems != null) result += $"\nGems retained: {gems.GemCount}";
            resultsText.text = result;
        }
        if (resultsPanel != null) resultsPanel.SetActive(true);
    }

    public static string FormatTime(float seconds)
    {
        int hundredths = Mathf.FloorToInt(Mathf.Max(0f, seconds) * 100f);
        return $"{hundredths / 6000:00}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
    }

    public void RestartRace() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
}
