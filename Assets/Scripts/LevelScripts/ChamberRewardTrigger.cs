using UnityEngine;
using System.Collections.Generic;

public enum RewardDropType{
    RandomChance,
    GuaranteedSkillGem,
    GuaranteedStatGem
}

[RequireComponent(typeof(Collider))]
public class ChamberRewardTrigger : MonoBehaviour
{
    [Header("Reward Configuration")]
    [Tooltip("Choose what kind of reward this specific path gives.")]
    public RewardDropType rewardType = RewardDropType.RandomChance;
    
    [Tooltip("If set to RandomChance, what is the % chance of a Skill Gem? (0.1 = 10%)")]
    [Range(0f, 1f)] public float skillGemChance = 0.15f;

    [Header("Skill Gem Settings")]
    public GameObject SkillGemUIPrefab;
    [Tooltip("Other skill gems this reward can be. One is picked at random from these plus the gem above, " +
             "so every skill gem can show up here, not only the one set in the scene.")]
    public List<GameObject> alternateSkillGemUIPrefabs = new List<GameObject>();
    [Tooltip("Drag your pure visual cube prefab here (NO colliders/scripts needed)")]
    public GameObject skillGemVisualPrefab;
    [Tooltip("Where should the physical gem drop?")]
    public Transform gemSpawnLocation;

    [Header("Visuals")]
    [Tooltip("The glowing light/mesh that shows the player a reward is here.")]
    public GameObject glowingVisual;
    public GameObject collectVFX;

    private bool _hasBeenTriggered = false;
    private bool _isSkillGem = false; // Remembers what we rolled
    private GameObject _spawnedGemVisual; // Keeps track of the visual cube
    public GameObject linkedAlternativeReward;
    [Tooltip("Gates this reward opens when it's taken: the route it stands in front of. Taking it removes the linked " +
             "alternative, so the other route's gates stay shut.")]
    public List<Animator> opensOnPickup = new List<Animator>();

    /// <summary>Opens this reward's gates; at once when a save is being put back.</summary>
    public void OpenGates(bool instant)
    {
        bool sounded = false;
        foreach (Animator gate in opensOnPickup)
        {
            if (gate == null || !gate.enabled) continue; // already shut behind the other route
            foreach (AnimatorControllerParameter p in gate.parameters) // the gates' controllers call their trigger "Trigger"
                if (p.type == AnimatorControllerParameterType.Trigger) { gate.SetTrigger(p.nameHash); break; }
            if (instant) for (int step = 0; step < 20 && SaveManager.IsMoving(gate); step++) gate.Update(1f);
            else if (!sounded)
            {
                FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Gate_Open", gate.transform.position);
                sounded = true;
            }
        }
    }

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnEnable()
    {
        DetermineAndSpawnReward();
    }

    private void DetermineAndSpawnReward()
    {
        if (glowingVisual != null) glowingVisual.SetActive(true);

        if (rewardType == RewardDropType.GuaranteedSkillGem) _isSkillGem = true;
        else if (rewardType == RewardDropType.GuaranteedStatGem) _isSkillGem = false;
        else
        {
            float roll = Random.value;
            _isSkillGem = (roll <= skillGemChance);
        }

        if (_isSkillGem)
        {
            Debug.Log("[Reward Trigger] Spawning a visual Skill Gem!");
            if (skillGemVisualPrefab != null)
            {
                Vector3 spawnPos = gemSpawnLocation != null ? gemSpawnLocation.position : transform.position;
                _spawnedGemVisual = Instantiate(skillGemVisualPrefab, spawnPos, Quaternion.identity);
                _spawnedGemVisual.transform.SetParent(transform); // Keep the hierarchy clean
            }
        }
        else
        {
            Debug.Log("[Reward Trigger] Stat Gem selected! Waiting for player to touch it...");
        }
    }


    private void OnTriggerEnter(Collider other)
    {
        if (_hasBeenTriggered) return;

        if (other.CompareTag("Player"))
        {
            _hasBeenTriggered = true;
            OpenGates(false);
            FMODUnity.RuntimeManager.PlayOneShot("event:/Environment/Chest_Open", transform.position);

            // The potion refill moved to the room clear (EnemySpawner.OnChamberCleared), so every room gives one.

            if (glowingVisual != null) glowingVisual.SetActive(false);
            if (collectVFX != null) Instantiate(collectVFX, transform.position, Quaternion.identity);

            if (_isSkillGem)
            {
                FMODUnity.RuntimeManager.PlayOneShot("event:/Gems/Gem_Pickup");
                OfferSkillGems();
                
                if (_spawnedGemVisual != null) Destroy(_spawnedGemVisual);
            }
            else
            {
                if (RewardMenuManager.Instance != null)
                {
                    RewardMenuManager.Instance.OpenRewardMenu();
                }
                else
                {
                    Debug.LogWarning("RewardMenuManager not found in the scene!");
                }
            }

            if (linkedAlternativeReward != null)
            {
                Debug.Log("[Reward Trigger] Destroying alternative reward path.");
                linkedAlternativeReward.SetActive(false);
            }
            
            gameObject.SetActive(false);
        }
    }

    // Three of this reward's skill gems in the reward menu; the player keeps one, as with a stat reward.
    private void OfferSkillGems()
    {
        if (RewardMenuManager.Instance == null) return;

        var choices = new List<GameObject>();
        if (SkillGemUIPrefab != null) choices.Add(SkillGemUIPrefab);
        foreach (GameObject alternate in alternateSkillGemUIPrefabs)
        {
            if (alternate != null && !choices.Contains(alternate)) choices.Add(alternate);
        }
        if (choices.Count == 0) return;

        var pool = new List<GameObject>(choices);
        var offer = new List<GameObject>();
        while (offer.Count < 3 && pool.Count > 0)
        {
            int i = Random.Range(0, pool.Count);
            offer.Add(pool[i]);
            pool.RemoveAt(i);
        }

        // A Quill-type accessory puts its own gem among the three, upgraded.
        GameObject upgraded = AccessoryEffects.PickSkillGem(offer[0], choices, out int tier);
        if (!offer.Contains(upgraded)) offer[0] = upgraded;

        RewardMenuManager.Instance.SetNextRewards(offer, upgraded, tier);
        RewardMenuManager.Instance.OpenRewardMenu();
    }
}