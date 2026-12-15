using System.Collections.Generic;
using UnityEngine;

namespace QHop
{
    // A runner must never share a solver constraint (including swept CCD)
    // with a fallen horse. Only its kinematic copies can touch that layer.
    internal sealed class HorseFallContacts
    {
        const int FallenLayer = 29; // Reserved for the non-rendered horse physics bones.
        const int FallenMask = 1 << FallenLayer;
        const float ActivationRange = 6f;
        readonly List<Collider> bones;
        Rigidbody[] copies;
        GameObject root;

        internal HorseFallContacts(List<Collider> bones)
        {
            this.bones = bones;
            SetFallen(false);
        }

        internal void SetFallen(bool fallen)
        {
            Disable();
            foreach (var bone in bones)
            {
                bone.gameObject.layer = fallen ? FallenLayer : 0;
                bone.excludeLayers = fallen ? 0 : FallenMask;
            }
        }

        internal void Disable()
        {
            if (root && root.activeSelf) root.SetActive(false);
        }

        internal void Step(HorseActor runner, IReadOnlyList<HorseActor> horses)
        {
            for (int index = 0; index < horses.Count; index++)
            {
                var other = horses[index];
                if (!other.PassiveFall ||
                    (other.Torso.position-runner.Torso.position).sqrMagnitude > ActivationRange * ActivationRange)
                    continue;
                if (!root) CreateCopies(runner);
                bool starting = !root.activeSelf;
                if (starting) root.SetActive(true);
                for (int i = 0; i < copies.Length; i++)
                {
                    // Sweep the actual last physics step. Moving a kinematic
                    // body gives PhysX contact velocity, including hoof swing.
                    var source = runner.bodies[i];
                    if (starting)
                    {
                        copies[i].position = source.position;
                        copies[i].rotation = source.rotation;
                    }
                    copies[i].MovePosition(source.position);
                    copies[i].MoveRotation(source.rotation);
                }
                return;
            }
            Disable();
        }

        void CreateCopies(HorseActor runner)
        {
            root = new GameObject("Fallen horse contacts");
            root.transform.SetParent(runner.transform, false);
            root.SetActive(false);
            copies = new Rigidbody[bones.Count];
            for (int i = 0; i < bones.Count; i++)
            {
                var bone = bones[i];
                var go = new GameObject(bone.name) { layer = 2 }; // Ignore Raycast
                go.transform.SetParent(root.transform, false);
                var body = copies[i] = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.excludeLayers = ~FallenMask;
                if (bone is BoxCollider box)
                {
                    var copy = go.AddComponent<BoxCollider>();
                    copy.center = box.center;
                    copy.size = box.size;
                }
                else
                {
                    var capsule = (CapsuleCollider)bone;
                    var copy = go.AddComponent<CapsuleCollider>();
                    copy.center = capsule.center;
                    copy.radius = capsule.radius;
                    copy.height = capsule.height;
                    copy.direction = capsule.direction;
                }
                go.GetComponent<Collider>().sharedMaterial = bone.sharedMaterial;
            }
        }
    }
}
