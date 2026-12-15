using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace QHop
{
    // Frozen phase-only local displacement. No world contact anchor, online
    // fitting, body motion assignment or external force is involved.
    public static class HorseTrotContactReference
    {
        [Serializable] public sealed class Leg { public float[] positionCoefficients; }
        [Serializable] public sealed class Anchor { public float speed; public Leg[] legs; }
        [Serializable] public sealed class Definition
        {
            public int version;
            public float duty,zeroThroughSpeed,maximumSpeed,maximumFraction;
            public Anchor[] anchors;
        }
        static Definition config;
        static string hash;
        public static Definition Config
        {
            get
            {
                if(config!=null)return config;
                var asset=Resources.Load<TextAsset>("QHopTrotContact");
                if(asset==null)throw new InvalidOperationException("Trot contact reference asset missing");
                var candidate=JsonUtility.FromJson<Definition>(asset.text);
                if(candidate==null||candidate.version!=1||candidate.duty!=.6f||candidate.zeroThroughSpeed!=1.2f||
                    candidate.maximumSpeed!=2f||!float.IsFinite(candidate.maximumFraction)||candidate.maximumFraction<=0||candidate.maximumFraction>.06f||
                    candidate.anchors==null||candidate.anchors.Length!=2||candidate.anchors[0].speed!=1.6f||candidate.anchors[1].speed!=2f)
                    throw new InvalidOperationException("Trot contact reference contract mismatch");
                foreach(var anchor in candidate.anchors)
                {
                    if(anchor.legs==null||anchor.legs.Length!=4)throw new InvalidOperationException("Trot contact leg count mismatch");
                    foreach(var leg in anchor.legs)
                    {
                        if(leg==null||leg.positionCoefficients==null||leg.positionCoefficients.Length!=5)
                            throw new InvalidOperationException("Trot contact polynomial dimensions mismatch");
                        foreach(float value in leg.positionCoefficients)if(!float.IsFinite(value))
                            throw new InvalidOperationException("Nonfinite trot contact polynomial");
                        for(int i=0;i<=2000;i++)if(Mathf.Abs(Evaluate(candidate,leg,i/2000f))>candidate.maximumFraction+2e-6f)
                            throw new InvalidOperationException("Trot contact periodic workspace bound exceeded");
                    }
                }
                using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(asset.text))).Replace("-","").ToLowerInvariant();
                config=candidate;return config;
            }
        }
        public static string Hash {get{_ = Config;return hash;}}
        static float Polynomial(float[] c,float u,int derivative=0)
        {
            float value=0;
            for(int i=c.Length-1;i>=derivative;i--)
            {
                float factor=1;for(int k=0;k<derivative;k++)factor*=i-k;
                value=value*u+c[i]*factor;
            }
            return value;
        }
        static float Evaluate(Definition definition,Leg leg,float phase)
        {
            phase=Mathf.Repeat(phase,1f);
            var c=leg.positionCoefficients;
            if(phase<definition.duty)return Polynomial(c,phase/definition.duty);
            // Unit-frequency Hermite derivatives. Changing frequency cancels
            // between derivatives and swing duration in this phase function.
            float rate=1f/definition.duty;
            return HorsePlanarGaitReference.Quintic((phase-definition.duty)/(1-definition.duty),
                Vector3.forward*Polynomial(c,1),Vector3.forward*Polynomial(c,0),
                Vector3.forward*(Polynomial(c,1,1)*rate),Vector3.forward*(Polynomial(c,0,1)*rate),
                Vector3.forward*(Polynomial(c,1,2)*rate*rate),Vector3.forward*(Polynomial(c,0,2)*rate*rate),
                1-definition.duty).z;
        }
        public static float Position(int leg,float phase,float length,float speed)
        {
            if(leg<0||leg>=4||!float.IsFinite(phase)||!float.IsFinite(length)||length<=0||!float.IsFinite(speed))
                throw new ArgumentException("Invalid trot contact reference input");
            var definition=Config;
            if(speed<=definition.zeroThroughSpeed)return 0f;
            var a=definition.anchors[0];var b=definition.anchors[1];
            float first=Evaluate(definition,a.legs[leg],phase);
            if(speed<=a.speed)
                return length*first*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(definition.zeroThroughSpeed,a.speed,speed));
            // Above the calibrated domain the controller separately reports
            // infeasibility; extrapolation must never create unbounded targets.
            return length*Mathf.Lerp(first,Evaluate(definition,b.legs[leg],phase),
                Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a.speed,b.speed,speed)));
        }
    }
}
