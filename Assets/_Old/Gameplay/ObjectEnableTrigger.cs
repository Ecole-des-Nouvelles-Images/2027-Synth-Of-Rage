using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Old.Gameplay
{
    public class ObjectEnableTrigger : MonoBehaviour
    {
        [FormerlySerializedAs("objectsToEnable")] public List<GameObject> ObjectsToEnable;

        private void Awake()
        {
            foreach (var obj in ObjectsToEnable)
            {
                obj.SetActive(false);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                foreach (var obj in ObjectsToEnable)
                {
                    obj.SetActive(true);
                }
                Destroy(gameObject);
            }
        }
    }
}
