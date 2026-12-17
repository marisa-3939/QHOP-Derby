using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace QHop
{
    public sealed class HorseActor : MonoBehaviour
    {
        sealed class FollowBone
        {
            public Transform bone;
            public Rigidbody body;
            public Vector3 positionOffset;
            public Quaternion rotationOffset;
        }

        sealed class MotorJoint
        {
            public ConfigurableJoint joint;
            public HorseJointDescriptor descriptor;
            public int angleIndex,strengthIndex;
            public bool root,back;
        }

        public int Id { get; private set; }
        public HorseConfig Config { get; private set; }
        public string PhysicsMassProfile { get; private set; }
        public HorseCondition Condition { get; private set; }
        public Rigidbody Torso { get; private set; }
        public string ControllerName => controller.DisplayName;
        public event Action<HorseEvent> EventRaised;
        internal event Action<HorseActor, HorseActor, Vector3, float> HorseImpact;
        HorseFallContacts fallContacts;
        internal bool PassiveFall => !retired && fallContacts != null && Condition == HorseCondition.Fallen;
        internal Vector3 FallPosition => fallPosition;
        internal float GuidanceOffset { get; set; }
        internal HorseGroundSurface[] HoofSurfaces { get; } = new HorseGroundSurface[4];
        public readonly List<Rigidbody> bodies = new List<Rigidbody>();
        public readonly List<ConfigurableJoint> allJoints = new List<ConfigurableJoint>();

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<string, Rigidbody> directBodies = new Dictionary<string, Rigidbody>();
        readonly List<FollowBone> follow = new List<FollowBone>();
        public readonly List<HorseJointDescriptor> LegJoints=new List<HorseJointDescriptor>();
        readonly List<MotorJoint> motors = new List<MotorJoint>();
        readonly List<Collider> ownColliders = new List<Collider>();
        readonly Rigidbody[] hooves = new Rigidbody[4];
        readonly float[] legLengths = new float[4];
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        readonly List<Vector3> restOffsets = new List<Vector3>();
        readonly List<Quaternion> restRotations = new List<Quaternion>();
        readonly bool[] hoofContact = new bool[4];
        readonly HashSet<Collider> torsoGroundContacts = new HashSet<Collider>();
        readonly HashSet<Collider>[] hoofGroundContacts = {
            new HashSet<Collider>(), new HashSet<Collider>(),
            new HashSet<Collider>(), new HashSet<Collider>() };
        readonly Collider[] recoveryHits=new Collider[128];
        HorseRigDefinition rig;
        IHorseController controller = new StandingPoseController();
        HorseAction lastAction = new HorseAction();
        Transform visual;
        Mesh uniqueMesh;
        Material uniqueBodyMaterial;
        Material uniqueOutlineMaterial;
        PhysicsMaterial uniqueHoofMaterial;
        float conditionTimer;
        float lastCollisionEvent = -10f;
        float nextSlipEvent;
        bool torsoOnGround;
        float groundContactTimer;
        float restTorsoHeight;
        float restTorsoClearance;
        bool assistRecovery = true;
        bool trainingMode;
        bool retired;
        Vector3 fallPosition;
        int physicsTick;
        public readonly HorseGaitTracker Gait=new HorseGaitTracker();
        public readonly HorseLidar Lidar=new HorseLidar();
        public readonly HorseGaitController Locomotion=new HorseGaitController();
        public readonly HorseContactMeasurement Contacts=new HorseContactMeasurement();
        public readonly float[] AppliedTargetsForMeasurement=new float[16],AppliedVelocitiesForMeasurement=new float[16];
        public readonly Quaternion[] AppliedRelativeRotations = new Quaternion[16];
        public readonly Quaternion[] AppliedJointSpaceRotations = new Quaternion[16];
        public readonly Vector3[] AppliedRelativeAngularVelocities = new Vector3[16];
        public readonly Vector3[] AppliedJointSpaceAngularVelocities = new Vector3[16];
        public readonly float[] AppliedSprings = new float[16], AppliedDampers = new float[16], AppliedForceLimits = new float[16];
        public bool CaptureMechanicalTargets { get; set; }
        public readonly float[] AppliedLegPhase = new float[4], AppliedPlannedSupport = new float[4];
        public float AppliedDesiredYaw { get; private set; }
        public bool AppliedReferenceInitialized {get;private set;}
        public float AppliedTrackingError {get;private set;}
        public HorseRoute Route {get;private set;}
        public float RouteS {get;set;}
        public float RouteSpeed => Route==null?Torso.linearVelocity.z:Vector3.Dot(Torso.linearVelocity,Route.Sample(RouteS).tangent);
        public float ControlAge {get;private set;}
        public Vector3 LocalDirection(Vector3 direction)=>Quaternion.Inverse(Torso.rotation)*direction;
        public Vector3 LocalPoint(Vector3 point)=>Quaternion.Inverse(Torso.rotation)*(point-Torso.position);
        public float GroundHeight {get;private set;}=-.02f;
        public float TorsoClearance => Torso.position.y-GroundHeight;
        public int GaitTask {get;set;}=-1;
        public HorseGaitProgram GaitProgram {get;private set;}
        public HorseUnifiedGait UnifiedGait {get;set;}
        public HorseGaitEvidence GaitEvidence {get;set;}
        internal bool ObserveSprintFlightSupport {get;set;}
        internal bool ObserveRacingStride {get;set;}
        internal bool MeasureRacingStride {get;set;}
        internal bool UseRacingCycleReward {get;set;}
        public void SetGaitPlan(HorseGaitPlan plan)
        {
            GaitProgram=plan==null?null:new HorseGaitProgram(plan);
            GaitProgram?.Apply(this,RouteS);
        }
        public int HorseContactEvents {get;private set;}
        float lastHorseContactTime=-1f;
        public bool ExternalActionMode { get; set; }
        public bool SynchronizeRecoveryAction { get; set; }
        public bool AwaitingRecoveryAction => SynchronizeRecoveryAction && Condition == HorseCondition.Recovering;
        public float FallWaitRemaining => Condition == HorseCondition.Fallen ? Mathf.Max(0f, 3f-conditionTimer) : 0f;
        public bool IsPolicyActive => Condition == HorseCondition.Standing || Condition == HorseCondition.Unstable;
        public IReadOnlyList<float> LastActionValues => lastAction.values;
        public bool[] HoofContact => hoofContact;
        public Rigidbody[] Hooves => hooves;
        public bool TorsoGrounded => torsoOnGround;
        internal bool NonHoofCollisionThisStep { get; private set; }
        internal int NonHoofGroundBodies { get; private set; }
        internal int SelfContactBodies { get; private set; }
        internal void BeginGroundImpulseSample()
        {
            NonHoofCollisionThisStep = false;
            NonHoofGroundBodies = SelfContactBodies = 0;
        }
        public float ConditionTimer => conditionTimer;
        public float RestTorsoHeight => restTorsoHeight;
        public float RestTorsoClearance => restTorsoClearance;
        public float LegLength(int leg) => legLengths[leg];
        public float JointFlexion(int leg,int part)
        {
            return LegJoints[leg*4+part].Measured;
        }
        public float HoofClearance(int leg)
        {
            var hoof=hooves[leg];
            Vector3 position=hoof.position;
            int count=gameObject.scene.GetPhysicsScene().Raycast(position+Vector3.up*2f,
                Vector3.down,groundHits,4f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float ground=float.NegativeInfinity;
            for(int i=0;i<count;i++)
                if(groundHits[i].collider.GetComponentInParent<HorseGroundSurface>()!=null)
                    ground=Mathf.Max(ground,groundHits[i].point.y);
            if(!float.IsFinite(ground))ground=GroundHeight;
            return Mathf.Max(0f,hoof.GetComponent<Collider>().bounds.min.y-ground);
        }

        public void Initialize(int id, HorseConfig config, GameObject horsePrefab, HorseRigDefinition definition,
            Material bodyMaterial, bool allowRecovery, bool training=false,string massProfile=null)
        {
            Quaternion spawnRotation=transform.rotation;Vector3 spawnPosition=transform.position;
            // Build the rig in its canonical frame, then apply the spawn frame
            // once. Bone dimensions, rest axes and joint anchors must not depend
            // on the initial world heading.
            transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            HorseContactEvents=0;lastHorseContactTime=-1f;
            Gait.Reset();
            Locomotion.Reset();Contacts.Reset();ControlAge=0f;
            Id = id;
            Config = config.Copy(); Config.Clamp();
            PhysicsMassProfile=massProfile??HorseMassDistribution.Selected;
            if(!HorseMassDistribution.IsProfile(PhysicsMassProfile))throw new ArgumentException("Unknown per-horse mass profile");
            rig = definition;
            assistRecovery = allowRecovery;
            trainingMode=training;
            Condition = HorseCondition.Standing;
            visual = Instantiate(horsePrefab, transform).transform;
            visual.name = "VisibleHorse";
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one;
            var renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            if (renderer == null) throw new InvalidOperationException("Horse FBX has no skinned mesh.");
            foreach (var bone in renderer.bones)
                if (bone!=null && !bones.ContainsKey(bone.name)) bones[bone.name] = bone;
            if (!bones.ContainsKey("ForeThigh.L") || !bones.ContainsKey("Pelvis"))
                throw new InvalidOperationException("Horse FBX is missing required deform bones.");
            renderer.sharedMesh = Instantiate(renderer.sharedMesh);
            renderer.sharedMesh.name = "HorseMesh_" + id;
            uniqueMesh=renderer.sharedMesh;
            ApplyMuscleMorph(renderer);
            int morph=renderer.sharedMesh.GetBlendShapeIndex(Config.bulk>=1f?"BulkFat":"BulkThin");
            if(morph>=0)renderer.SetBlendShapeWeight(morph,Mathf.Abs(Config.bulk-1f)/.15f*100f);
            var materials = renderer.sharedMaterials;
            materials[0] = Instantiate(bodyMaterial);
            uniqueBodyMaterial=materials[0];
            materials[0].color = new[] { new Color(.64f,.33f,.19f), new Color(.84f,.63f,.35f),
                new Color(.42f,.46f,.54f), new Color(.67f,.43f,.40f) }[id % 4];
            renderer.materials = materials;
            renderer.updateWhenOffscreen = true;
            if(!trainingMode)CreateOutline(renderer,morph);

            foreach (string[] leg in rig.Legs)
            {
                var hip=bones[leg[0]];
                hip.localPosition=new Vector3(hip.localPosition.x*Config.bulk*1.5f,
                    hip.localPosition.y,hip.localPosition.z);
                for (int i = 1; i < leg.Length; i++)
                    bones[leg[i]].localPosition = new Vector3(bones[leg[i]].localPosition.x,
                        bones[leg[i]].localPosition.y * (leg[0].StartsWith("Fore") ? Config.frontLength : Config.backLength),
                        bones[leg[i]].localPosition.z);
            }
            float baseHeight = bones["ForeThigh.L"].position.y - renderer.bounds.min.y;
            float scale = rig.referenceShoulderHeight / Mathf.Max(.01f, baseHeight);
            visual.localScale = new Vector3(scale, scale, scale * Config.bodyLength);
            if ((bones["ForeThigh.L"].position.z - bones["BackThigh.L"].position.z) < 0f)
                visual.localRotation = Quaternion.Euler(0f, 180f, 0f);
            visual.position += Vector3.up * (.025f - renderer.bounds.min.y);
            Vector3 center = (bones["Chest"].position + bones["Pelvis"].position) * .5f;
            visual.position += Vector3.forward * (transform.position.z - center.z);

            CreateBodies(renderer);
            if (!trainingMode) GooglyEye.AttachHorse(bones["Head"], visual.localScale, Config.bulk, directBodies["Head"]);
            AlignHoofSupportPlane();
            float lowestHoof=float.MaxValue;
            foreach(var hoof in hooves)
                lowestHoof=Mathf.Min(lowestHoof,hoof.GetComponent<Collider>().bounds.min.y);
            // Both flat tracks have a top surface at y=-0.02. Place the
            // lowest hoof collider face exactly on that surface.
            float spawnShift=-.02f-lowestHoof;
            foreach(var body in bodies)body.position+=Vector3.up*spawnShift;
            visual.position+=Vector3.up*spawnShift;
            Physics.SyncTransforms();
            restTorsoHeight = Torso.position.y;
            restTorsoClearance = restTorsoHeight - (-.02f);
            foreach (var body in bodies)
            {
                restOffsets.Add(body.position-Torso.position);
                restRotations.Add(body.rotation);
            }
            if(!trainingMode)CreateBoneFollowers();
            else renderer.enabled=false;
            IgnoreSelfOverlap();
            // Establish all targets and caps before the very first physics tick.
            for(int i=HorseAction.AngleCount;i<HorseAction.Size;i++)lastAction.values[i]=.7f;
            ApplyAction(lastAction);
            var spawnPositions=bodies.ConvertAll(body=>body.position);
            var spawnRotations=bodies.ConvertAll(body=>body.rotation);
            Vector3 spawnOrigin=transform.position;
            transform.SetPositionAndRotation(spawnPosition,spawnRotation);
            for(int i=0;i<bodies.Count;i++)
            {
                Vector3 position=spawnPosition+spawnRotation*(spawnPositions[i]-spawnOrigin);
                Quaternion rotation=spawnRotation*spawnRotations[i];
                bodies[i].position=position;bodies[i].rotation=rotation;
                bodies[i].transform.SetPositionAndRotation(position,rotation);
            }
            Physics.SyncTransforms();
            GroundHeight=spawnPosition.y-.02f;
            Lidar.Reset(this);
        }

        void CreateOutline(SkinnedMeshRenderer source,int activeMorph)
        {
            Shader shader=Shader.Find("QHOP/Outline");
            if(shader==null)return;
            uniqueOutlineMaterial=new Material(shader);
            var go=new GameObject("Soft Ink Outline");
            go.transform.SetParent(source.transform,false);
            var target=go.AddComponent<SkinnedMeshRenderer>();
            target.sharedMesh=source.sharedMesh;
            target.bones=source.bones;
            target.rootBone=source.rootBone;
            target.sharedMaterial=uniqueOutlineMaterial;
            target.updateWhenOffscreen=true;
            target.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            if(activeMorph>=0)target.SetBlendShapeWeight(activeMorph,source.GetBlendShapeWeight(activeMorph));
        }

        void ApplyMuscleMorph(SkinnedMeshRenderer renderer)
        {
            Mesh mesh=renderer.sharedMesh;
            Vector3[] vertices=mesh.vertices;
            BoneWeight[] weights=mesh.boneWeights;
            Transform[] skinBones=renderer.bones;
            if(weights.Length!=vertices.Length || skinBones.Length==0)return;
            float[] boneX=new float[skinBones.Length];
            int[] boneClass=new int[skinBones.Length];
            for(int i=0;i<skinBones.Length;i++)
            {
                boneX[i]=renderer.transform.InverseTransformPoint(skinBones[i].position).x;
                boneClass[i]=skinBones[i].name.StartsWith("Fore")?1:skinBones[i].name.StartsWith("Back")?2:0;
            }
            for(int i=0;i<vertices.Length;i++)
            {
                BoneWeight w=weights[i];
                int[] indices={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};
                float[] influences={w.weight0,w.weight1,w.weight2,w.weight3};
                float center=0f, strength=0f, total=0f;
                for(int k=0;k<4;k++)
                {
                    int index=indices[k];
                    if(index<0 || index>=skinBones.Length || boneClass[index]==0)continue;
                    center+=boneX[index]*influences[k];
                    strength+=(boneClass[index]==1?Config.frontStrength:Config.backStrength)*influences[k];
                    total+=influences[k];
                }
                if(total<=.01f)continue;
                center/=total;strength/=total;
                vertices[i].x+=(vertices[i].x-center)*(strength-1f)*.12f*total;
            }
            mesh.vertices=vertices;mesh.RecalculateBounds();
        }

        Rigidbody NewBody(string name, Vector3 center, Quaternion rotation, float massFraction,
            float radius, float length, bool box = false)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            go.transform.rotation = rotation;
            go.transform.SetParent(transform, true);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = Config.massKg * massFraction;
            rb.linearDamping=.05f;
            rb.angularDamping=box?1.5f:.4f;
            rb.interpolation = trainingMode?RigidbodyInterpolation.None:RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = 64;
            rb.solverVelocityIterations = 16;
            rb.maxAngularVelocity = 15f;
            if (box)
            {
                var collider = go.AddComponent<BoxCollider>();
                collider.size = new Vector3(radius * 2f, .65f * Config.bulk, length);
                ownColliders.Add(collider);
            }
            else
            {
                var collider = go.AddComponent<CapsuleCollider>();
                collider.direction = 1;
                collider.radius = radius;
                collider.height = Mathf.Max(length, radius * 2.05f);
                ownColliders.Add(collider);
            }
            go.AddComponent<HorseContactRelay>().Owner = this;
            bodies.Add(rb);
            return rb;
        }

        void AlignHoofSupportPlane()
        {
            // Different front/rear lengths need a different whole-body ground pose.
            // Rotate the assembly rigidly: joint rest rotations and limits stay unchanged.
            var center=Torso.position;var positions=new Vector3[bodies.Count];var rotations=new Quaternion[bodies.Count];
            for(int i=0;i<bodies.Count;i++){positions[i]=bodies[i].position;rotations[i]=bodies[i].rotation;}
            float lo=-30f,hi=30f,angle=0f;var visualPosition=visual.position;var visualRotation=visual.rotation;
            for(int iteration=0;iteration<18;iteration++)
            {
                angle=(lo+hi)*.5f;var rotation=Quaternion.AngleAxis(angle,Vector3.right);
                for(int i=0;i<bodies.Count;i++)
                {bodies[i].position=center+rotation*(positions[i]-center);bodies[i].rotation=rotation*rotations[i];}
                Physics.SyncTransforms();
                float front=(hooves[0].GetComponent<Collider>().bounds.min.y+hooves[1].GetComponent<Collider>().bounds.min.y)*.5f;
                float back=(hooves[2].GetComponent<Collider>().bounds.min.y+hooves[3].GetComponent<Collider>().bounds.min.y)*.5f;
                if(front>back)lo=angle;else hi=angle;
            }
            var final=Quaternion.AngleAxis(angle,Vector3.right);
            visual.position=center+final*(visualPosition-center);visual.rotation=final*visualRotation;
        }

        void CreateBodies(SkinnedMeshRenderer renderer)
        {
            Vector3 hip = bones["Pelvis"].position, chest = bones["Chest"].position;
            Vector3 bodyCenter = (hip + chest) * .5f;
            float bodyLength = Mathf.Abs(chest.z - hip.z) + .8f;
            Torso = NewBody("Torso", bodyCenter, Quaternion.identity, HorseMassDistribution.TorsoFraction(PhysicsMassProfile), .34f * Config.bulk, bodyLength, true);
            var torsoCollider = Torso.GetComponent<BoxCollider>();
            torsoCollider.center = new Vector3(0f, .08f, 0f);
            Torso.centerOfMass=new Vector3(0f,.08f,rig.torsoCenterOfMassForward*Config.bodyLength);
            Torso.ResetInertiaTensor();
            directBodies["Base"] = Torso;
            directBodies["Pelvis"] = Torso;
            directBodies["Chest"] = Torso;

            var neck = CreateLink("Neck", "NeckBase", "UpperNeck", .08f, .16f * Config.bulk);
            var head = CreateLink("Head", "UpperNeck", "Head", .04f, .18f * Config.bulk);
            Connect(neck, Torso, bones["NeckBase"].position, 35f, false);
            Connect(head, neck, bones["UpperNeck"].position, 45f, false);
            directBodies["NeckBase"] = neck;
            directBodies["UpperNeck"] = head;
            directBodies["Head"] = head;

            for (int legId = 0; legId < 4; legId++)
            {
                string[] chain = rig.Legs[legId];
                bool back = legId >= 2;
                Rigidbody previous = Torso;
                float[] portions = { .4f, .25f, .2f, .15f };
                for (int part = 0; part < 4; part++)
                {
                    Vector3 start = bones[chain[part]].position;
                    Vector3 end = bones[chain[part + 1]].position;
                    Vector3 delta = end - start;
                    var rb = NewBody(chain[part], (start + end) * .5f,
                        Quaternion.FromToRotation(Vector3.up, delta.normalized),
                        HorseMassDistribution.LegFraction(PhysicsMassProfile) * portions[part], part == 3 ? .095f : .075f * Config.bulk,
                        delta.magnitude + (part == 3 ? .08f : 0f));
                    directBodies[chain[part]] = rb;
                    bool active = part < 3;
                    var descriptor=rig.Describe(legId,part);
                    float bodyA=descriptor.BodySign*descriptor.Min,bodyB=descriptor.BodySign*descriptor.Max;
                    var joint=Connect(rb,previous,start,-Mathf.Min(bodyA,bodyB),Mathf.Max(bodyA,bodyB),descriptor.Side,active);
                    descriptor.Bind(joint);LegJoints.Add(descriptor);
                    if(active)motors.Add(new MotorJoint{joint=joint,descriptor=descriptor,
                        angleIndex=legId*4+(part==0?0:part==1?2:3),strengthIndex=legId*3+part,
                        root=part==0,back=back});
                    previous = rb;
                    if (part == 3)
                    {
                        hooves[legId] = rb;
                        if(uniqueHoofMaterial==null)
                            uniqueHoofMaterial = new PhysicsMaterial("Hoof_" + Id)
                            {
                                staticFriction = Mathf.Lerp(.9f, .15f, Config.hoofSmoothness),
                                dynamicFriction = Mathf.Lerp(.7f, .08f, Config.hoofSmoothness),
                                frictionCombine = PhysicsMaterialCombine.Multiply,
                                bounciness = 0f
                            };
                        rb.GetComponent<Collider>().sharedMaterial = uniqueHoofMaterial;
                    }
                }
                directBodies[chain[4]] = previous;
                legLengths[legId]=Vector3.Distance(bones[chain[0]].position,
                    hooves[legId].position);
            }
        }

        Rigidbody CreateLink(string name, string startBone, string endBone, float mass, float radius)
        {
            Vector3 a = bones[startBone].position, b = bones[endBone].position;
            Vector3 delta = b - a;
            return NewBody(name, (a+b)*.5f, Quaternion.FromToRotation(Vector3.up, delta.normalized),
                mass, radius, delta.magnitude);
        }

        ConfigurableJoint Connect(Rigidbody body, Rigidbody parent, Vector3 anchor,
            float limit, bool active)
        { return Connect(body,parent,anchor,limit,limit,limit,active); }

        ConfigurableJoint Connect(Rigidbody body, Rigidbody parent, Vector3 anchor,
            float negativeLimit, float positiveLimit, float sideLimit, bool active)
        {
            var joint = body.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = body.transform.InverseTransformPoint(anchor);
            joint.connectedAnchor = parent.transform.InverseTransformPoint(anchor);
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
            joint.axis=body.transform.InverseTransformDirection(Vector3.right);
            joint.secondaryAxis=body.transform.InverseTransformDirection(Vector3.up);
            joint.lowAngularXLimit = new SoftJointLimit { limit = -positiveLimit };
            joint.highAngularXLimit = new SoftJointLimit { limit = negativeLimit };
            joint.angularYLimit = new SoftJointLimit { limit = sideLimit };
            joint.angularZLimit = new SoftJointLimit { limit = sideLimit };
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = new JointDrive
            {
                positionSpring = active ? rig.jointSpring : rig.passiveSpring,
                positionDamper = active ? rig.jointDamper : rig.passiveDamper,
                maximumForce = active ? rig.rootDrive : rig.passiveSpring
            };
            joint.enableCollision = false;
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            allJoints.Add(joint);
            return joint;
        }

        void CreateBoneFollowers()
        {
            foreach (var pair in bones)
            {
                Transform node = pair.Value;
                Transform ancestor = node;
                Rigidbody body = Torso;
                while (ancestor != null && ancestor != visual.parent)
                {
                    if (directBodies.TryGetValue(ancestor.name, out body)) break;
                    ancestor = ancestor.parent;
                }
                if (ancestor == null || ancestor == visual.parent) body = Torso;
                follow.Add(new FollowBone { bone = node, body = body,
                    positionOffset = Quaternion.Inverse(body.rotation)*(node.position-body.position),
                    rotationOffset = Quaternion.Inverse(body.rotation) * node.rotation });
            }
            follow.Sort((a,b) => Depth(a.bone).CompareTo(Depth(b.bone)));
        }

        static int Depth(Transform t) { int n=0; while(t.parent != null) { n++; t=t.parent; } return n; }

        void IgnoreSelfOverlap()
        {
            for (int a = 0; a < ownColliders.Count; a++)
                for (int b = a + 1; b < ownColliders.Count; b++)
                {
                    var ra = ownColliders[a].attachedRigidbody;
                    var rb = ownColliders[b].attachedRigidbody;
                    if (ra == Torso || rb == Torso ||
                        (ra.TryGetComponent(out ConfigurableJoint ja) && ja.connectedBody == rb) ||
                        (rb.TryGetComponent(out ConfigurableJoint jb) && jb.connectedBody == ra))
                        Physics.IgnoreCollision(ownColliders[a], ownColliders[b]);
                }
        }

        internal void EnableOneWayFalls()
        {
            fallContacts ??= new HorseFallContacts(ownColliders);
        }

        public void SetController(IHorseController replacement)
        {
            controller = replacement ?? new StandingPoseController();
        }

        public void FixedStep(IReadOnlyList<HorseActor> opponents, bool running)
        {
            if (Torso == null || !running || retired || AwaitingRecoveryAction) return;
            if (PassiveFall)
            {
                UpdateFall();
                return;
            }
            Contacts.Complete(Time.fixedDeltaTime,Config.massKg);
            CaptureAppliedDriveForMeasurement();
            for(int i=0;i<4;i++)hoofContact[i]=hoofGroundContacts[i].Count>0;
            ControlAge+=Time.fixedDeltaTime;
            GaitProgram?.Apply(this,RouteS);
            if(Route!=null)Locomotion.Commands(this,Route,Route.Sample(RouteS));
            if (!ExternalActionMode && physicsTick % 5 == 0 && IsPolicyActive)
            {
                HorseAction action = controller.Decide(BuildObservation(opponents));
                if (action == null || !action.IsValid()) Debug.LogError("Invalid horse action: " + Id);
                else if(Locomotion.Enabled&&!Locomotion.Legacy20)Locomotion.Submit(action);
                else { lastAction = Locomotion.Enabled?Locomotion.Compose(this,action,.05f):action; ApplyAction(lastAction); }
            }
            if(UnifiedGait!=null && UnifiedGait.Driving)
            {
                Locomotion.DesiredSpeed=Locomotion.CommandSpeed;
                Gait.SpeedMin=Locomotion.CommandSpeed*.8f;
                Gait.SpeedMax=Locomotion.CommandSpeed*1.2f;
                lastAction=UnifiedGait.Step(this,Time.fixedDeltaTime);
                ApplyAction(lastAction);
            }
            else if((UnifiedGait==null||!UnifiedGait.PolicyDue(this))&&Locomotion.Enabled&&!Locomotion.Legacy20)
            {lastAction=Locomotion.PhysicsAction(this,Time.fixedDeltaTime);ApplyAction(lastAction);Locomotion.ApplySupport(this,Time.fixedDeltaTime);}
            physicsTick++;
            Locomotion.Step(Time.fixedDeltaTime);
            Lidar.Step(this);
            UpdateFall();
            if (IsPolicyActive) fallContacts?.Step(this, opponents);
            if(Locomotion.Enabled && UnifiedGait?.Driving!=true)Locomotion.MeasureTracking(this);
            for (int i = 0; i < 4; i++)
            {
                hoofContact[i] = hoofGroundContacts[i].Count > 0;
                Vector3 slip=hooves[i].linearVelocity;
                slip.y=0f;
                if(hoofContact[i] && Config.hoofSmoothness>.35f && slip.magnitude>1f && Time.time>=nextSlipEvent)
                {
                    nextSlipEvent=Time.time+.2f;
                    Emit(HorseEventType.Slip,hooves[i].position,slip.magnitude);
                }
            }
            GaitEvidence?.Observe(Time.fixedDeltaTime);
            Gait.Step(this,Time.fixedDeltaTime,GaitTask);
            Contacts.TrackMoving(RouteSpeed,Locomotion.Frequency,IsPolicyActive);
        }

        // Called after physics and before a new drive is composed. The same
        // read-only capture is also used by loaded calibration fixtures.
        public void CaptureAppliedDriveForMeasurement()
        {
            if (CaptureMechanicalTargets)
            {
                Array.Copy(Locomotion.LegPhase, AppliedLegPhase, 4);
                Array.Copy(Locomotion.PlannedSupport, AppliedPlannedSupport, 4);
                AppliedDesiredYaw = Locomotion.DesiredYaw;
                AppliedReferenceInitialized=Locomotion.HasReferenceOutput;
            }
            AppliedTrackingError=0f;
            for(int i=0;i<LegJoints.Count;i++)
            {
                var d=LegJoints[i];AppliedTargetsForMeasurement[i]=d.Target;AppliedVelocitiesForMeasurement[i]=d.TargetVelocity;
                if (CaptureMechanicalTargets)
                {
                    AppliedRelativeRotations[i] = d.DesiredRelativeRotation;
                    AppliedJointSpaceRotations[i] = d.Joint.targetRotation;
                    AppliedRelativeAngularVelocities[i] = d.CommandRelativeAngularVelocity;
                    AppliedJointSpaceAngularVelocities[i] = d.Joint.targetAngularVelocity;
                    var appliedDrive = d.Joint.slerpDrive;
                    AppliedSprings[i] = appliedDrive.positionSpring;
                    AppliedDampers[i] = appliedDrive.positionDamper;
                    AppliedForceLimits[i] = appliedDrive.maximumForce;
                }
                if(i%4<3)AppliedTrackingError+=Mathf.Abs(d.Measured-d.Target)/12f;
            }
        }
        public bool SetExternalAction(HorseAction action, float commandSeconds = .05f)
        {
            if (!ExternalActionMode || action == null || !action.IsValid()) return false;
            if (AwaitingRecoveryAction) ResumeFromRecovery();
            if (!IsPolicyActive) return false;
            if(UnifiedGait!=null){UnifiedGait.Submit(this,action,commandSeconds);return true;}
            if(Locomotion.Enabled&&!Locomotion.Legacy20){Locomotion.Submit(action);return true;}
            lastAction = Locomotion.Enabled?Locomotion.Compose(this,action,.05f):action;
            return ApplyAction(lastAction);
        }

        public void BindRoute(HorseRoute route){Route=route;RouteS=0f;}
        public void ConfigureStyle(float style)
        {
            Locomotion.Style=Mathf.Clamp01(style);
            for(int i=0;i<Mathf.Min(2,allJoints.Count);i++)
            {
                var drive=allJoints[i].slerpDrive;
                drive.positionSpring=rig.passiveSpring*(1f-.4f*Locomotion.Style);
                drive.positionDamper=rig.passiveDamper*(1f-.25f*Locomotion.Style);
                allJoints[i].slerpDrive=drive;
            }
        }
        public void PlaceOnRoute(HorseRoute route,float s,float lateral,float groundHeight=-.02f,float yawOffset=0f)
        {
            var sample=route.Sample(s);Quaternion yaw=Quaternion.LookRotation(sample.tangent,Vector3.up)*Quaternion.Euler(0,yawOffset,0);
            Vector3 origin=transform.position;
            Vector3 target=sample.position+sample.right*lateral+Vector3.up*(groundHeight+.02f);
            var positions=bodies.ConvertAll(b=>b.position);var rotations=bodies.ConvertAll(b=>b.rotation);
            Quaternion fromCurrent=Quaternion.Inverse(transform.rotation);
            transform.SetPositionAndRotation(target,yaw);
            for(int i=0;i<bodies.Count;i++){var p=target+yaw*(fromCurrent*(positions[i]-origin));var r=yaw*fromCurrent*rotations[i];bodies[i].position=p;bodies[i].rotation=r;bodies[i].transform.SetPositionAndRotation(p,r);}
            GroundHeight=groundHeight;BindRoute(route);RouteS=s;Physics.SyncTransforms();Lidar.Reset(this);
        }

        public bool ApplyAction(HorseAction action)
        {
            if (action == null || !action.IsValid()) return false;
            foreach (var motor in motors)
            {
                float primary = action.values[motor.angleIndex];
                float side = motor.root ? action.values[motor.angleIndex + 1] : 0f;
                float[] velocity = UnifiedGait?.Driving == true ? UnifiedGait.Velocity :
                    Locomotion.Enabled && Locomotion.VelocityEnabled ? Locomotion.TargetVelocity : null;
                motor.descriptor.Drive(motor.descriptor.ActionAngle(primary),side,
                    velocity == null ? 0f : velocity[motor.angleIndex],
                    velocity != null && motor.root ? velocity[motor.angleIndex+1] : 0f);
                float power = (action.values[HorseAction.AngleCount + motor.strengthIndex] + 1f) * .5f;
                if(Condition==HorseCondition.Fallen)power*=.25f;
                var drive = motor.joint.slerpDrive;
                float forcePower = UnifiedGait?.Driving == true && Condition != HorseCondition.Fallen
                    ? UnifiedGait.SprintDriveForcePower(motor.strengthIndex, power) : power;
                drive.maximumForce = rig.rootDrive * (motor.back ? Config.backStrength : Config.frontStrength) * forcePower;
                // The compliant experiment exposes actual joint impedance to
                // the strength residual, with a constant damping ratio. The
                // other profiles retain their original spring and damper.
                float compliance=Locomotion.Enabled&&Locomotion.CompliantReference?.18f+.5f*power:1f;
                drive.positionSpring=rig.jointSpring*compliance;
                drive.positionDamper=rig.jointDamper*Mathf.Sqrt(compliance)*Locomotion.DriveDamperScale;
                if (UnifiedGait?.Driving == true && Condition != HorseCondition.Fallen)
                    UnifiedGait.CalibrateSprintKneeDrive(motor.strengthIndex, ref drive);
                motor.joint.slerpDrive = drive;
            }
            return true;
        }

        public HorseObservation BuildObservation(IReadOnlyList<HorseActor> opponents)
        {
            var o = new HorseObservation();
            o.Add(LocalDirection(Torso.linearVelocity) / 15f);
            o.Add(LocalDirection(Torso.angularVelocity) / 15f);
            o.Add(LocalDirection(Vector3.down));
            o.Add(Vector3.forward);
            foreach (var joint in allJoints)
            {
                Quaternion relative = Quaternion.Inverse(joint.connectedBody.rotation) * joint.GetComponent<Rigidbody>().rotation;
                Vector3 right = relative * Vector3.right, up = relative * Vector3.up;
                o.Add(right); o.Add(up);
                o.Add((joint.GetComponent<Rigidbody>().angularVelocity - joint.connectedBody.angularVelocity) / 15f);
            }
            for (int i=0;i<4;i++) { o.Add(hoofContact[i] ? 1f : 0f); o.Add(hooves[i].linearVelocity / 15f); }
            o.Add(Config.bulk); o.Add(Config.frontLength); o.Add(Config.backLength); o.Add(Config.bodyLength);
            o.Add(Config.frontStrength); o.Add(Config.backStrength); o.Add(Config.massKg/750f); o.Add(Config.hoofSmoothness);
            o.Add(Torso.position.z / 100f); o.Add(Torso.position.x / 6f);
            o.Add((Torso.position.x + 6f) / 12f); o.Add((6f-Torso.position.x)/12f);
            int seen=0;
            foreach (var opponent in opponents)
            {
                if (opponent == this || opponent.PassiveFall) continue;
                o.Add((opponent.Torso.position-Torso.position) / 20f);
                o.Add((opponent.Torso.linearVelocity-Torso.linearVelocity) / 15f);
                o.Add(opponent.Condition == HorseCondition.Fallen ? 1f : 0f);
                o.Add(opponent.Condition == HorseCondition.Recovering ? 0f : 1f);
                seen++;
            }
            for (;seen<3;seen++) for(int i=0;i<8;i++) o.Add(0f);
            foreach (float value in lastAction.values) o.Add(value);
            if(o.values.Count!=HorseObservation.Size)
                Debug.LogError("Observation layout mismatch: "+o.values.Count);
            return o;
        }

        void UpdateFall()
        {
            bool leaning = Vector3.Angle(Torso.rotation*Vector3.up, Vector3.up) > 65f;
            int groundCount=gameObject.scene.GetPhysicsScene().Raycast(Torso.position+Vector3.up*2f,Vector3.down,groundHits,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float surface=float.NegativeInfinity;
            for(int i=0;i<groundCount;i++)if(groundHits[i].collider.GetComponentInParent<HorseGroundSurface>()!=null)surface=Mathf.Max(surface,groundHits[i].point.y);
            if(float.IsFinite(surface))GroundHeight=surface;
            bool collapsed = TorsoClearance < restTorsoClearance * .55f;
            bool unstablePose = leaning || collapsed || torsoOnGround;
            if (torsoOnGround) groundContactTimer += Time.fixedDeltaTime;
            else groundContactTimer = 0f;
            conditionTimer += Time.fixedDeltaTime;
            if (Condition == HorseCondition.Standing && unstablePose)
            { Condition = HorseCondition.Unstable; conditionTimer = 0f; }
            else if (Condition == HorseCondition.Unstable)
            {
                if (!unstablePose) { Condition = HorseCondition.Standing; conditionTimer = 0f; }
                else if (conditionTimer >= .35f || groundContactTimer >= .2f)
                    EnterFall();
            }
            else if (Condition == HorseCondition.Fallen && assistRecovery && conditionTimer >= 3f)
                TryRecover();
            else if (Condition == HorseCondition.Recovering && conditionTimer >= Time.fixedDeltaTime)
                ResumeFromRecovery();
        }

        void ResumeFromRecovery()
        {
            foreach (var body in bodies) body.isKinematic = false;
            Condition = HorseCondition.Standing;
            conditionTimer = 0f;
        }

        internal void EnterFall()
        {
            Condition=HorseCondition.Fallen;conditionTimer=0f;fallPosition=Torso.position;
            foreach(var motor in motors)
            {
                var drive=motor.joint.slerpDrive;drive.maximumForce=0f;motor.joint.slerpDrive=drive;
            }
            // Preserve momentum, gravity and joint limits while the motors are off.
            fallContacts?.SetFallen(true);
            Emit(HorseEventType.Fall,PassiveFall?fallPosition:new Vector3(Torso.position.x,.03f,Torso.position.z),1f);
        }

        // Optional race-owned recovery guidance. All callers still use the same
        // surface ray, clearance check, physical recovery pose and delay below.
        internal System.Func<Vector3,Vector3> ReentryPoint;
        internal System.Action<Collider> ReentryBlocked;
        internal System.Action ReentryNoSurface;
        internal System.Func<Vector3,Quaternion,Quaternion> ReentryDirection;
        void TryRecover()
        {
            var physicsScene=gameObject.scene.GetPhysicsScene();
            var groundHits=new RaycastHit[32];
            var anchor=ReentryPoint==null?fallPosition:ReentryPoint(fallPosition);
            int groundCount=physicsScene.Raycast(anchor+Vector3.up*5f,Vector3.down,
                groundHits,10f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float groundHeight=float.NegativeInfinity;
            for(int i=0;i<groundCount;i++)
                if(groundHits[i].collider.GetComponentInParent<HorseGroundSurface>()!=null &&
                    groundHits[i].point.y>groundHeight)
                    groundHeight=groundHits[i].point.y;
            if(float.IsNegativeInfinity(groundHeight)){ReentryNoSurface?.Invoke();return;}
            Vector3 query=new Vector3(anchor.x,groundHeight+restTorsoClearance,anchor.z);
            Quaternion recoveryYaw=Route==null?Quaternion.identity:Quaternion.LookRotation(Route.Sample(RouteS).tangent);
            bool clear = true;
            if(ReentryDirection!=null) recoveryYaw=ReentryDirection(query,recoveryYaw);
            int hitCount=physicsScene.OverlapBox(query,new Vector3(.65f,.65f,1.4f),
                recoveryHits,recoveryYaw,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(hitCount==recoveryHits.Length)return;
            for(int hitIndex=0;hitIndex<hitCount;hitIndex++)
            {
                Collider hit=recoveryHits[hitIndex];
                var surface=hit.GetComponentInParent<HorseGroundSurface>();
                if (hit.GetComponentInParent<HorseActor>() != this &&
                    (surface==null || !surface.permitsRecovery))
                { ReentryBlocked?.Invoke(hit); clear = false; break; }
            }
            if (!clear) return;
            {
                for(int i=0;i<bodies.Count;i++)
                {
                    var body=bodies[i];
                    if (!body.isKinematic)
                    {
                        body.linearVelocity=Vector3.zero;
                        body.angularVelocity=Vector3.zero;
                    }
                    body.isKinematic=true;
                    body.position=query+recoveryYaw*restOffsets[i];
                    body.rotation=recoveryYaw*restRotations[i];
                }
                Physics.SyncTransforms();
                torsoOnGround=false;
                torsoGroundContacts.Clear();
                foreach (var contacts in hoofGroundContacts) contacts.Clear();
                Array.Clear(hoofContact,0,hoofContact.Length);
                Array.Clear(HoofSurfaces,0,HoofSurfaces.Length);
                groundContactTimer=0f;
                Condition = HorseCondition.Recovering; conditionTimer = 0f;
                fallContacts?.SetFallen(false);
                lastAction=new HorseAction();
                Locomotion.Reset();UnifiedGait?.ResetDrive();Contacts.Reset(UnifiedGait!=null);ControlAge=0f;
                for(int i=HorseAction.AngleCount;i<HorseAction.Size;i++)lastAction.values[i]=.7f;
                ApplyAction(lastAction);
                Lidar.Reset(this);
                Emit(HorseEventType.Recovery, query, 1f);
            }
        }

        public void Contact(Collision collision, Collider selfCollider, bool entering = false)
        {
            var otherHorse=collision.collider.GetComponentInParent<HorseActor>();
            if (IsPolicyActive && otherHorse != null && otherHorse.PassiveFall) return;
            if(otherHorse==this)
            {
                if(Contacts.CaptureImpulseVector)
                {
                    NonHoofCollisionThisStep = true;
                    int index = bodies.IndexOf(selfCollider.attachedRigidbody);
                    if (index >= 0 && index < 31) SelfContactBodies |= 1 << index;
                }
                return;
            }
            var surface = collision.collider.GetComponentInParent<HorseGroundSurface>();
            bool ground = surface != null;
            if (entering && otherHorse != null && collision.contactCount > 0)
                HorseImpact?.Invoke(this, otherHorse, collision.GetContact(0).point, collision.impulse.magnitude);
            if (Contacts.CaptureImpulseVector && (!ground || Array.IndexOf(hooves, selfCollider.attachedRigidbody) < 0))
            {
                NonHoofCollisionThisStep = true;
                int index = ground ? bodies.IndexOf(selfCollider.attachedRigidbody) : -1;
                if (index >= 0 && index < 31) NonHoofGroundBodies |= 1 << index;
            }
            if(otherHorse!=null&&Time.fixedTime-lastHorseContactTime>.12f&&collision.impulse.magnitude>Config.massKg*.05f)
            {HorseContactEvents++;lastHorseContactTime=Time.fixedTime;}
            if (ground && selfCollider.attachedRigidbody == Torso)
            { torsoGroundContacts.Add(collision.collider); torsoOnGround = true; }
            if (ground) for(int i=0;i<hooves.Length;i++)
                if(selfCollider.attachedRigidbody==hooves[i])
                {
                    hoofGroundContacts[i].Add(collision.collider);
                    HoofSurfaces[i] = surface;
                    Contacts.Add(i,collision,hooves[i]);
                }
            if (!ground && Time.time-lastCollisionEvent>.12f && collision.impulse.magnitude > Config.massKg*.25f)
            {
                lastCollisionEvent = Time.time;
                Emit(HorseEventType.Collision, collision.GetContact(0).point,
                    collision.impulse.magnitude / Config.massKg);
            }
        }
        public void ExitContact(Collision collision, Collider selfCollider)
        {
            if (selfCollider.attachedRigidbody == Torso)
            { torsoGroundContacts.Remove(collision.collider); torsoOnGround=torsoGroundContacts.Count>0; }
            for(int i=0;i<hooves.Length;i++)
                if(selfCollider.attachedRigidbody==hooves[i]) hoofGroundContacts[i].Remove(collision.collider);
        }
        void Emit(HorseEventType type, Vector3 point, float intensity)
            => EventRaised?.Invoke(new HorseEvent { type=type, horseId=Id, point=point, intensity=intensity, time=Time.time });

        public void Push(Vector3 direction, float metersPerSecond)
        {
            Torso.AddForce(direction.normalized * Torso.mass * metersPerSecond, ForceMode.Impulse);
            Emit(HorseEventType.TestImpulse, Torso.position, metersPerSecond);
        }
        public void RetireFromRace()
        {
            retired=true;
            fallContacts?.Disable();
            foreach (var body in bodies)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity=Vector3.zero;
                    body.angularVelocity=Vector3.zero;
                }
                body.isKinematic=true;
                foreach (var collider in body.GetComponents<Collider>()) collider.enabled=false;
            }
        }

        internal void UpdateVisibleBones(bool physicalTick)
        {
            if (Torso == null || trainingMode) return;
            foreach (var item in follow)
            {
                // Match both components to the same pose as the saddle. Mixing the
                // physics rotation with the interpolated position twists the skin.
                Quaternion rotation = physicalTick ? item.body.rotation : item.body.transform.rotation;
                Vector3 position = physicalTick
                    ? item.body.position + rotation * item.positionOffset
                    : item.body.transform.TransformPoint(item.positionOffset);
                item.bone.SetPositionAndRotation(position, rotation * item.rotationOffset);
            }
        }

        void LateUpdate()
        {
            if (Torso == null || trainingMode) return;
            UpdateVisibleBones(false);
            float sway=Mathf.Sin(Time.unscaledTime*3f+Id)*7f;
            if(bones.TryGetValue("Pelvis.002",out var tail))tail.Rotate(0f,sway,0f,Space.Self);
            if(bones.TryGetValue("Ear.L",out var earL))earL.Rotate(sway*.25f,0f,0f,Space.Self);
            if(bones.TryGetValue("Ear.R",out var earR))earR.Rotate(-sway*.25f,0f,0f,Space.Self);
        }
        void OnDestroy()
        {
            GaitEvidence?.Dispose();
            Lidar.Dispose();
            if(uniqueMesh!=null)Destroy(uniqueMesh);
            if(uniqueBodyMaterial!=null)Destroy(uniqueBodyMaterial);
            if(uniqueOutlineMaterial!=null)Destroy(uniqueOutlineMaterial);
            if(uniqueHoofMaterial!=null)Destroy(uniqueHoofMaterial);
        }
    }

    public sealed class HorseContactRelay : MonoBehaviour
    {
        public HorseActor Owner;
        void OnCollisionEnter(Collision collision) => Owner.Contact(collision, GetComponent<Collider>(), true);
        void OnCollisionStay(Collision collision) => Owner.Contact(collision, GetComponent<Collider>());
        void OnCollisionExit(Collision collision) => Owner.ExitContact(collision, GetComponent<Collider>());
    }
}
