using UnityEngine;

namespace QHop.Sky
{
    public sealed class SkyWindmill : MonoBehaviour
    {
        Quaternion rest;
        float rpm;

        internal static void Attach(Transform tower,float revolutionsPerMinute)
        {
            var sails=tower.Find("Sails");
            if(!sails)return;
            var mill=sails.gameObject.AddComponent<SkyWindmill>();
            mill.rest=sails.localRotation;
            mill.rpm=revolutionsPerMinute;
        }

        internal void Sample(double seconds)
        {
            // The authored rotor's local Y axis runs through the axle.
            float angle=(float)((seconds*rpm*6.0)%360.0);
            transform.localRotation=rest*Quaternion.AngleAxis(angle,Vector3.up);
        }
    }
}
