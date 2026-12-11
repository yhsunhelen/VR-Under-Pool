using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// The tmuc_role custom property each object carries from Blender (see tools/build_pool_hall.py).
    /// Added on FBX import by TMUC.RolePostprocessor; TMUC.SceneBuilder sets up components from it.
    /// </summary>
    public class TMUCRole : MonoBehaviour
    {
        public string role;
    }
}
