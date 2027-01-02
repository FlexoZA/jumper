using UnityEngine;

public enum AbilityKind { Shot, Charged, Barrage, Pound }

/// <summary>
/// What somebody was hit with, and everything that is needed to do the same thing to somebody else.
/// Attacks hand it to Health together with the hit. Pyro uses it to cast an ability back (see PyroCastBack).
/// </summary>
public class Ability
{
    public AbilityKind kind;
    /// <summary>One of these is filled in, depending on the ability. The ball is the one that hit him, just before it disappears.</summary>
    public Fireball ball;
    public LightningBolt bolt;
    public LightningBeam[] beams;
    public GroundPound pound;
    /// <summary>For lightning. A ball and a ground pound have their own. For beams it is the damage of each beam per second.</summary>
    public float damage, knockback;
}
