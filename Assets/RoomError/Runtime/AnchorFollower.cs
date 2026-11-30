using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace RoomError
{
    /// <summary>
    /// Keeps a content holder on an ARCore anchor. Small anchor corrections (map refinement) are eased in so
    /// furniture does not twitch; large ones (a tracking reset) snap, because easing them would look like the
    /// furniture sliding across the room. Destroying the holder destroys the anchor.
    /// </summary>
    public sealed class AnchorFollower : MonoBehaviour
    {
        ARAnchor anchor;
        Vector3 posOffset;
        Quaternion rotOffset = Quaternion.identity;

        public bool Bound => anchor != null;

        public void Bind(ARAnchor a)
        {
            anchor = a;
            // The holder may have been moved since the request (e.g. snapped); keep that relative pose.
            var at = a.transform;
            rotOffset = Quaternion.Inverse(at.rotation) * transform.rotation;
            posOffset = Quaternion.Inverse(at.rotation) * (transform.position - at.position);
        }

        void LateUpdate()
        {
            if (anchor == null) return;
            var at = anchor.transform;
            var targetPos = at.position + at.rotation * posOffset;
            var targetRot = at.rotation * rotOffset;
            float dist = (targetPos - transform.position).magnitude;
            if (dist > 0.15f || Quaternion.Angle(targetRot, transform.rotation) > 10f)
                transform.SetPositionAndRotation(targetPos, targetRot);
            else
            {
                float k = 1 - Mathf.Exp(-Time.deltaTime * 6f);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPos, k), Quaternion.Slerp(transform.rotation, targetRot, k));
            }
        }

        void OnDestroy()
        {
            if (anchor != null) Destroy(anchor.gameObject);
        }
    }
}
