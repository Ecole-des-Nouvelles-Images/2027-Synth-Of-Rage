using System;
using SynthOfRage.Scripts.Debug;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace SynthOfRage.Scripts.Utilities
{
    public partial class SingletonMonoBehaviour<T> : MonoBehaviour where T : Component
    {
        [AutoStaticsCleanup]
        private static T _instance;

        [AutoStaticsCleanup]
        private static bool _autoDiscard = true; // Each closed type will get its own static field

        public static T Instance
        {
            get
            {
                if (!_instance)
                {
                    T[] objs = FindObjectsByType<T>(FindObjectsInactive.Include);

                    if (objs.Length > 0)
                        _instance = objs[0];

                    if (objs.Length > 1)
                        throw new Exception($"[{typeof(T).Name}] There is more than one instance in the scene !");
                }

                if (!_instance) // TODO: This line doesn't allow checking for a missing singleton instance and will raise an exception
                {
                    throw new Exception($"[{typeof(T).Name}] No singleton instance found in the scene !");
                }

                return _instance;
            }
        }

        protected virtual void Awake()
        {
            if (_instance == null)
            {
                _instance = this as T;
            }
            else if (_instance != this as T)
            {
                if (_autoDiscard)
                {
                    UnityEngine.Debug.LogWarning($"⚠️ [{typeof(T).Name}] Singleton object auto-discarded being a duplicate");
                    Destroy(gameObject);
                }
                else
                {
                    if (SingletonMonoBehaviourSettings.ThrowOnMissingInstance)
                        throw new Exception($"⚠️ [{typeof(T).Name}] Attempted to create a second instance!");
                    else
                        Log.Warn($"Missing {nameof(T)} instance when requested. <i><color=silver>(ThrowOnMissingInstance disabled)</color></i>");
                }
            }
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this as T)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Force the object to not be destroyed automatically if another singleton instance exist.<br/>
        /// ⚠️ Be advised → setting the _autoDiscard to false will just skip to raise an exception and mark a hard error.
        /// </summary>
        public static void DisableAutoDiscard()
        {
            UnityEngine.Debug.LogWarning($"⚠️ [{typeof(T).Name}] auto-discard disabled\nThis WILL lead to errors instead of warnings upon further instantiations !");
            _autoDiscard = false;
        }
    }


    /// <summary>
    /// Settings shared globally by every closed <see cref="SingletonMonoBehaviour{T}"/> type.
    /// Kept in a non-generic class because Unity menu commands cannot target open generic types.
    /// </summary>
    public static class SingletonMonoBehaviourSettings
    {
        [NoAutoStaticsCleanup]
        private static bool _throwOnMissingInstance = true;

        public static bool ThrowOnMissingInstance => _throwOnMissingInstance;

        #if UNITY_EDITOR
        [MenuItem("Custom/Singletons/ThrowOnMissingInstance")]
        public static void ToggleThrowOnMissingInstance()
        {
            _throwOnMissingInstance = !_throwOnMissingInstance;
        }

        [MenuItem("Custom/Singletons/ThrowOnMissingInstance", true)]
        private static bool ValidateThrowOnMissingInstance()
        {
            Menu.SetChecked("Custom/Singletons/ThrowOnMissingInstance", _throwOnMissingInstance);
            return true;
        }
        #endif
    }
}
