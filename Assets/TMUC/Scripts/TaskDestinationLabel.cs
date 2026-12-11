using TMPro;
using UnityEngine;

namespace TMUC
{
    public class TaskDestinationLabel : MonoBehaviour
    {
        void LateUpdate()
        {
            if (!Camera.main) return;
            Vector3 forward = transform.position - Camera.main.transform.position;
            forward.y = 0;
            if(forward.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(forward);
        }
    }
}
