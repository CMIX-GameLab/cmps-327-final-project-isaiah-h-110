using UnityEngine;

public enum PlayerSound { GroundBoost, AirBoost, DriftBoost, Hit, Trick, KillBoost, LandingBoost, WallKick, Burnout }

[RequireComponent(typeof(AudioSource))]
public class PlayerAudio : MonoBehaviour
{
    [System.Serializable]
    public class Effect
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    public Effect groundBoost = new Effect(), airBoost = new Effect(), driftBoost = new Effect(), hit = new Effect();
    [Header("Trick Combo Audio")]
    [UnityEngine.Serialization.FormerlySerializedAs("trick")] public Effect trick1 = new Effect();
    public Effect trick2 = new Effect(), trick3 = new Effect(), additionalTricks = new Effect();
    public bool increaseAdditionalTrickPitch;
    [Header("Optional Effects")]
    public Effect killBoost = new Effect(), landingBoost = new Effect(), wallKick = new Effect(), burnout = new Effect();
    [Range(0f, 0.2f)] public float trickPitchStep = 0.04f;
    [Range(1f, 2f)] public float maximumTrickPitch = 1.3f;
    private AudioSource source, trickSource;

    void Awake()
    {
        source = GetComponent<AudioSource>();
        trickSource = gameObject.AddComponent<AudioSource>();
        trickSource.playOnAwake = false;
        trickSource.spatialBlend = source.spatialBlend;
        trickSource.outputAudioMixerGroup = source.outputAudioMixerGroup;
        trickSource.volume = source.volume;
    }

    public void Play(PlayerSound sound, int combo = 1)
    {
        Effect effect = sound switch
        {
            PlayerSound.GroundBoost => groundBoost, PlayerSound.AirBoost => airBoost,
            PlayerSound.DriftBoost => driftBoost, PlayerSound.Hit => hit,
            PlayerSound.Trick => combo <= 1 ? trick1 : combo == 2 ? trick2 : combo == 3 || additionalTricks == null || additionalTricks.clip == null ? trick3 : additionalTricks, PlayerSound.KillBoost => killBoost,
            PlayerSound.LandingBoost => landingBoost, PlayerSound.WallKick => wallKick,
            _ => burnout
        };
        if (effect == null || effect.clip == null) return;
        if (sound == PlayerSound.Trick)
        {
            trickSource.pitch = increaseAdditionalTrickPitch ? Mathf.Min(maximumTrickPitch, 1f + Mathf.Max(0, combo - 3) * trickPitchStep) : 1f;
            trickSource.PlayOneShot(effect.clip, effect.volume);
        }
        else source.PlayOneShot(effect.clip, effect.volume);
    }
}
