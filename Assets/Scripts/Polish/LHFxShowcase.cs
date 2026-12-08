using System.Collections;
using UnityEngine;

/// <summary>
/// POLISH (testing only): plays every effect once in front of the camera, one after another.
/// Added by Tools > Polish > Test > Show all effects; removes itself when done.
/// </summary>
public class LHFxShowcase : MonoBehaviour
{
    public float Gap = 1.6f;

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        string[] names = { "Muzzle flash", "Bullet impact", "Drone hit", "Drone explosion", "Power cell pickup", "Landing dust", "Alert icon" };
        for (int i = 0; i < names.Length; i++)
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;
            Vector3 p = cam.transform.position + cam.transform.forward * 7f + cam.transform.right * 1.6f;
            Debug.Log("[Polish test] effect: " + names[i]);
            switch (i)
            {
                case 0: LHFx.MuzzleFlash(p, cam.transform.right, new Color(0.35f, 0.85f, 1f)); LHAudio.Play("shoot", 0.6f); break;
                case 1: LHFx.Impact(p, -cam.transform.forward, new Color(0.35f, 0.85f, 1f)); LHAudio.Play("impact", 0.8f); break;
                case 2: LHFx.HitSparks(p, cam.transform.forward, new Color(1f, 0.55f, 0.2f)); LHAudio.Play("enemy_hurt", 0.8f); break;
                case 3:
                    LHFx.Explosion(p, 1f, new Color(1f, 0.45f, 0.15f));
                    LHFx.Debris(p, null, 8, 7f, null);
                    LHAudio.Play("enemy_death", 0.8f);
                    CameraBehavior.Shake(0.4f);
                    break;
                case 4: LHFx.PickupBurst(p, new Color(0.45f, 1f, 0.4f)); LHAudio.Play("pickup", 0.8f); LHFloatText.Spawn(p + Vector3.up, "+1", new Color(0.45f, 1f, 0.4f), 1.5f); break;
                case 5: LHFx.Dust(p, 4f); LHAudio.Play("land", 0.8f); break;
                case 6: LHFloatText.Spawn(p + Vector3.up, "!", new Color(1f, 0.82f, 0.2f), 1.6f, 0.9f); LHAudio.Play("enemy_alert", 0.8f); break;
            }
            yield return new WaitForSecondsRealtime(i == 3 ? 0.12f : 0.08f);
            System.IO.Directory.CreateDirectory("Temp/Shots");
            ScreenCapture.CaptureScreenshot("Temp/Shots/fx_" + i + ".png");
            yield return new WaitForSecondsRealtime(Gap);
        }
        Destroy(this);
    }
}
