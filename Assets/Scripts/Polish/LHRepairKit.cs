using UnityEngine;

/// <summary>
/// POLISH: a repair kit that gives back some health. It is not used up while your health is full.
/// Needs a trigger collider on this object.
/// </summary>
public class LHRepairKit : MonoBehaviour
{
    public int HealAmount = 3;
    public Color Glow = new Color(1f, 0.35f, 0.35f);
    private bool _used;
    private float _nextFullMessage;

    void OnTriggerEnter(Collider other)
    {
        if (_used) return;
        bool player = other.name == "Player" || (other.attachedRigidbody != null && other.attachedRigidbody.name == "Player");
        if (!player) return;
        GameBehavior gm = GameBehavior.Instance;
        if (gm == null || gm.IsOver) return;
        if (gm.HP >= gm.MaxHP)
        {
            if (Time.time >= _nextFullMessage)
            {
                _nextFullMessage = Time.time + 3f;
                gm.ShowMessage("Health is already full.");
            }
            return;
        }
        _used = true;
        gm.Heal(HealAmount);
        LHFx.PickupBurst(transform.position, Glow);
        LHAudio.Play("pickup", 0.8f, 0f, 0.8f);
        LHFloatText.Spawn(transform.position + Vector3.up * 1.2f, "+" + HealAmount + " HEALTH", Glow, 1f);
        Destroy(gameObject);
    }
}
