using System.Collections.Generic;
using UnityEngine;

namespace QHop
{
    // Sample the final pose after HorseActor has copied the physics rig to the skin.
    [DefaultExecutionOrder(500)]
    public sealed class GooglyEye : MonoBehaviour
    {
        static readonly int Pupil = Shader.PropertyToID("_Pupil");
        static Material shell;
        static Mesh shellMesh;
        MeshRenderer lens;
        Rigidbody source;
        MaterialPropertyBlock properties;
        Vector3 lastPosition, lastVelocity;
        Vector2 offset, velocity;
        double lastTime;
        int samples;
        float radius, response;

        // HorseGame is facing +Z here, before the spawn rotation and hoof alignment.
        public static void AttachHorse(Transform head, Vector3 scale, float bulk, Rigidbody body = null)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 delta = Vector3.Scale(scale, new Vector3(side * .147f * bulk, -.036f, .105f));
                Attach(head, head.position + delta, Quaternion.Euler(-12, side * 48, 0), .079f * scale.y, side, body);
            }
        }

        public static void AttachRider(Transform seat)
        {
            for (int side = -1; side <= 1; side += 2)
                Attach(seat, seat.TransformPoint(side * .069f, .764f, .124f),
                    seat.rotation * Quaternion.Euler(0, side * 16, 0), .067f, side, seat.GetComponent<Rigidbody>());
        }

        static void Attach(Transform anchor, Vector3 center, Quaternion rotation, float size, int side, Rigidbody body)
        {
            if (!shell)
                shell = new Material(Resources.Load<Shader>("GooglyEye")) { hideFlags = HideFlags.HideAndDontSave };
            var go = new GameObject(side < 0 ? "Left googly eye" : "Right googly eye");
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = new Vector3(1, 1, .58f) * size;
            go.transform.SetParent(anchor, true);
            if (!shellMesh) shellMesh = BuildShell();
            go.AddComponent<MeshFilter>().sharedMesh = shellMesh;
            var eye = go.AddComponent<GooglyEye>();
            eye.lens = go.AddComponent<MeshRenderer>();
            eye.lens.sharedMaterial = shell;
            eye.lens.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            eye.properties = new MaterialPropertyBlock();
            eye.radius = size;
            eye.source = body;
            eye.response = .32f + side * .035f;
            eye.offset = Vector2.down * .43f;
            eye.Draw();
        }

        static Mesh BuildShell()
        {
            const int sides = 10;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var colors = new List<Color32>();
            void Triangle(Vector3 a, Vector3 b, Vector3 c, bool white)
            {
                if (a==b || b==c || c==a) return;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                for (int k=0; k<3; k++)
                {
                    indices.Add(indices.Count);
                    colors.Add(new Color32(255,255,255,white?(byte)255:(byte)0));
                }
            }
            Vector3 At(int index,float r,float z,float turn)
            {
                float angle = (index+turn)*2*Mathf.PI/sides;
                return new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,z);
            }
            void Strip(float r,float z,float turn,float outer,float depth,float next,bool white)
            {
                for(int j=0;j<sides;j++)
                {
                    var a=At(j,r,z,turn); var b=At(j+1,r,z,turn);
                    var c=At(j,outer,depth,next); var d=At(j+1,outer,depth,next);
                    Triangle(a,c,d,white); Triangle(a,d,b,white);
                }
            }
            Strip(0,1,0,.61f,.80f,.5f,true);
            Strip(.61f,.80f,.5f,.94f,.36f,0,true);
            Strip(.94f,.36f,0,1,0,0,false);
            Strip(1,0,0,.76f,-.63f,0,false);
            Strip(.76f,-.63f,0,0,-1,0,false);
            var mesh = new Mesh {name="Faceted eye", hideFlags=HideFlags.HideAndDontSave};
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        void OnEnable() => samples = 0;

        void LateUpdate()
        {
            double now = Time.fixedTimeAsDouble;
            float dt = (float)(now - lastTime);
            if (samples > 0 && dt <= 0) return;
            Vector3 travel = transform.position - lastPosition;
            lastPosition = transform.position;
            lastTime = now;
            if (samples == 0 || dt > .15f || travel.magnitude > 1f + 30f * dt)
            {
                samples = 1;
                velocity = Vector2.zero;
                return;
            }
            // Point velocity includes angular motion. Preview horses only have a transform.
            Vector3 speed = source && !source.isKinematic ? source.GetPointVelocity(transform.position) : travel / dt;
            Vector3 acceleration = samples == 1 ? Vector3.zero : (speed - lastVelocity) / dt;
            lastVelocity = speed;
            samples = 2;
            Vector2 force = transform.InverseTransformDirection(Physics.gravity - acceleration);
            Step(Vector2.ClampMagnitude(force, 55f) * (response / radius), dt);
            Draw();
        }

        // In eye radii. Only the outward velocity bounces, so the pupil can roll along the rim.
        void Step(Vector2 force, float dt)
        {
            int count = Mathf.CeilToInt(dt * 120);
            float h = dt / count;
            for (int i = 0; i < count; i++)
            {
                velocity = (velocity + force * h) / (1 + 5f * h);
                offset += velocity * h;
                if (offset.sqrMagnitude <= .43f * .43f) continue;
                Vector2 normal = offset.normalized;
                offset = normal * .43f;
                float outward = Vector2.Dot(velocity, normal);
                if (outward > 0) velocity -= normal * outward * (outward > .8f ? 1.58f : 1f);
            }
        }

        void Draw()
        {
            properties.SetVector(Pupil, new Vector4(offset.x, offset.y, 0, 0));
            lens.SetPropertyBlock(properties);
        }
    }
}
