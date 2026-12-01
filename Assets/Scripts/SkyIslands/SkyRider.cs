using UnityEngine;

namespace QHop.Sky
{
    // The mount is kinematic: constraints transmit mount motion to the rider in one direction.
    public sealed class SkyRider:MonoBehaviour
    {
        public float gripForce=900;
        public Vector2 waitRange=new Vector2(1.5f,3.5f);
        Rigidbody mount,body;
        ConfigurableJoint saddleJoint;
        readonly Rigidbody[] hands=new Rigidbody[2];
        readonly FixedJoint[] grips=new FixedJoint[2];
        readonly Transform[] sleeves=new Transform[4];
        readonly Vector3[] recoveryOffset=new Vector3[3];
        Quaternion recoveryRotation;
        System.Random random;
        Vector3 seat;
        float timer=-1,recover;
        bool restoring;
        public Transform SeatBody=>body.transform;
        public bool Loose=>!grips[0]||!grips[1];
        public bool Restoring=>restoring;
        Vector3 Palm(int i)=>seat+new Vector3(i==0?-.18f:.18f,.19f,.40f);
        Rigidbody Part(string name,float mass,Vector3 at)
        {
            var go=new GameObject(name);go.transform.SetParent(transform.parent,false);go.transform.SetPositionAndRotation(transform.TransformPoint(at),transform.rotation);
            var rb=go.AddComponent<Rigidbody>();rb.mass=mass;rb.interpolation=RigidbodyInterpolation.None;
            rb.linearDamping=.4f;rb.angularDamping=1;rb.solverIterations=14;
            return rb;
        }
        public void Setup(Transform horse, Vector3 saddle,GameObject jockey,Material fabric,Material skin,int seed)
        {
            seat=saddle;random=new System.Random(seed);
            mount=horse.gameObject.AddComponent<Rigidbody>();mount.isKinematic=true;
            body=Part("Seated rider",5,seat);
            var art=Instantiate(jockey,body.transform);
            foreach(var mr in art.GetComponentsInChildren<MeshRenderer>())
            {var materials=mr.sharedMaterials;for(int j=0;j<materials.Length;j++)if(materials[j].name.StartsWith("Silk"))materials[j]=fabric;mr.sharedMaterials=materials;}
            saddleJoint=body.gameObject.AddComponent<ConfigurableJoint>();
            saddleJoint.connectedBody=mount;saddleJoint.autoConfigureConnectedAnchor=false;saddleJoint.connectedAnchor=seat;
            saddleJoint.xMotion=saddleJoint.yMotion=saddleJoint.zMotion=ConfigurableJointMotion.Limited;
            saddleJoint.linearLimit=new SoftJointLimit{limit=.16f};
            saddleJoint.rotationDriveMode=RotationDriveMode.Slerp;
            saddleJoint.slerpDrive=new JointDrive{positionSpring=36,positionDamper=6,maximumForce=80};
            saddleJoint.angularXMotion=saddleJoint.angularYMotion=saddleJoint.angularZMotion=ConfigurableJointMotion.Limited;
            saddleJoint.lowAngularXLimit=new SoftJointLimit{limit=-65};saddleJoint.highAngularXLimit=new SoftJointLimit{limit=75};
            saddleJoint.angularYLimit=new SoftJointLimit{limit=50};saddleJoint.angularZLimit=new SoftJointLimit{limit=70};
            for(int i=0;i<2;i++)
            {
                hands[i]=Part("Hand",.45f,Palm(i));
                var arm=hands[i].gameObject.AddComponent<SpringJoint>();arm.connectedBody=body;arm.autoConfigureConnectedAnchor=false;
                arm.connectedAnchor=new Vector3(i==0?-.20f:.20f,.46f,0);arm.maxDistance=.44f;arm.spring=260;arm.damper=16;
                Grip(i);
                for(int k=0;k<2;k++){
                    var sleeve=GameObject.CreatePrimitive(PrimitiveType.Capsule);Destroy(sleeve.GetComponent<Collider>());
                    sleeves[i*2+k]=sleeve.transform;sleeve.transform.SetParent(transform,false);sleeve.GetComponent<Renderer>().sharedMaterial=k==0?fabric:skin;
                }
            }
        }
        void Grip(int i){var g=hands[i].gameObject.AddComponent<FixedJoint>();g.connectedBody=mount;g.breakForce=gripForce;g.breakTorque=gripForce;grips[i]=g;}
        // Collision adapters on a future physical horse can forward a world-space impulse here.
        public void ApplyImpact(Vector3 impulse, int hand)
        {
            hands[Mathf.Clamp(hand,0,1)].AddForce(impulse,ForceMode.Impulse);
            body.AddForceAtPosition(impulse*.55f,body.worldCenterOfMass+transform.up*.5f,ForceMode.Impulse);
        }
        public void ResetPose()
        {
            if(!body)return;
            void Place(Rigidbody rb,Vector3 local){
                var pos=transform.TransformPoint(local);
                rb.position=pos;rb.rotation=transform.rotation;
                rb.transform.SetPositionAndRotation(pos,transform.rotation);
            }
            Place(body,seat);
            for(int i=0;i<2;i++)Place(hands[i],Palm(i));
            foreach(var rb in new[]{body,hands[0],hands[1]}){rb.isKinematic=false;rb.linearVelocity=Vector3.zero;rb.angularVelocity=Vector3.zero;}
            for(int i=0;i<2;i++)if(!grips[i])Grip(i);
            timer=-1;restoring=false;
        }
        public void Tick(float dt)
        {
            if(!body||dt<=0)return;
            saddleJoint.slerpDrive=Loose?new JointDrive{positionSpring=1,positionDamper=.15f,maximumForce=3}
                :new JointDrive{positionSpring=36,positionDamper=6,maximumForce=80};
            if(Loose&&!restoring){
                if(timer<0)timer=Mathf.Lerp(waitRange.x,waitRange.y,(float)random.NextDouble());
                timer-=dt;
                if(timer<=0){
                    restoring=true;recover=0;
                    recoveryRotation=Quaternion.Inverse(transform.rotation)*body.rotation;
                    recoveryOffset[0]=transform.InverseTransformPoint(body.position)-seat;body.isKinematic=true;
                    for(int i=0;i<2;i++){hands[i].isKinematic=true;recoveryOffset[i+1]=transform.InverseTransformPoint(hands[i].position)-Palm(i);}
                }
            }
            if(restoring){
                recover+=dt;float t=Mathf.SmoothStep(0,1,Mathf.Min(1,recover/.8f));
                body.position=transform.TransformPoint(seat+recoveryOffset[0]*(1-t)+Vector3.up*.10f*Mathf.Sin(t*Mathf.PI));
                body.rotation=transform.rotation*Quaternion.Slerp(recoveryRotation,Quaternion.identity,t);
                for(int i=0;i<2;i++)hands[i].position=transform.TransformPoint(Palm(i)+recoveryOffset[i+1]*(1-t));
                if(recover>=.8f)ResetPose();
            }
        }
        void LateUpdate(){
            if(!body)return;
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;Vector3 shoulder=body.transform.TransformPoint(new Vector3(side*.19f,.48f,0));
                var hand=hands[i].position;var elbow=(hand+shoulder)*.5f+body.transform.TransformVector(new Vector3(side*.07f,-.085f,-.045f));
                Segment(sleeves[2*i],shoulder,elbow,.085f);Segment(sleeves[2*i+1],elbow,hand,.06f);
            }
        }
        static void Segment(Transform limb,Vector3 a,Vector3 b,float radius){limb.position=(a+b)*.5f;limb.rotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);limb.localScale=new Vector3(radius*2,(b-a).magnitude*.5f+radius*.25f,radius*2);}
    }
}
