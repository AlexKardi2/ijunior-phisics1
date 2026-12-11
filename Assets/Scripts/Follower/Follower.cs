using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Follower : MonoBehaviour
{
    private const float MinDirectionSqrMagnitude = 1e-8f;
    private const float RaycactUpAddition = 0.05f;
    private enum SlopeClimbingMode { Raycast, Collision };

    [Header("Dependencies")]
    [SerializeField] private Animator _animator;

    [Header("Targeting")]
    [SerializeField] private Transform _target;
    [SerializeField] private float _distance = 2f;

    [Header("Phisics")]
    [SerializeField] private float _speed = 3f;
    [SerializeField] private SlopeClimbingMode _slopeClimbing = SlopeClimbingMode.Raycast;
    [SerializeField] private float _slopeLimit = 45f;
    [SerializeField] private bool _mustStandOnStair = false;
    [SerializeField] private float _stepOffset = 0.35f;
    [SerializeField] private LayerMask _stairsLayers;
    [SerializeField] private float _colliderRadius = 0f;
    [SerializeField] private float _colliderHeight = 0f;

    private Rigidbody _body;
    private Transform _transform;
    private List<ContactPoint> _contactPoints = new List<ContactPoint>();
    List<Vector3> _detectedStairsNormalizedDirections = new List<Vector3>();

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _transform = GetComponent<Transform>();
        if (TryGetComponent<CapsuleCollider>(out CapsuleCollider collider))
        {
            _colliderRadius = collider.radius;
            _colliderHeight = collider.height;
        }
    }
    private void FixedUpdate()
    {
        if (_target == null)
            return;
        Vector3 velocity = Vector3.zero;
        Vector3 lookPoint = _target.position;
        lookPoint.y = _transform.position.y;
        _transform.LookAt(lookPoint);
        velocity = _transform.forward * _speed;
        velocity.y = _body.linearVelocity.y;

        if (IsOutOfDistance())
        {
            velocity = VelocityOnSlope(velocity);
            _animator.SetBool("IsWalking", true);
            DetectStair(velocity);
            if (_detectedStairsNormalizedDirections.Count > 0)
                velocity = VelocityOnStairs(velocity);
        }
        else
        {
            velocity = Vector3.zero;
            _animator.SetBool("IsWalking", false);
        }
        Debug.DrawLine(transform.position, transform.position + velocity, Color.blue);
        _body.linearVelocity = velocity;
    }

    private void OnCollisionStay(Collision collision)
    {
        if (_slopeClimbing != SlopeClimbingMode.Collision)
            return;
        collision.GetContacts(_contactPoints);

        if (Time.time % 1f < Time.fixedDeltaTime)
            Debug.Log(_contactPoints.Count + " collision contact points");
    }

    private bool IsOutOfDistance() =>
        Vector3.Distance(_transform.position, _target.position) > _distance;

    private Vector3 VelocityOnSlope(Vector3 velocity)
    {
        if (_slopeClimbing == SlopeClimbingMode.Raycast
            && Physics.Raycast(_transform.position + Vector3.up * RaycactUpAddition, Vector3.down, out RaycastHit hit))
        {
            return RestrictDirectionOnSlope(velocity, hit.normal);
        }

        if (_slopeClimbing == SlopeClimbingMode.Collision && _contactPoints.Count > 0)
        {
            ContactPoint point = _contactPoints[0];
            for (int i = 1; i < _contactPoints.Count; i++)
                if (_contactPoints[i].point.y < point.point.y)
                    point = _contactPoints[i];

            return RestrictDirectionOnSlope(velocity, point.normal);
        }

        return velocity;
    }

    private Vector3 VelocityOnStairs(Vector3 velocity)
    {

        foreach (Vector3 forbiddenDirection in _detectedStairsNormalizedDirections)
        {
            if (forbiddenDirection == Vector3.zero)
                continue;

            float forbiddenSkolar = Vector3.Dot(velocity, forbiddenDirection);
            if (forbiddenSkolar <= 0)
                continue;

            Vector3 forbiddenComponent = forbiddenSkolar * forbiddenDirection;
            velocity = velocity - forbiddenComponent + Vector3.up * forbiddenSkolar;
        }

        return velocity;
    }
    private void DetectStair(Vector3 velocity)
    {
        _detectedStairsNormalizedDirections.Clear();
        float searchDistance = velocity.magnitude * Time.fixedDeltaTime + _colliderRadius;
        Vector3 castPoint = _transform.position + Vector3.up * RaycactUpAddition;

        if (Physics.Raycast(castPoint, velocity, out RaycastHit searchHit, searchDistance, _stairsLayers, QueryTriggerInteraction.Ignore))
        {
            Debug.DrawLine(searchHit.point, searchHit.point + searchHit.normal, Color.white, 0.25f);
            if (Vector3.Angle(searchHit.normal, Vector3.up) <= _slopeLimit)
                return;

            bool isSurfaceDetected = false;
            float castDistance;
            RaycastHit stepHeightHit;
            Vector3 castOrigin = searchHit.point + velocity * Time.fixedDeltaTime;
            castOrigin.y = castPoint.y + _colliderHeight - _colliderRadius + _stepOffset;

            if (_mustStandOnStair)
            {
                castDistance = _colliderHeight - _colliderRadius + _stepOffset;
                if (Physics.SphereCast(castOrigin, _colliderRadius, Vector3.down, out stepHeightHit, castDistance, _stairsLayers, QueryTriggerInteraction.Ignore))
                    isSurfaceDetected = true;
            }
            else
            {
                castDistance = _colliderHeight + _stepOffset;
                if (Physics.Raycast(castOrigin, Vector3.down, out stepHeightHit, castDistance, _stairsLayers, QueryTriggerInteraction.Ignore))
                    isSurfaceDetected = true;
            }

            Debug.DrawLine(castOrigin, castOrigin + Vector3.down * castDistance, Color.white, 0.25f);
            if (isSurfaceDetected
                && stepHeightHit.point.y - castPoint.y < _stepOffset
                && Vector3.Angle(stepHeightHit.normal, Vector3.up) <= _slopeLimit)
            {
                Debug.DrawLine(stepHeightHit.point, stepHeightHit.point + stepHeightHit.normal, Color.green, 0.5f);
                Debug.DrawLine(stepHeightHit.point, stepHeightHit.point + stepHeightHit.normal, Color.green, 0.5f);
                Vector3 detectedStairsNormal = -searchHit.normal;
                detectedStairsNormal.y = 0f;
                if (detectedStairsNormal.sqrMagnitude > MinDirectionSqrMagnitude)
                    _detectedStairsNormalizedDirections.Add(detectedStairsNormal.normalized);
            }
            else if (isSurfaceDetected)
            {
                Debug.DrawLine(stepHeightHit.point, stepHeightHit.point + stepHeightHit.normal, Color.red, 0.25f);
            }

        }

    }

    private Vector3 RestrictDirectionOnSlope(Vector3 velocity, Vector3 slopeNormal)
    {
        if (Vector3.Angle(slopeNormal, Vector3.up) <= _slopeLimit)
            return velocity;

        Vector3 forbiddenDirection = Vector3.ProjectOnPlane(Vector3.up, slopeNormal);
        forbiddenDirection.y = 0f;
        if (forbiddenDirection.sqrMagnitude < MinDirectionSqrMagnitude
            || Vector3.Dot(velocity, forbiddenDirection) <= 0f)
            return velocity;

        return Vector3.ProjectOnPlane(velocity, forbiddenDirection);
    }

    private void OnValidate()
    {
        if (_animator == null)
            Debug.LogError("Animator is not set", this);
    }
}
