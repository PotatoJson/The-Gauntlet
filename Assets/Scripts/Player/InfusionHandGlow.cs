using UnityEngine;

/// <summary>
/// Each fist glows with its gauntlet's element (its wrist infusion): a few motes and a faint light in the element's colour,
/// nothing on a plain one. Right fist is the primary gauntlet, left the secondary, as in PlayerCombat.
/// </summary>
public class InfusionHandGlow : MonoBehaviour
{
    [SerializeField] private GameObject glowPrefab;

    private PlayerStatsManager _stats;
    private Animator _animator;
    private GameObject _left, _right;

    private void Awake()
    {
        _stats = GetComponent<PlayerStatsManager>();
        _animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (_stats != null) _stats.OnStatsCalculated += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        if (_stats != null) _stats.OnStatsCalculated -= Refresh;
    }

    private void Refresh()
    {
        if (_stats == null || _animator == null || glowPrefab == null) return;
        _right = Show(_right, HumanBodyBones.RightHand, _stats.PrimaryGauntlet);
        _left = Show(_left, HumanBodyBones.LeftHand, _stats.SecondaryGauntlet);
    }

    private GameObject Show(GameObject glow, HumanBodyBones bone, RunTimeGauntlet gauntlet)
    {
        ElementType element = gauntlet != null ? gauntlet.Element : ElementType.Physical;
        if (element == ElementType.Physical)
        {
            if (glow != null) glow.SetActive(false);
            return glow;
        }

        if (glow == null)
        {
            // The rig's bones are scaled x50: undo that, and sit on the knuckles rather than the wrist.
            Transform hand = _animator.GetBoneTransform(bone);
            Transform knuckle = _animator.GetBoneTransform(bone == HumanBodyBones.RightHand ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            glow = Instantiate(glowPrefab, hand, false);
            glow.transform.localScale = Vector3.one / hand.lossyScale.x;
            if (knuckle != null) glow.transform.position = Vector3.Lerp(hand.position, knuckle.position, 0.7f);
        }
        Color colour = PlayerBow.Colour(element);
        foreach (ParticleSystem ps in glow.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.startColor = colour;
        }
        foreach (Light light in glow.GetComponentsInChildren<Light>(true)) light.color = colour;
        glow.SetActive(true);
        return glow;
    }
}
