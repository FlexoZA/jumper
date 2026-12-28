using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Turns the rival into the hero that the player did not choose: his looks, and everything his attacks need.</summary>
[DefaultExecutionOrder(-100)] // before RivalController starts
public class RivalHero : MonoBehaviour
{
    [Serializable]
    public class Kit
    {
        [Header("Looks")]
        public Mesh mesh;
        public Material[] materials;
        public Color healthBarColor;

        [Header("Attacks")]
        [Tooltip("Leave these two empty for a lightning bolt and beams.")]
        public Fireball fireball;
        public Fireball smallFireball;
        [Tooltip("Sparks or flames around his hands while he charges up.")]
        public ParticleSystem rightHand, leftHand;
        public AudioSource chargeSound, barrageSound;

        [Header("Ground pound")]
        public PoundMarker marker;
        public GameObject blast;
        public ParticleSystem trail;
    }

    public Kit fire, lightning;

    [Header("References")]
    public SkinnedMeshRenderer body;
    public RivalController controller;
    public GroundPound pound;
    public Image healthBar;

    public HeroKind Current { get; private set; }

    void Awake() => Use(HeroSelect.Other(HeroSelect.Picked ?? HeroKind.Fire));

    public void Use(HeroKind hero)
    {
        Current = hero;
        Kit kit = hero == HeroKind.Fire ? fire : lightning;

        body.sharedMesh = kit.mesh;
        body.sharedMaterials = kit.materials;
        healthBar.color = kit.healthBarColor;

        controller.fireballPrefab = kit.fireball;
        controller.smallFireballPrefab = kit.smallFireball;
        controller.chargeSparks = kit.rightHand;
        controller.leftSparks = kit.leftHand;
        controller.chargeSound = kit.chargeSound;
        controller.beamSound = kit.barrageSound;

        pound.markerPrefab = kit.marker;
        pound.blastPrefab = kit.blast;
        pound.trail = kit.trail;
    }
}
