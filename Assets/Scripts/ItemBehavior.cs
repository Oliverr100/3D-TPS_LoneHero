using UnityEngine;

public class ItemBehavior : MonoBehaviour
{
    // Referensi ke Game Manager
    public GameBehavior GameManager;

    // ===== POLISH =====
    [Header("Polish")]
    public Color GlowColor = new Color(0.45f, 1f, 0.4f);
    private bool _collected;

    void Start()
    {
        // Cari Game Manager otomatis
        GameManager = GameObject.Find("Game Manager").GetComponent<GameBehavior>();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.name == "Player")
        {
            Collect();
        }
    }

    // POLISH: a bigger trigger around the item, so you don't have to bump into it exactly
    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.name == "Player" || (other.attachedRigidbody != null && other.attachedRigidbody.gameObject.name == "Player"))
        {
            Collect();
        }
    }

    private void Collect()
    {
        if (_collected) return;
        _collected = true;

        Vector3 p = transform.position;
        LHFx.PickupBurst(p, GlowColor);
        LHAudio.Play("pickup", 0.9f, 0f);
        CameraBehavior.Shake(0.08f);
        LHFloatText.Spawn(p + Vector3.up * 1.4f, "+1", GlowColor, 1.5f);

        Destroy(this.transform.gameObject);
        Debug.Log("Item collected!");

        // Update counter di Game Manager
        if (GameManager != null)
        {
            GameManager.Items += 1;
        }
    }
}
