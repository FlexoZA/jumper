using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Turns the player into the fire hero or the lightning hero: his looks, and everything his attacks need.
/// The moves themselves are the same for both. HeroSelect tells it which one it is.
/// </summary>
[DefaultExecutionOrder(-100)] // before the attacks get ready
public class PlayerHero : MonoBehaviour
{
    [Serializable]
    public class Kit
    {
        [Header("Looks")]
        public Mesh mesh;
        public Material[] materials;
        [Tooltip("Colour of the attack pictures on screen.")]
        public Color pictureColor;

        [Header("Attack")]
        [Tooltip("A lightning bolt that hits straight away. Leave empty to throw fireballs.")]
        public LightningBolt bolt;
        public float attackCooldown;

        [Header("Barrage")]
        public ParticleSystem[] handEffects;
        [Tooltip("Two beams, left and right. Leave empty for a stream of small fireballs.")]
        public LightningBeam[] beams;
        public AudioSource barrageSound;

        [Header("Charged shot")]
        public Fireball chargedShot;
        public Transform heldBall;
        public Light heldGlow;
        public ParticleSystem gathering, fullFlash;
        public AudioSource chargeSound;
        public SoundSet throwSound;
        public Color ringColor, fullRingColor;

        [Header("Ground pound")]
        public PoundMarker marker;
        public GameObject blast;
        public ParticleSystem trail;
    }

    public Kit fire, lightning;

    [Header("References")]
    public SkinnedMeshRenderer body;
    public FireballShooter shooter;
    public FireBarrage barrage;
    public ChargedShot charged;
    public GroundPound pound;
    public Image[] pictures;

    public HeroKind Current { get; private set; }

    void Awake() => Use(HeroSelect.Picked ?? HeroKind.Fire);

    public void Use(HeroKind hero)
    {
        Current = hero;
        Kit kit = hero == HeroKind.Fire ? fire : lightning;

        body.sharedMesh = kit.mesh;
        body.sharedMaterials = kit.materials;
        foreach (Image picture in pictures) picture.color = kit.pictureColor;

        shooter.boltPrefab = kit.bolt;
        shooter.cooldown = kit.attackCooldown;

        barrage.handFlames = kit.handEffects;
        barrage.beams = kit.beams;
        barrage.streamSound = kit.barrageSound;
        barrage.GetReady();

        charged.fireballPrefab = kit.chargedShot;
        charged.heldBall = kit.heldBall;
        charged.heldGlow = kit.heldGlow;
        charged.gathering = kit.gathering;
        charged.fullFlash = kit.fullFlash;
        charged.chargeSound = kit.chargeSound;
        charged.throwSound = kit.throwSound;
        charged.ringColor = kit.ringColor;
        charged.fullRingColor = kit.fullRingColor;
        charged.GetReady();

        pound.markerPrefab = kit.marker;
        pound.blastPrefab = kit.blast;
        pound.trail = kit.trail;
    }
}
