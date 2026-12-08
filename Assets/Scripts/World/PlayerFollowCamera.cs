using UnityEngine;

namespace Prohect_DOD_Undergird.World
{
    /// <summary>
    /// 기존 Orthographic Camera를 플레이어 추적과 월드 경계 보정에 연결합니다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class PlayerFollowCamera : MonoBehaviour
    {
        [Header("추적 대상")]
        [SerializeField] private Transform target;
        [SerializeField] private WorldGridBootstrap worldGridBootstrap;

        [Header("추적 설정")]
        [SerializeField, Min(0.01f)] private float smoothTime = 0.15f;

        private Camera targetCamera;
        // SmoothDamp가 프레임 사이에 이어서 사용할 카메라 보간 속도입니다.
        private Vector3 smoothVelocity;
        // 추적 중에도 고정할 카메라의 원래 Z 좌표입니다.
        private float cameraZ;
        /// <summary>필요한 컴포넌트 참조를 가져오고 초기 상태를 준비합니다.</summary>

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();
            cameraZ = transform.position.z;
        }
        /// <summary>시작 시 필요한 초기 동작을 실행합니다.</summary>

        private void Start()
        {
            SnapToTarget();
        }
        /// <summary>플레이어 이동 후 카메라 추적 위치를 보간해 갱신합니다.</summary>

        private void LateUpdate()
        {
            if (target == null || targetCamera == null)
            {
                return;
            }

            Vector3 desiredPosition = target.position;
            desiredPosition.z = cameraZ;
            desiredPosition = ClampToWorld(desiredPosition);

            // LateUpdate는 프레임 내 플레이어 이동이 끝난 뒤 카메라를 갱신해 화면 흔들림을 줄입니다.
            Vector3 smoothedPosition = Vector3.SmoothDamp(
                transform.position,
                desiredPosition,
                ref smoothVelocity,
                Mathf.Max(0.01f, smoothTime));
            smoothedPosition.z = cameraZ;
            transform.position = ClampToWorld(smoothedPosition);
        }
        /// <summary>카메라를 추적 대상에 즉시 정렬하고 보간 속도를 초기화합니다.</summary>

        private void SnapToTarget()
        {
            if (target == null || targetCamera == null)
            {
                return;
            }

            Vector3 initialPosition = target.position;
            initialPosition.z = cameraZ;
            transform.position = ClampToWorld(initialPosition);
            smoothVelocity = Vector3.zero;
        }
        /// <summary>카메라 화면 영역이 월드 경계를 넘지 않도록 위치를 보정합니다.</summary>

        private Vector3 ClampToWorld(Vector3 cameraPosition)
        {
            if (worldGridBootstrap == null || targetCamera == null || targetCamera.aspect <= 0f)
            {
                return cameraPosition;
            }

            float worldMinX = worldGridBootstrap.WorldMinimumX;
            float worldMinY = worldGridBootstrap.WorldMinimumY;
            float worldMaxX = worldGridBootstrap.WorldMaximumX;
            float worldMaxY = worldGridBootstrap.WorldMaximumY;
            float halfViewHeight = Mathf.Max(0f, targetCamera.orthographicSize);
            float halfViewWidth = halfViewHeight * targetCamera.aspect;

            // 화면이 월드보다 큰 축은 양쪽 경계를 넘지 않도록 월드 중앙에 고정합니다.
            cameraPosition.x = ClampAxisToWorld(
                cameraPosition.x,
                worldMinX,
                worldMaxX,
                halfViewWidth);
            cameraPosition.y = ClampAxisToWorld(
                cameraPosition.y,
                worldMinY,
                worldMaxY,
                halfViewHeight);
            cameraPosition.z = cameraZ;
            return cameraPosition;
        }
        /// <summary>화면 크기를 고려해 카메라 한 축의 중심 좌표를 제한합니다.</summary>

        private static float ClampAxisToWorld(float position, float worldMinimum, float worldMaximum, float halfViewSize)
        {
            float minimumCenter = worldMinimum + halfViewSize;
            float maximumCenter = worldMaximum - halfViewSize;
            if (minimumCenter > maximumCenter)
            {
                return (worldMinimum + worldMaximum) * 0.5f;
            }

            return Mathf.Clamp(position, minimumCenter, maximumCenter);
        }
    }
}
