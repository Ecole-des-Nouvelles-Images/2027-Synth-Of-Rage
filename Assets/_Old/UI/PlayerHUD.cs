using UnityEngine;
using UnityEngine.UI;

namespace _Old.UI
{
    public class PlayerHUD: MonoBehaviour
    {
        [SerializeField] private Slider _hpGauge;

        private void Awake()
        {
            if (!_hpGauge)
                Debug.LogError("[PlayerHealth] Missing HP Gauge reference");
        }
    }
}
