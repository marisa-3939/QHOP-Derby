using TMPro;
using UnityEngine;

namespace QHop.Sky
{
    // A visual child of the same transform that drives the back. Nothing on
    // the rider participates in the horse's rigidbody or contact simulation.
    public sealed class SkyRider : MonoBehaviour
    {
        // HorseGame, in metres from the Chest/Pelvis midpoint. The flat part
        // of the back starts ahead of the midpoint, about 0.16 m above it.
        internal static readonly Vector3 SeatOffset = new Vector3(0f, .215f, .37f);
        const float RegripSeconds = .8f;
        const float ArmLength = .30f;
        const float RestPitch = 8f;

        public float gripForce = 900f;
        public Vector2 waitRange = new Vector2(1.5f, 3.5f);
        public Transform SeatBody => transform;
        public bool Loose => remaining[0] > 0f || remaining[1] > 0f;
        public bool Restoring => Returning(0) || Returning(1);

        readonly Transform[] sleeves = new Transform[4];
        readonly float[] remaining = new float[2];
        readonly float[] release = new float[2];
        Vector3 capsuleSize;
        Transform waist;
        Vector2 lean, leanVelocity;
        System.Random random;

        internal static SkyRider Setup(Transform mount, Vector3 torsoCenter, SkyDerby game, int index)
        {
            var seat = Instantiate(game.jockey, mount, false).transform;
            seat.name = "Rider " + (index + 1);
            seat.localPosition = torsoCenter + SeatOffset;
            var rider = seat.gameObject.AddComponent<SkyRider>();
            rider.random = new System.Random(game.scenerySeed + index * 391);
            rider.Dress(game.silks[DerbyFeed.Colour(index)], game.skin, DerbyFeed.Number(index));
            rider.ResetPose();
            return rider;
        }

        void Dress(Material fabric, Material skin, int number)
        {
            // Keep the FBX axis conversion on the mesh, below a Unity-space pivot.
            waist = new GameObject("Waist").transform;
            waist.SetParent(transform, false);
            var upper = transform.Find("UpperBody");
            upper.SetParent(waist, false);
            var shirt = upper.GetComponent<MeshRenderer>();
            var materials = shirt.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i].name.StartsWith("Silk")) materials[i] = fabric;
            shirt.sharedMaterials = materials;
            GooglyEye.AttachRider(waist);

            var label = new GameObject("Rider number").AddComponent<TextMeshPro>();
            label.transform.SetParent(waist, false);
            label.transform.localPosition = new Vector3(0f, .32f, -.146f);
            label.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            label.rectTransform.sizeDelta = new Vector2(.5f, .5f);
            label.text = number.ToString();
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = 4f;

            // Use the mesh alone. Creating capsule colliders under the torso
            // even temporarily would change the horse's compound collider.
            var capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            capsuleSize = capsule.bounds.size;
            for (int i = 0; i < sleeves.Length; i++)
            {
                var limb = new GameObject(i % 2 == 0 ? "Sleeve" : "Forearm");
                sleeves[i] = limb.transform;
                limb.transform.SetParent(transform, false);
                limb.AddComponent<MeshFilter>().sharedMesh = capsule;
                limb.AddComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? fabric : skin;
            }
        }

        bool Returning(int hand) => remaining[hand] > 0f && remaining[hand] <= RegripSeconds;

        public void ApplyImpact(Vector3 impulse, int hand)
        {
            var local = transform.InverseTransformDirection(impulse);
            leanVelocity += Vector2.ClampMagnitude(new Vector2(local.z, -local.x) * 8f, 260f);
            if (impulse.magnitude <= gripForce * Time.fixedDeltaTime) return;
            remaining[Mathf.Clamp(hand, 0, 1)] = RegripSeconds +
                Mathf.Lerp(waitRange.x, waitRange.y, (float)random.NextDouble());
        }

        public void ResetPose()
        {
            lean = new Vector2(RestPitch, 0f);
            leanVelocity = Vector2.zero;
            for (int i = 0; i < 2; i++) remaining[i] = release[i] = 0f;
            Pose();
        }

        public void Tick(float dt, float speed)
        {
            if (dt <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                remaining[i] = Mathf.Max(0f, remaining[i] - dt);
                release[i] = remaining[i] > RegripSeconds
                    ? Mathf.MoveTowards(release[i], 1f, dt * 5f)
                    : Mathf.SmoothStep(0f, 1f, remaining[i] / RegripSeconds);
            }
            // Absorb pitch and roll at the waist, never at the seat. All angles
            // are relative to the horse, including when it rolls over.
            var up = transform.InverseTransformDirection(Vector3.up);
            float pitch = RestPitch + Mathf.Clamp(speed * 2f, 0f, 14f) + Mathf.Clamp(up.z * 22f, -6f, 6f);
            float roll = Mathf.Clamp(-up.x * 22f, -7f, 7f) + (release[0] - release[1]) * 9f;
            lean = Vector2.SmoothDamp(lean, new Vector2(pitch, roll), ref leanVelocity, .14f, 140f, dt);
            lean.x = Mathf.Clamp(lean.x, 0f, 30f);
            lean.y = Mathf.Clamp(lean.y, -18f, 18f);
            Pose();
        }

        void Pose()
        {
            waist.localRotation = Quaternion.Euler(lean.x, 0f, lean.y);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                var shoulder = waist.localRotation * new Vector3(side * .19f, .48f, 0f);
                var grip = new Vector3(side * .18f, .17f, .46f);
                var loose = shoulder + new Vector3(side * .30f, -.43f, .08f);
                var hand = Vector3.Lerp(grip, loose, release[i]);
                // Equal length links bend down and outward as the shoulders
                // come closer to the fixed grips.
                var half = (hand - shoulder) * .5f;
                var bend = Vector3.ProjectOnPlane(new Vector3(side * .6f, -1f, -.5f), half).normalized;
                var elbow = shoulder + half + bend * Mathf.Sqrt(Mathf.Max(0f, ArmLength * ArmLength - half.sqrMagnitude));
                Segment(sleeves[2 * i], shoulder, elbow, .085f);
                Segment(sleeves[2 * i + 1], elbow, hand, .06f);
            }
        }

        void Segment(Transform limb, Vector3 a, Vector3 b, float radius)
        {
            limb.localPosition = (a + b) * .5f;
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            limb.localScale = new Vector3(radius * 2f / capsuleSize.x,
                ((b - a).magnitude + radius * .5f) / capsuleSize.y, radius * 2f / capsuleSize.z);
        }
    }
}
