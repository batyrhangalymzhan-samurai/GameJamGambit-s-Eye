using System;
using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Parameterized movement feel ("juice"), tile spring/ripple, camera shake/slow-mo,
    /// fooled-streak pitch escalation, courage boost, and placeholder audio timings.
    /// Completely art-style independent so every duration and intensity can be tuned in Inspector.
    /// </summary>
    [Serializable]
    public sealed class JuiceSettings
    {
        [Header("1. Jump: Anticipation Crouch, Hang-Time Arc & Landing Rebound")]
        [Range(0.02f, 0.12f)] public float crouchDuration = 0.06f;
        [Range(0.05f, 0.45f)] public float crouchSquash = 0.26f;
        [Range(0f, 18f)]      public float crouchLeanDeg = 8f;
        [Range(0.5f, 2.0f)]   public float jumpArcHeight = 1.24f;
        [Range(0f, 0.70f)]    public float apexHangStrength = 0.44f;
        [Range(0.45f, 1.2f)]  public float apexPlateauPower = 0.76f;
        [Range(0f, 0.35f)]    public float airStretch = 0.17f;
        [Range(0f, 20f)]      public float airTiltDeg = 10f;

        [Header("1b. Landing Squash & Elastic Rebound")]
        [Range(0.08f, 0.40f)] public float landBounceDuration = 0.22f;
        [Range(0.05f, 0.42f)] public float landSquashDepth = 0.27f;
        [Range(0f, 0.28f)]    public float landReboundStretch = 0.13f;
        [Range(0f, 0.18f)]    public float landReboundHop = 0.085f;

        [Header("2. Tile Impact: Spring Dip, Neighbor Ripple & 3D Sparks")]
        [Range(0f, 0.20f)]    public float plainTileDipDepth = 0.065f;
        [Range(0.04f, 0.35f)] public float markTileDipDepth = 0.17f;
        [Range(0.06f, 0.40f)] public float fooledTileDipDepth = 0.22f;
        [Range(0.15f, 0.65f)] public float tileSpringDuration = 0.36f;
        [Range(0.5f, 2.5f)]   public float tileSpringCycles = 1.35f;
        [Range(1.5f, 8.0f)]   public float tileSpringDamping = 4.2f;
        [Range(1.0f, 3.0f)]   public float rippleRadius = 2.15f;
        [Range(0f, 1.0f)]     public float rippleStrength = 0.52f;
        [Range(0.01f, 0.12f)] public float rippleWaveDelayPerMeter = 0.048f;
        [Range(4, 16)]        public int markSparkCount = 10;
        [Range(6, 16)]        public int fooledSparkCount = 14;
        [Range(1.0f, 7.0f)]   public float sparkSpeed = 3.6f;
        [Range(3.0f, 18.0f)]  public float sparkGravity = 10.2f;
        [Range(0.18f, 0.80f)] public float sparkLifetime = 0.44f;

        [Header("3. Mimic Bite & Impact: Screen Shake & Micro Slow-Motion")]
        [Range(0.08f, 0.50f)] public float biteSlowDuration = 0.26f;
        [Range(0.10f, 0.70f)] public float biteSlowScale = 0.30f;
        [Range(0.08f, 0.50f)] public float bluffSlowDuration = 0.24f;
        [Range(0.15f, 0.75f)] public float bluffSlowScale = 0.35f;
        [Range(0.08f, 0.45f)] public float biteShakeDuration = 0.24f;
        [Range(0.04f, 0.38f)] public float biteShakeAmplitude = 0.19f;
        [Range(0f, 4.5f)]     public float biteShakeRollDeg = 1.8f;
        [Range(15f, 70f)]     public float biteShakeFrequency = 44f;
        [Range(0.05f, 0.30f)] public float bluffShakeDuration = 0.15f;
        [Range(0.02f, 0.20f)] public float bluffShakeAmplitude = 0.085f;
        [Range(0.03f, 0.16f)] public float landShakeDuration = 0.075f;
        [Range(0f, 0.10f)]    public float landShakeAmplitude = 0.032f;

        [Header("4. Fooled Streak Pitch & Courage Surge")]
        [Range(0.5f, 3.0f)]   public float fooledPitchStepSemitones = 2.0f; // 2 semitones = 1 musical tone higher per fool
        [Range(4f, 24f)]      public float maxFooledPitchSemitones = 12.0f;
        [Range(0.20f, 1.20f)] public float courageBoostDuration = 0.55f;
        [Range(1.05f, 1.65f)] public float courageBoostScale = 1.34f;
        [Range(0.15f, 0.70f)] public float courageFlashDuration = 0.36f;
        [Range(0.10f, 0.65f)] public float courageFlashAlpha = 0.38f;

        [Header("5. Placeholder Synced Audio (Click / Thud / Chime / Bite / Courage)")]
        public bool useProceduralPlaceholders = true;
        [Range(0f, 1f)]       public float clickVolume = 0.68f;
        [Range(0f, 1f)]       public float thudVolume = 0.76f;
        [Range(0f, 1f)]       public float chimeVolume = 0.74f;
        [Range(0f, 1f)]       public float biteVolume = 0.88f;
        [Range(0f, 1f)]       public float courageVolume = 0.82f;
        [Range(330f, 1046f)]  public float baseChimeHz = 659.25f; // E5

        public static JuiceSettings CreateDefault() => new JuiceSettings();
    }
}
