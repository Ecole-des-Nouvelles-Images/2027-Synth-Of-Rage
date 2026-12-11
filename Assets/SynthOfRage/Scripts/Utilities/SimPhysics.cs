namespace SynthOfRage.Scripts.Utilities
{
    /// <summary>
    /// Centralized simulation physics properties and calculations shared by all units.
    /// Entity-specific values, such as velocity, remain owned by each UnitBase instance.
    /// </summary>
    public static class SimPhysics
    {
        // Global physics properties
        public const float GlobalGravityForce = -200f;
        public const float GroundedVerticalSpeed = -2f;

        /// <summary>
        /// Updates an entity's vertical velocity using global gravity.
        /// The caller owns the velocity and decides when gravity is applied.
        /// </summary>
        public static float ApplyGravity(
            float verticalVelocity,
            bool isGrounded,
            float deltaTime)
        {
            if (deltaTime <= 0f)
                return verticalVelocity;

            if (isGrounded && verticalVelocity < 0f)
                verticalVelocity = GroundedVerticalSpeed;

            verticalVelocity += GlobalGravityForce * deltaTime;

            return verticalVelocity;
        }
    }
}
