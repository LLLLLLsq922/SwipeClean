using System;

namespace SwipeClean.Cleaning
{
    /// <summary>Dry microfiber behavior for the tutorial's lightly deposited oil.</summary>
    public sealed class ClothWipeProfile
    {
        public static readonly ClothWipeProfile TutorialOil = new ClothWipeProfile(0.062f, 0.078f, 5.6f, 0.62f, 1.25f);

        public float MinimumRadiusUv { get; }
        private readonly float _maximumRadiusUv;
        private readonly float _slowStrength;
        private readonly float _fastMultiplier;
        private readonly float _firmMultiplier;

        private ClothWipeProfile(float minimumRadiusUv, float maximumRadiusUv, float slowStrength,
            float fastMultiplier, float firmMultiplier)
        {
            MinimumRadiusUv = minimumRadiusUv;
            _maximumRadiusUv = maximumRadiusUv;
            _slowStrength = slowStrength;
            _fastMultiplier = fastMultiplier;
            _firmMultiplier = firmMultiplier;
        }

        public (float RadiusUv, float StrengthPerSecond) Resolve(float speed01, float pressure01)
        {
            var speed = Math.Clamp(speed01, 0f, 1f);
            var pressure = Math.Clamp(pressure01, 0f, 1f);
            var radius = MinimumRadiusUv + (_maximumRadiusUv - MinimumRadiusUv) * pressure;
            var speedMultiplier = 1f + (_fastMultiplier - 1f) * speed;
            var pressureMultiplier = 1f + (_firmMultiplier - 1f) * pressure;
            return (radius, _slowStrength * speedMultiplier * pressureMultiplier);
        }
    }
}
