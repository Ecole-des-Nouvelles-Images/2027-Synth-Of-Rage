using System;
using SynthOfRage.Scripts.Gameplay.Managers;
using UnityEngine;

namespace _Dev.Christopher.Scripts
{
    public class DroneBrain : MonoBehaviour
    {
        [SerializeField] private float _speed;
        
        private Vector3 _targetPosition;
        private Vector3 _targetDirection;
        private Rigidbody _rigidbody;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
        }

        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void Start()
        {
        
        }

        // Update is called once per frame
        void Update()
        {
            _rigidbody.linearVelocity = (_targetPosition - transform.position).normalized * (_speed * Time.fixedDeltaTime);
            Debug.Log("Target Position:  " + _targetPosition );
            if (Vector3.Distance(transform.position, _targetPosition) != 0 )
            {
                Debug.Log("Position? " );
                if (Mathf.Approximately(transform.position.x, _targetPosition.x) &&
                    Mathf.Approximately(transform.position.z, _targetPosition.z))
                {
                    Debug.Log("Target: " + _targetPosition);
                    
                }
            }
            else
            {
                SearchTarget();
                _targetDirection = PositionToMoveCalculation(transform.position);
            }
        }

        private void SearchTarget()
        {
            Debug.Log("Target? " );
            foreach (GameObject player in GameManager.Instance.PlayerList)
            {
                if(
                    _targetPosition == Vector3.zero ||
                   Vector3.Distance(transform.position, player.transform.position) < Vector3.Distance(transform.position, _targetPosition)
                   )
                    _targetPosition = player.transform.position;
                else
                {
                    return;
                }
            }
        }

        private Vector3 PositionToMoveCalculation(Vector3 targetPosition)
        {
            return new Vector3(targetPosition.x - transform.position.x, transform.position.y, targetPosition.z- transform.position.z);
        }
    }
}