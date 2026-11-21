using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// The peddler, once per level, somewhere different each run: walk up, press Interact, spend Obols (see
/// <see cref="ShopUI"/>). Where he sets up is one of the level's baked spots (Tools > Lobby > Place Peddlers), picked
/// by the run's seed, so a resumed run finds him where he was. What he's sold stays sold through level loads and save
/// files (kept with the shrines in PersistentEquipment).
/// </summary>
public class ShopInteractable : MonoBehaviour
{
    [SerializeField] private GameObject promptPrefab;
    [SerializeField] private float interactionRadius = 4f;
    [SerializeField] private float promptHeight = 3.2f;

    [Header("Where he can turn up (baked)")]
    [SerializeField] private Vector3[] spots = new Vector3[0];
    [SerializeField] private float[] yaws = new float[0];

    private int _placedFor;

    public void SetSpots(Vector3[] positions, float[] facing)
    {
        spots = positions;
        yaws = facing;
    }

    // The run's spot for this level. A resume rolls a seed as the level loads, then puts the saved one back: he moves
    // to follow it.
    private void PlaceForRun()
    {
        RunTracker run = RunTracker.Instance;
        int seed = run != null ? run.Seed : 0;
        if (seed == _placedFor || spots == null || spots.Length == 0) return;
        _placedFor = seed;

        int depth = RunTracker.LevelDepth(SceneManager.GetActiveScene().name);
        int i = new System.Random(seed ^ (depth * 7919)).Next(spots.Length);
        transform.SetPositionAndRotation(spots[i], Quaternion.Euler(0f, i < yaws.Length ? yaws[i] : 0f, 0f));
    }

    private InputAction _interact;
    private Transform _player;
    private GameObject _prompt;
    private TMP_Text _promptText;
    private bool _inRange;

    private string Key(ShopUI.Ware w) => $"{SceneManager.GetActiveScene().name}/peddler/{w}";

    public bool IsSold(ShopUI.Ware w) => PersistentEquipment.Instance != null && PersistentEquipment.Instance.IsShrineUsed(Key(w));

    public void MarkSold(ShopUI.Ware w)
    {
        if (PersistentEquipment.Instance != null) PersistentEquipment.Instance.MarkShrineUsed(Key(w));
    }

    private void Start()
    {
        PlaceForRun();
        _interact = InputSystem.actions != null ? InputSystem.actions.FindAction("Interact") : null;
        if (promptPrefab != null)
        {
            _prompt = Instantiate(promptPrefab);
            _promptText = _prompt.GetComponentInChildren<TMP_Text>();
            _prompt.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_prompt != null) Destroy(_prompt);
    }

    private void Update()
    {
        PlaceForRun();
        if (_player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }

        bool inRange = Vector3.Distance(transform.position, _player.position) <= interactionRadius && !MetaScreen.AnyOpen;
        if (inRange != _inRange)
        {
            _inRange = inRange;
            if (_prompt != null) _prompt.SetActive(inRange);
        }
        if (!_inRange) return;

        InkCounter.Flash(InkCounter.Currency.Obols, 1.5f); // what he's got to spend, while he stands at the stall
        if (_prompt != null)
        {
            _prompt.transform.position = transform.position + Vector3.up * promptHeight;
            if (_promptText != null) _promptText.text = MetaUi.L("Meta_Prompt_Shop", ShrineInteractable.InteractKey(_interact));
        }

        if (Time.timeScale > 0f && _interact != null && _interact.WasPressedThisFrame()) ShopUI.Open(this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, interactionRadius);
    }
}
