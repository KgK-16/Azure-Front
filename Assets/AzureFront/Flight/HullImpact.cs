using UnityEngine;

namespace AzureFront.Flight
{
    // Attach only to simulated bodies. See Docs/Decisions/Flight.md.
    public sealed class HullImpact : MonoBehaviour
    {
        internal SpearFlight ship;

        void OnCollisionEnter(Collision collision)
        {
            if (ship == null || ship.SampledState.hullHp <= 0) return;
            float speed = 0;
            for (int i = 0; i < collision.contactCount; i++)
            {
                var contact = collision.GetContact(i);
                speed = Mathf.Max(speed, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)));
            }
            if (speed > 4) ship.Hit(Mathf.RoundToInt(3 * (speed - 4) * (speed - 4)), -1);
        }
    }
}
