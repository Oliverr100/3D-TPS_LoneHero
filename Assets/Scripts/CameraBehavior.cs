using UnityEngine;

public class CameraBehavior : MonoBehaviour
{
    public Vector3 CamOffset = new Vector3(0f, 1.2f, -2.6f);
    private Transform _target;

    // Tambahkan Ini (5.1) - Mouse look variables
    public float MouseSensitivity = 2f;
    public float MaxLookAngle = 80f;
    private float _xRotation = 0f;
    private float _yRotation = 0f;
    public bool InvertY = false;

    // ===== POLISH: smooth over-the-shoulder camera =====
    [Header("Polish - smooth camera (untick to get the old camera back)")]
    public bool PolishCamera = true;
    [Tooltip("Point the camera orbits around, measured from the player's centre")]
    public Vector3 PivotOffset = new Vector3(0f, 1.05f, 0f);
    public float Distance = 4.3f;
    [Tooltip("Moves the camera to the right so the player is not in the middle of the crosshair")]
    public float ShoulderOffset = 0.85f;
    public float MinPitch = -35f;
    public float MaxPitch = 55f;
    [Tooltip("How quickly the camera catches up with the player (smaller = tighter)")]
    public float FollowSmoothTime = 0.05f;
    [Tooltip("Mouse smoothing (0 = raw)")]
    [Range(0f, 0.9f)] public float LookSmoothing = 0.35f;
    [Tooltip("Keeps the camera out of trees, rocks and walls")]
    public float CollisionRadius = 0.3f;
    public float BaseFov = 60f;
    public float SprintFovBoost = 6f;

    [Header("Polish - screen shake")]
    public float ShakeMaxAngle = 4f;
    public float ShakeMaxOffset = 0.25f;
    public float ShakeFrequency = 22f;
    public float ShakeRecovery = 1.6f;

    public static CameraBehavior Instance { get; private set; }
    /// <summary>World point under the crosshair (what the player is aiming at).</summary>
    public static Vector3 AimPoint { get; private set; }
    public static bool AimHasHit { get; private set; }
    public static Collider AimCollider { get; private set; }
    public float Yaw => _yRotation;
    public float Pitch => _xRotation;

    private Camera _cam;
    private Vector3 _pivot, _pivotVel;
    private float _currentDistance;
    private float _trauma;
    private Vector2 _kick, _kickVel;
    private float _fovPunch, _fovBoost;
    private Vector2 _smoothedMouse;
    private float _seed;
    private readonly RaycastHit[] _hits = new RaycastHit[16];

    // POLISH: terrain trees only have a collider on the trunk, so the camera used to slide into the leaves.
    // Each tree's leaves are treated as a simple upright cylinder the camera stays out of.
    private struct TreeShape { public Vector2 xz; public float radius, bottom, top; }
    private TreeShape[] _treeShapes = new TreeShape[0];
    [Tooltip("Keep the camera out of tree leaves")]
    public bool AvoidTreeLeaves = true;
    public float MinDistance = 1.2f;
    [Tooltip("Closest the camera comes to avoid tree leaves")]
    public float MinTreeDistance = 2.6f;

    /// <summary>Adds screen shake (0..1). Big hits ~0.5, small bumps ~0.1.</summary>
    public static void Shake(float amount)
    {
        if (Instance != null) Instance._trauma = Mathf.Clamp01(Instance._trauma + amount);
    }

    /// <summary>Gun recoil: tilts the view up a little and punches the field of view.</summary>
    public static void Kick(float pitchUp, float sideways, float fovPunch)
    {
        if (Instance == null) return;
        Instance._kick += new Vector2(-pitchUp, sideways);
        Instance._fovPunch += fovPunch;
    }

    /// <summary>Wider view while sprinting (0..1).</summary>
    public static void SetSprint(float amount)
    {
        if (Instance != null) Instance._fovBoost = amount;
    }

    /// <summary>Points the camera (and the player) in a direction straight away.</summary>
    public void SnapTo(float yaw, float pitch)
    {
        _yRotation = yaw;
        _xRotation = pitch;
        if (_target != null)
        {
            _target.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pivot = _target.position + PivotOffset;
            _pivotVel = Vector3.zero;
        }
    }

    void Awake()
    {
        Instance = this;
        _cam = GetComponent<Camera>();
        _seed = Random.value * 100f;
    }

    void Start()
    {
        _target = GameObject.Find("Player").transform;

        // POLISH: start looking the way the player faces
        _yRotation = _target.eulerAngles.y;
        _xRotation = 8f;
        _pivot = _target.position + PivotOffset;
        _currentDistance = Distance;
        if (_cam != null) _cam.fieldOfView = BaseFov;
        CacheTrees();

        // Tambahkan Ini (5.1) - Lock cursor ke tengah layar
        // POLISH: the title screen unlocks it again until the player clicks Start
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (_target == null) return;

        if (!PolishCamera)
        {
            OldLateUpdate();
            return;
        }

        bool canLook = Time.timeScale > 0f && Cursor.lockState == CursorLockMode.Locked;
        // Tambahkan Ini (5.1) - Baca input mouse
        Vector2 mouse = canLook
            ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * MouseSensitivity
            : Vector2.zero;
        _smoothedMouse = Vector2.Lerp(mouse, _smoothedMouse, LookSmoothing);

        _yRotation += _smoothedMouse.x;
        _xRotation += InvertY ? _smoothedMouse.y : -_smoothedMouse.y;
        _xRotation = Mathf.Clamp(_xRotation, Mathf.Max(MinPitch, -MaxLookAngle), Mathf.Min(MaxPitch, MaxLookAngle));

        // Rotate player secara horizontal (Y axis)
        if (Time.timeScale > 0f) _target.rotation = Quaternion.Euler(0f, _yRotation, 0f);

        // follow the player smoothly (removes physics jitter)
        _pivot = Vector3.SmoothDamp(_pivot, _target.position + PivotOffset, ref _pivotVel, FollowSmoothTime);

        // recoil springs back
        _kick = Vector2.SmoothDamp(_kick, Vector2.zero, ref _kickVel, 0.09f, Mathf.Infinity, Time.unscaledDeltaTime);

        // screen shake (trauma squared feels nicer: small hits stay small)
        _trauma = Mathf.Max(0f, _trauma - ShakeRecovery * Time.unscaledDeltaTime);
        float shake = _trauma * _trauma;
        float t = Time.unscaledTime * ShakeFrequency;
        Vector3 shakeAngles = new Vector3(Noise(t, 1), Noise(t, 2), Noise(t, 3) * 0.6f) * ShakeMaxAngle * shake;
        Vector3 shakeOffset = new Vector3(Noise(t, 4), Noise(t, 5), 0f) * ShakeMaxOffset * shake;

        Quaternion rot = Quaternion.Euler(_xRotation + _kick.x, _yRotation + _kick.y, 0f);
        Vector3 right = rot * Vector3.right;
        Vector3 dir = rot * Vector3.back;

        // 1) move out to the shoulder (stop early if a wall is in the way)
        float shoulder = ShoulderOffset;
        if (shoulder > 0.01f)
        {
            int ns = Physics.SphereCastNonAlloc(_pivot, CollisionRadius, right, _hits, shoulder, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < ns; i++)
            {
                if (IgnoreForCamera(_hits[i].collider) || _hits[i].distance <= 0f) continue;
                shoulder = Mathf.Min(shoulder, Mathf.Max(0f, _hits[i].distance - 0.05f));
            }
        }
        Vector3 shoulderPos = _pivot + right * shoulder;

        // 2) back away from the shoulder; pull in when something is between the player and the camera
        float wanted = Distance;
        float allowed = wanted;
        int n = Physics.SphereCastNonAlloc(shoulderPos, CollisionRadius, dir, _hits, wanted, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (IgnoreForCamera(c)) continue;
            if (_hits[i].distance <= 0f) continue; // started inside it
            allowed = Mathf.Min(allowed, _hits[i].distance);
        }
        allowed = Mathf.Max(Mathf.Min(MinDistance, wanted), allowed - 0.05f);
        // tree leaves: come closer, but not so close that the hero fills the screen
        if (AvoidTreeLeaves) allowed = Mathf.Min(allowed, Mathf.Max(MinTreeDistance, TreeLimit(shoulderPos, dir, wanted)));
        // snap in quickly, ease back out slowly
        _currentDistance = allowed < _currentDistance ? allowed : Mathf.Lerp(_currentDistance, allowed, 1f - Mathf.Exp(-6f * Time.deltaTime));

        transform.position = shoulderPos + dir * _currentDistance + rot * shakeOffset;
        transform.rotation = rot * Quaternion.Euler(shakeAngles);

        if (_cam != null)
        {
            _fovPunch = Mathf.Lerp(_fovPunch, 0f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            float targetFov = BaseFov + _fovBoost * SprintFovBoost + _fovPunch;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        }

        UpdateAim(rot);
    }

    private void UpdateAim(Quaternion rot)
    {
        // aim from the camera through the middle of the screen
        Vector3 origin = transform.position;
        Vector3 fwd = rot * Vector3.forward;
        float best = 250f;
        Collider bestCol = null;
        int n = Physics.RaycastNonAlloc(origin, fwd, _hits, 250f, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (c.transform.IsChildOf(_target)) continue;
            if (c.isTrigger && c.GetComponentInParent<EnemyBehavior>() == null) continue;
            if (c.GetComponent<BulletBehavior>() != null) continue;
            if (_hits[i].distance < best) { best = _hits[i].distance; bestCol = c; }
        }
        AimHasHit = bestCol != null;
        AimCollider = bestCol;
        AimPoint = origin + fwd * best;
    }

    private void CacheTrees()
    {
        var list = new System.Collections.Generic.List<TreeShape>();
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            TerrainData td = terrain.terrainData;
            if (td == null) continue;
            var protoBounds = new Bounds[td.treePrototypes.Length];
            for (int i = 0; i < td.treePrototypes.Length; i++)
            {
                GameObject prefab = td.treePrototypes[i].prefab;
                Bounds b = new Bounds(Vector3.zero, Vector3.one);
                if (prefab != null)
                {
                    bool first = true;
                    foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null) continue;
                        Bounds mb = mf.sharedMesh.bounds;
                        Vector3 s = mf.transform.lossyScale;
                        mb = new Bounds(Vector3.Scale(mb.center, s) + mf.transform.position - prefab.transform.position, Vector3.Scale(mb.size, s));
                        if (first) { b = mb; first = false; } else b.Encapsulate(mb);
                    }
                }
                protoBounds[i] = b;
            }
            Vector3 origin = terrain.transform.position;
            foreach (TreeInstance ti in td.treeInstances)
            {
                if (ti.prototypeIndex < 0 || ti.prototypeIndex >= protoBounds.Length) continue;
                Bounds b = protoBounds[ti.prototypeIndex];
                Vector3 p = Vector3.Scale(ti.position, td.size) + origin;
                float h = b.max.y * ti.heightScale;
                list.Add(new TreeShape
                {
                    xz = new Vector2(p.x, p.z),
                    radius = Mathf.Max(b.extents.x, b.extents.z) * ti.widthScale * 0.6f,
                    bottom = p.y + h * 0.2f,
                    top = p.y + h
                });
            }
        }
        _treeShapes = list.ToArray();
    }

    /// <summary>How far the camera can go along dir before entering a tree's leaves.</summary>
    private float TreeLimit(Vector3 from, Vector3 dir, float maxDist)
    {
        float best = maxDist;
        Vector2 o = new Vector2(from.x, from.z);
        Vector2 d = new Vector2(dir.x, dir.z);
        float dd = d.sqrMagnitude;
        if (dd < 1e-6f) return best;
        foreach (var tr in _treeShapes)
        {
            Vector2 oc = o - tr.xz;
            float reach = tr.radius + maxDist;
            if (oc.sqrMagnitude > reach * reach) continue;
            float c = oc.sqrMagnitude - tr.radius * tr.radius;
            if (c <= 0f) continue; // the player is under this tree already
            float b = Vector2.Dot(oc, d);
            float disc = b * b - dd * c;
            if (disc < 0f) continue;
            float tEnter = (-b - Mathf.Sqrt(disc)) / dd;
            if (tEnter < 0f || tEnter >= best) continue;
            float y = from.y + dir.y * tEnter;
            if (y < tr.bottom || y > tr.top) continue;
            best = tEnter - 0.25f;
        }
        return best;
    }

    private bool IgnoreForCamera(Collider c)
    {
        if (c == null) return true;
        if (c.transform.IsChildOf(_target)) return true;
        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true; // bullets, debris
        // (drones are NOT ignored: the camera moves in rather than showing the inside of a drone)
        if (c.GetComponentInParent<ItemBehavior>() != null) return true;
        if (c.gameObject.layer == 2) return true; // Ignore Raycast
        return false;
    }

    private float Noise(float t, int channel)
    {
        return Mathf.PerlinNoise(_seed + channel * 13.7f, t) * 2f - 1f;
    }

    // The original camera, kept so it can be switched back on (untick PolishCamera)
    private void OldLateUpdate()
    {
        float mouseX = Input.GetAxis("Mouse X") * MouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * MouseSensitivity;
        _yRotation += mouseX;
        if (InvertY) _xRotation += mouseY; else _xRotation -= mouseY;
        _xRotation = Mathf.Clamp(_xRotation, -MaxLookAngle, MaxLookAngle);
        _target.rotation = Quaternion.Euler(0f, _yRotation, 0f);
        transform.position = _target.TransformPoint(CamOffset);
        transform.LookAt(_target);
        transform.rotation = Quaternion.Euler(_xRotation, _yRotation, 0f);
        AimPoint = transform.position + transform.forward * 100f;
    }

    // Tambahkan Ini (5.1) - Optional: Tekan ESC untuk unlock cursor
    void Update()
    {
        // POLISH: Esc only frees the mouse (pauses); clicking the game grabs it again.
        // (Toggling it back on with Esc fought with the browser / editor, which also free the mouse on Esc.)
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // POLISH: click the game to grab the mouse again (only while playing)
        bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0) && GameBehavior.IsPlaying && !overUi)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
