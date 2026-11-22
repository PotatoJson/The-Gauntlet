using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PlayerSpawnTeleportEffect : MonoBehaviour
{
    [Header("Feature Toggle")]
    [Tooltip("If unchecked, the player spawns normally without any teleport effect or delay.")]
    public bool useTeleportEffect = true;

    [Header("Settings")]
    public GameObject teleportEffectPrefab;
    public float effectDuration = 1.7f;
    public Vector3 spawnOffset = Vector3.zero;

    [Header("Camera Intro")]
    [Tooltip("The camera starts in front of the player, then sweeps round behind them once the effect has played.")]
    public bool useCameraIntro = true;
    [Tooltip("How far the camera looks down at the player during the intro, in degrees.")]
    public float introPitch = 8f;
    [Tooltip("Seconds the camera takes to travel round the player.")]
    public float orbitDuration = 1.4f;

    [Header("Reveal Settings")]
    public bool useRevealEffect = true;
    public Shader revealShader;

    private PlayerMovement _movement;
    private PlayerManager _manager;
    private PlayerCombat _combat;

    private struct RendererData
    {
        public Renderer renderer;
        public Material[] originalMaterials;
        public Material[] revealMaterials;
    }

    private List<RendererData> _rendererDataList = new List<RendererData>();

    private void Awake()
    {
        _movement = GetComponent<PlayerMovement>();
        _manager = GetComponent<PlayerManager>();
        _combat = GetComponent<PlayerCombat>();
        
        if (revealShader == null)
        {
            revealShader = Shader.Find("Custom/TopDownReveal");
        }

        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (scene.name == "MainMenu") return;
        if (!useTeleportEffect) return;

        TriggerEffect();
    }

    private void Start()
    {
        // First time spawn logic
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenu") return;
        TriggerEffect();
    }

    private void TriggerEffect()
    {
        if (!useTeleportEffect) return;
        if (this.gameObject.activeInHierarchy)
        {
            StopAllCoroutines();
            StartCoroutine(PlaySpawnEffect());
        }
    }

    /// <summary>True from the moment the spawn effect starts until the player has control back.</summary>
    public bool IsPlaying { get; private set; }

    private IEnumerator PlaySpawnEffect()
    {
        IsPlaying = true;
        try
        {
            yield return RunSpawnEffect();
        }
        finally
        {
            IsPlaying = false;
        }
    }

    private IEnumerator RunSpawnEffect()
    {
        // 1. Disable movement and combat
        if (_movement != null) _movement.enabled = false;
        if (_combat != null) _combat.enabled = false;

        // Frame the player straight away so the first rendered frame is already on them. The
        // snap below repeats after the wait in case PlayerPersistence moves the player later.
        FocusCamera();

        // Out of sight until the effect brings him in.
        bool reveal = useRevealEffect && revealShader != null;
        if (reveal)
        {
            PrepareReveal();
            SetRevealHeight(100000f);
        }
        else
        {
            SetRenderersEnabled(false);
        }

        // Wait a frame to ensure all other systems (like PlayerPersistence) have moved the player, and, when a run is
        // being continued, until he's been put back where it was saved: that's after the spawn point.
        yield return null;
        while (SaveManager.Instance != null && SaveManager.Instance.IsRestoring) yield return null;

        // 2. Setup Reveal
        float playerHeight = 2.0f;
        float groundY = transform.position.y;
        
        CharacterController cc = GetComponent<CharacterController>();
        if (cc != null) playerHeight = cc.height;

        if (reveal) SetRevealHeight(groundY + playerHeight + 1f);

        // 3. Camera Initial Snap
        FocusCamera();

        // 4. VFX
        if (teleportEffectPrefab != null)
        {
            FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Teleport", transform.position);
            GameObject effect = Instantiate(teleportEffectPrefab, transform.position + spawnOffset, Quaternion.identity);
            if (effect.TryGetComponent<ReverseVFX>(out var reverse))
            {
                reverse.duration = effectDuration;
            }
        }

        // 5. Animate Reveal & Keep Camera Updated
        float elapsed = 0;
        float startRevealY = groundY + playerHeight + 0.1f;
        float endRevealY = groundY - 0.1f;

        while (elapsed < effectDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / effectDuration;
            
            // Reveal logic
            if (useRevealEffect && revealShader != null)
            {
                float currentRevealY = Mathf.Lerp(startRevealY, endRevealY, t);
                SetRevealHeight(currentRevealY);
            }

            // --- THE FIX: Keep the camera following and in Third Person ---
            // Since PlayerMovement is disabled, we must drive the camera manually.
            // We pass Vector2.zero to keep it from rotating away from its default.
            if (PlayerCamera.Instance != null)
            {
                PlayerCamera.Instance.HandleAllCameraActions(Vector2.zero, false);
            }

            yield return null;
        }

        // 6. Cleanup
        if (useRevealEffect && revealShader != null)
        {
            RestoreOriginalMaterials();
        }
        else
        {
            SetRenderersEnabled(true);
        }

        // 7. Camera sweeps round the player and settles into the normal over-the-shoulder view
        if (useCameraIntro && PlayerCamera.Instance != null)
        {
            PlayerCamera cam = PlayerCamera.Instance;
            float t = 0f;
            while (t < orbitDuration)
            {
                t += Time.deltaTime;
                float e = Mathf.SmoothStep(0f, 1f, t / orbitDuration);
                // Read the yaw every frame: a restored save can still be turning the player.
                cam.SetLookAngles(transform.eulerAngles.y + 180f * (1f - e), Mathf.Lerp(introPitch, 0f, e));
                cam.HandleAllCameraActions(Vector2.zero, false);
                yield return null;
            }

            cam.SetLookAngles(transform.eulerAngles.y, 0f);
            cam.HandleAllCameraActions(Vector2.zero, false);
        }

        if (_movement != null) _movement.enabled = true;
        if (_combat != null) _combat.enabled = true;
    }

    // Points the camera at this player, snaps it onto them and applies the rotation right now.
    // With the intro on, the camera starts in front of the player looking back at them.
    private void FocusCamera()
    {
        PlayerCamera cam = PlayerCamera.Instance;
        if (cam == null) return;

        // The spawn-time player replaces any stand-in the new scene's camera pointed at.
        cam.FocusOn(transform);
        if (useCameraIntro) cam.SetLookAngles(transform.eulerAngles.y + 180f, introPitch);
        cam.HandleAllCameraActions(Vector2.zero, false); // applies position/rotation this frame
    }

    private void PrepareReveal()
    {
        RestoreOriginalMaterials(); // an effect this one is taking over from had swapped them already
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;

            RendererData data = new RendererData();
            data.renderer = r;
            data.originalMaterials = r.sharedMaterials;
            data.revealMaterials = new Material[r.sharedMaterials.Length];

            for (int i = 0; i < r.sharedMaterials.Length; i++)
            {
                Material m = new Material(revealShader);
                Material source = r.sharedMaterials[i];
                if (source != null)
                {
                    Texture tex = null;
                    if (source.HasProperty("_BaseMap")) tex = source.GetTexture("_BaseMap");
                    else if (source.HasProperty("_MainTex")) tex = source.GetTexture("_MainTex");
                    
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white);
                }
                data.revealMaterials[i] = m;
            }

            r.materials = data.revealMaterials;
            _rendererDataList.Add(data);
        }
    }

    private void SetRevealHeight(float height)
    {
        foreach (var data in _rendererDataList)
        {
            foreach (var m in data.revealMaterials)
            {
                m.SetFloat("_RevealHeight", height);
            }
        }
    }

    private void OnDisable()
    {
        IsPlaying = false;

        if (_rendererDataList.Count > 0)
        {
            RestoreOriginalMaterials();
        }
    }

    private void RestoreOriginalMaterials()
    {
        foreach (var data in _rendererDataList)
        {
            if (data.renderer != null)
            {
                data.renderer.materials = data.originalMaterials;
            }
            // Clean up temporary materials
            foreach (var m in data.revealMaterials)
            {
                if (m != null) Destroy(m);
            }
        }
        _rendererDataList.Clear();
    }

    private void SetRenderersEnabled(bool enabled)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (var r in renderers)
        {
            if (r is ParticleSystemRenderer) continue;
            r.enabled = enabled;
        }
    }
}
