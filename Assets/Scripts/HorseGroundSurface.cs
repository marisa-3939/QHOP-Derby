using UnityEngine;

namespace QHop
{
    // Ground identification is explicit; visual names are not part of the physics contract.
    public sealed class HorseGroundSurface : MonoBehaviour
    {
        public bool permitsRecovery = true;
        public string hoofSound = "Sand";
        internal System.Func<Vector3, float, string> HoofSoundAt;

        public string ResolveHoofSound(Vector3 point, float station)
            => HoofSoundAt?.Invoke(point, station) ?? hoofSound;
    }
}
