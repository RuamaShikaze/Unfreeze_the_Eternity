using UnityEngine;
using UnityEngine.EventSystems;
using Unfreeze.Eternity.Map;

namespace Unfreeze.Eternity.BattleFlow
{
    /// <summary>
    /// Owns the runtime 3D camera: orthographic yaw/pitch orbit around the player, pan and zoom.
    /// When a follow target is assigned (BattleTest1 uses the player unit wrapper as its orbit
    /// pivot), player movement recenters the view. Inputs: Alt+left mouse rotates, middle mouse or
    /// WASD/arrows pan, wheel zooms, Home restores the player-centered map framing. Alt+left
    /// temporarily suppresses the UI EventSystem so the same press cannot start a card aim or click
    /// a HUD button; a card drag that started before Alt was pressed keeps running unharmed.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class BattleCameraRig : MonoBehaviour
    {
        [Header("Framing")]
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float pitch = 55f;
        [SerializeField] private float minPitch = 20f;
        [SerializeField] private float maxPitch = 85f;
        [SerializeField] private float orthographicSize = 10f;
        [SerializeField] private float cameraDistance = 60f;
        [SerializeField] private Vector3 focus = Vector3.zero;
        [SerializeField] private float minOrthographicSize = 3f;
        [SerializeField] private float maxOrthographicSize = 36f;
        [SerializeField] private float bottomViewportFraction = 300f / 1080f;
        [SerializeField] private float editorFallbackAspect = 16f / 9f;
        [SerializeField] private float framePaddingCells = 0.8f;
        [SerializeField] private float frameMargin = 1.06f;

        [Header("Input")]
        [SerializeField] private float rotateSensitivity = 2.5f;
        [SerializeField] private float keyboardPanSpeed = 1.0f;
        [SerializeField] private float zoomStep = 0.12f;

        private Camera _camera;
        private HexMap _framedMap;
        private Vector3 _lastMousePosition;
        private bool _hasMapFitSize;
        private float _mapFitOrthographicSize;
        private Transform _followTarget;
        private Vector3 _lastFollowPosition;
        private Vector2 _viewPan;
        private bool _rotating;
        private EventSystem _suppressedEventSystem;

        public Camera ViewCamera
        {
            get
            {
                EnsureCamera();
                return _camera;
            }
        }

        public float OrthographicSize
        {
            get { return orthographicSize; }
        }

        /// <summary>Transform the camera is currently orbiting/following (the player in BattleTest1).</summary>
        public Transform FollowTarget
        {
            get { return _followTarget; }
        }

        /// <summary>The camera's orbit pivot; equals the player anchor when following.</summary>
        public Vector3 OrbitFocus
        {
            get { return focus; }
        }

        public bool IsRotating
        {
            get { return _rotating; }
        }

        private void Awake()
        {
            EnsureCamera();
            ApplyView();
        }

        private void OnDisable()
        {
            EndRotationAndRestoreUi();
        }

        private void OnDestroy()
        {
            EndRotationAndRestoreUi();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                EndRotationAndRestoreUi();
            }
        }

        /// <summary>Frames every cell of the supplied map and applies the camera transform.</summary>
        public void FrameMap(HexMap map)
        {
            _framedMap = map;
            EnsureCamera();
            if (map == null)
            {
                return;
            }

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;
            float sumY = 0f;
            int count = 0;
            foreach (HexCell cell in map.Cells)
            {
                Vector3 point = BattlefieldGeometry.CellToWorld(cell);
                minX = Mathf.Min(minX, point.x);
                maxX = Mathf.Max(maxX, point.x);
                minZ = Mathf.Min(minZ, point.z);
                maxZ = Mathf.Max(maxZ, point.z);
                sumY += point.y;
                count++;
            }
            if (count == 0)
            {
                return;
            }

            Vector3 center = new Vector3((minX + maxX) * 0.5f, sumY / count, (minZ + maxZ) * 0.5f);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;
            float minR = float.MaxValue;
            float maxR = float.MinValue;
            float minU = float.MaxValue;
            float maxU = float.MinValue;
            foreach (HexCell cell in map.Cells)
            {
                Vector3 point = BattlefieldGeometry.CellToWorld(cell) - center;
                float r = Vector3.Dot(point, right);
                float u = Vector3.Dot(point, up);
                minR = Mathf.Min(minR, r);
                maxR = Mathf.Max(maxR, r);
                minU = Mathf.Min(minU, u);
                maxU = Mathf.Max(maxU, u);
            }
            // Projection centre: shift the orbit target so the board is visually centred.
            center += right * ((minR + maxR) * 0.5f) + up * ((minU + maxU) * 0.5f);

            float viewportHeightFraction = Mathf.Clamp(1f - bottomViewportFraction, 0.1f, 1f);
            float aspect = editorFallbackAspect;
            if (Screen.width > 32 && Screen.height > 32)
            {
                aspect = (Screen.width * 1f) / Mathf.Max(1f, Screen.height * viewportHeightFraction);
            }
            float halfWidth = (maxR - minR) * 0.5f + BattlefieldGeometry.HexRadius * framePaddingCells;
            float halfHeight = (maxU - minU) * 0.5f + BattlefieldGeometry.HexRadius * framePaddingCells;
            orthographicSize = Mathf.Clamp(
                Mathf.Max(halfHeight, halfWidth / Mathf.Max(0.1f, aspect)) * frameMargin,
                minOrthographicSize,
                maxOrthographicSize);
            _mapFitOrthographicSize = orthographicSize;
            _hasMapFitSize = true;
            _viewPan = Vector2.zero;
            if (_followTarget != null)
            {
                focus = _followTarget.position;
                _lastFollowPosition = focus;
            }
            else
            {
                focus = center;
            }
            ApplyView();
        }

        /// <summary>
        /// Makes target the orbit pivot and view focus. While a target is assigned, player
        /// movement clears temporary pan and recenters the camera. Pass null to keep the last pivot.
        /// </summary>
        public void SetFollowTarget(Transform target)
        {
            _followTarget = target;
            _viewPan = Vector2.zero;
            if (target != null)
            {
                focus = target.position;
                _lastFollowPosition = focus;
            }
            ApplyView();
        }

        private bool FollowTargetIfMoved()
        {
            if (_followTarget == null)
            {
                return false;
            }
            Vector3 targetPosition = _followTarget.position;
            if ((targetPosition - _lastFollowPosition).sqrMagnitude <= 0.000001f)
            {
                return false;
            }
            _lastFollowPosition = targetPosition;
            focus = targetPosition;
            _viewPan = Vector2.zero;
            return true;
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
                return;
            }
            EnsureCamera();
            HandleInput();
        }

        private void EnsureCamera()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
                if (_camera == null)
                {
                    _camera = gameObject.AddComponent<Camera>();
                }
            }
            if (!CompareTag("MainCamera"))
            {
                gameObject.tag = "MainCamera";
            }
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.055f, 0.078f, 0.11f, 1f);
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 500f;
            _camera.cullingMask = ~0;
            ApplyViewportRect();
        }

        private void ApplyViewportRect()
        {
            float fraction = Mathf.Clamp(bottomViewportFraction, 0f, 0.8f);
            _camera.rect = new Rect(0f, fraction, 1f, 1f - fraction);
        }

        private void ApplyView()
        {
            EnsureCamera();
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;
            Vector3 viewCenter = focus + right * _viewPan.x + up * _viewPan.y;
            transform.rotation = rotation;
            transform.position = viewCenter - rotation * Vector3.forward * cameraDistance;
            _camera.orthographicSize = orthographicSize;
            ApplyViewportRect();
        }

        private void HandleInput()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.currentSelectedGameObject != null &&
                eventSystem.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null)
            {
                _lastMousePosition = Input.mousePosition;
                return;
            }

            bool altHeld = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool leftDown = Input.GetMouseButtonDown(0);
            bool leftHeld = Input.GetMouseButton(0);
            bool changed = FollowTargetIfMoved();

            if (!_rotating && altHeld && leftDown)
            {
                BeginRotation();
            }

            if (_rotating)
            {
                if (!leftHeld)
                {
                    EndRotationAndRestoreUi();
                    _lastMousePosition = Input.mousePosition;
                    if (changed)
                    {
                        ApplyView();
                    }
                    return;
                }

                if (altHeld)
                {
                    float mouseX = Input.GetAxis("Mouse X");
                    float mouseY = Input.GetAxis("Mouse Y");
                    if (Mathf.Abs(mouseX) > 0.0001f || Mathf.Abs(mouseY) > 0.0001f)
                    {
                        yaw += mouseX * rotateSensitivity;
                        pitch = Mathf.Clamp(pitch - mouseY * rotateSensitivity, minPitch, maxPitch);
                        changed = true;
                    }
                }

                _lastMousePosition = Input.mousePosition;
                if (changed)
                {
                    ApplyView();
                }
                return;
            }

            bool pointerOverUi = eventSystem != null && eventSystem.IsPointerOverGameObject();
            if (!leftHeld && !pointerOverUi)
            {
                if (Input.GetMouseButton(2))
                {
                    Vector3 mouseDelta = Input.mousePosition - _lastMousePosition;
                    if (mouseDelta.sqrMagnitude > 0.01f)
                    {
                        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
                        Vector3 right = rotation * Vector3.right;
                        Vector3 up = rotation * Vector3.up;
                        float unitsPerPixel =
                            (2f * orthographicSize) / Mathf.Max(1f, Screen.height * _camera.rect.height);
                        _viewPan.x -= mouseDelta.x * unitsPerPixel;
                        _viewPan.y -= mouseDelta.y * unitsPerPixel;
                        changed = true;
                    }
                }

                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.001f)
                {
                    float factor = 1f - Mathf.Clamp(scroll * zoomStep, -0.5f, 0.5f);
                    orthographicSize = Mathf.Clamp(
                        orthographicSize * factor,
                        minOrthographicSize,
                        maxOrthographicSize);
                    changed = true;
                }
            }

            float horizontal = 0f;
            float vertical = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
            {
                horizontal -= 1f;
            }
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
            {
                horizontal += 1f;
            }
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
            {
                vertical += 1f;
            }
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
            {
                vertical -= 1f;
            }
            if (Mathf.Abs(horizontal) > 0.001f || Mathf.Abs(vertical) > 0.001f)
            {
                float speed = orthographicSize * keyboardPanSpeed * Time.unscaledDeltaTime;
                _viewPan.x += horizontal * speed;
                _viewPan.y += vertical * speed;
                changed = true;
            }

            if (Input.GetKeyDown(KeyCode.Home))
            {
                _lastMousePosition = Input.mousePosition;
                ResetView();
                return;
            }

            _lastMousePosition = Input.mousePosition;
            if (changed)
            {
                ApplyView();
            }
        }

        private void BeginRotation()
        {
            _rotating = true;
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null && eventSystem.enabled)
            {
                _suppressedEventSystem = eventSystem;
                eventSystem.enabled = false;
            }
            _lastMousePosition = Input.mousePosition;
        }

        private void EndRotationAndRestoreUi()
        {
            _rotating = false;
            if (_suppressedEventSystem != null)
            {
                _suppressedEventSystem.enabled = true;
                _suppressedEventSystem = null;
            }
        }

        private void ResetView()
        {
            _viewPan = Vector2.zero;
            if (_followTarget != null)
            {
                focus = _followTarget.position;
                _lastFollowPosition = focus;
                if (_hasMapFitSize)
                {
                    orthographicSize = _mapFitOrthographicSize;
                }
                ApplyView();
            }
            else if (_framedMap != null)
            {
                FrameMap(_framedMap);
            }
        }
    }
}
