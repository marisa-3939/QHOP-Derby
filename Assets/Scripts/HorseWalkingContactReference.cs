using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace QHop
{
    // Immutable, phase-only experimental correction. It never stores a world
    // touchdown location, prescribes root motion or applies external forces.
    public static class HorseWalkingContactReference
    {
        [Serializable] public sealed class Leg { public float[] positionCoefficients; }
        [Serializable] public sealed class Definition
        {
            public int version;
            public float commandSpeed,duty,frequency,maximumFraction;
            public Leg[] legs;
        }
        static Definition config;
        static string hash;
        public static Definition Config
        {
            get
            {
                if(config!=null)return config;
                var asset=Resources.Load<TextAsset>("QHopWalkingContact");
                if(asset==null)throw new InvalidOperationException("Walking contact reference asset missing");
                var candidate=JsonUtility.FromJson<Definition>(asset.text);
                if(candidate==null||candidate.version!=1||candidate.legs==null||candidate.legs.Length!=4||
                    candidate.commandSpeed!=.7f||candidate.duty!=.75f||candidate.frequency!=1.1f||
                    candidate.maximumFraction<=0||candidate.maximumFraction>.06f)
                    throw new InvalidOperationException("Walking contact reference contract mismatch");
                foreach(var leg in candidate.legs)
                {
                    if(leg==null||leg.positionCoefficients==null||leg.positionCoefficients.Length!=5)
                        throw new InvalidOperationException("Walking contact polynomial dimensions mismatch");
                    foreach(float value in leg.positionCoefficients)if(!float.IsFinite(value))
                        throw new InvalidOperationException("Nonfinite walking contact polynomial");
                    for(int i=0;i<=2000;i++)if(Mathf.Abs(Evaluate(candidate,leg,i/2000f))>candidate.maximumFraction+2e-6f)
                        throw new InvalidOperationException("Walking contact periodic workspace bound exceeded");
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
            var c=leg.positionCoefficients;
            if(phase<definition.duty)return Polynomial(c,phase/definition.duty);
            float rate=definition.frequency/definition.duty;
            return HorsePlanarGaitReference.Quintic((phase-definition.duty)/(1-definition.duty),
                Vector3.forward*Polynomial(c,1),Vector3.forward*Polynomial(c,0),
                Vector3.forward*(Polynomial(c,1,1)*rate),Vector3.forward*(Polynomial(c,0,1)*rate),
                Vector3.forward*(Polynomial(c,1,2)*rate*rate),Vector3.forward*(Polynomial(c,0,2)*rate*rate),
                (1-definition.duty)/definition.frequency).z;
        }
        public static float Position(int leg,float phase,float length)=>Evaluate(Config,Config.legs[leg],phase)*length;
    }
}
