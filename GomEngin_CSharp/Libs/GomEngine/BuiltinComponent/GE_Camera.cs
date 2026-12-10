using System;
using System.Collections.Generic;
using GomEngin_CSharp.Libs.GomEngine.BuiltinComponent;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine
{
    /// <summary>
    /// 相机投影模式。
    /// Camera projection mode.
    /// </summary>
    public enum CameraProjection
    {
        Perspective,
        Orthographic
    }

    /// <summary>
    /// 相机清除标志。
    /// Camera clear flags.
    /// </summary>
    public enum CameraClearFlags
    {
        SolidColor,
        Depth,
        Nothing
    }

    /// <summary>
    /// 相机渲染路径。
    /// Camera rendering path.
    /// </summary>
    public enum CameraRenderPath
    {
        Forward,
        Deferred
    }

    /// <summary>
    /// 射线结构，用于屏幕到世界的转换。
    /// Ray structure for screen-to-world conversion.
    /// </summary>
    public struct Ray
    {
        public Vector3 Origin;
        public Vector3 Direction;

        public Ray(Vector3 origin, Vector3 direction)
        {
            Origin = origin;
            Direction = direction;
        }
    }

    /// <summary>
    /// 平面结构，用于视锥体裁剪。
    /// Plane structure for frustum culling.
    /// </summary>
    public struct GE_Plane
    {
        public Vector3 Normal;
        public float Distance;

        public GE_Plane(Vector3 normal, float distance)
        {
            Normal = normal.Normalized();
            Distance = distance;
        }

        public GE_Plane(Vector3 point1, Vector3 point2, Vector3 point3)
        {
            Vector3 edge1 = point2 - point1;
            Vector3 edge2 = point3 - point1;
            Normal = Vector3.Cross(edge1, edge2).Normalized();
            Distance = -Vector3.Dot(Normal, point1);
        }

        public float GetDistanceToPoint(Vector3 point)
        {
            return Vector3.Dot(Normal, point) + Distance;
        }

        public bool IsPointOnPositiveSide(Vector3 point, float epsilon = 0f)
        {
            return GetDistanceToPoint(point) >= epsilon;
        }
    }

    /// <summary>
    /// 相机组件：实现类似Unity中Camera的功能与属性。
    /// Camera component: implements Unity-like Camera functionality and properties.
    /// </summary>
    public class GE_Camera : GE_Component
    {
        #region Static

        /// <summary>
        /// 场景中最后一个被标记为 MainCamera 的相机。
        /// The last camera in the scene marked as MainCamera.
        /// </summary>
        public static GE_Camera Main { get; private set; }

        /// <summary>
        /// 场景中所有活跃相机的列表。
        /// List of all active cameras in the scene.
        /// </summary>
        private static List<GE_Camera> _allCameras = new List<GE_Camera>();

        public static IReadOnlyList<GE_Camera> AllCameras => _allCameras.AsReadOnly();

        /// <summary>
        /// 主渲染目标宽度（像素），由 GE_GameProgram 在窗口初始化与尺寸变化时同步。
        /// Main render target width in pixels, synchronized by GE_GameProgram.
        /// </summary>
        public static int ScreenWidth { get; private set; } = 1024;

        /// <summary>
        /// 主渲染目标高度（像素）。
        /// Main render target height in pixels.
        /// </summary>
        public static int ScreenHeight { get; private set; } = 768;

        /// <summary>
        /// 同步主渲染目标尺寸（窗口尺寸变化时调用）。
        /// Synchronize the main render target size.
        /// </summary>
        public static void SetScreenSize(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            ScreenWidth = width;
            ScreenHeight = height;
        }

        #endregion

        #region Camera Properties

        /// <summary>
        /// 相机名称。
        /// Camera name.
        /// </summary>
        public string cameraName = "Camera";

        /// <summary>
        /// 是否为主相机。
        /// Whether this is the main camera.
        /// </summary>
        public bool isMainCamera = false;

        /// <summary>
        /// 相机启用状态。
        /// Camera enabled state.
        /// </summary>
        public bool enabled = true;

        /// <summary>
        /// 渲染优先级（数值越小越先渲染）。
        /// Render priority (lower values render first).
        /// </summary>
        public int depth = 9999;

        /// <summary>
        /// 投影模式（透视/正交）。
        /// Projection mode (Perspective/Orthographic).
        /// </summary>
        public CameraProjection projection = CameraProjection.Perspective;

        /// <summary>
        /// 透视投影的视野角度（度）。
        /// Field of view in degrees for perspective projection.
        /// </summary>
        public float fieldOfView = 60f;

        /// <summary>
        /// 正交投影的半高尺寸。
        /// Half-size of the orthographic view volume height.
        /// </summary>
        public float orthographicSize = 5f;

        /// <summary>
        /// 近裁剪面距离。
        /// Near clipping plane distance.
        /// </summary>
        public float nearClipPlane = 0.01f;

        /// <summary>
        /// 远裁剪面距离。
        /// Far clipping plane distance.
        /// </summary>
        public float farClipPlane = 1000f;

        /// <summary>
        /// 清除标志。
        /// Clear flags.
        /// </summary>
        public CameraClearFlags clearFlags = CameraClearFlags.SolidColor;

        /// <summary>
        /// 背景颜色（当 clearFlags 为 SolidColor 时使用）。
        /// Background color (used when clearFlags is SolidColor).
        /// </summary>
        public Color4 backgroundColor = new Color4(0.125f, 0.125f, 0.125f, 1f);

        /// <summary>
        /// 渲染路径。
        /// Rendering path.
        /// </summary>
        public CameraRenderPath renderPath = CameraRenderPath.Forward;

        /// <summary>
        /// 裁剪掩码（位掩码，用于按层过滤渲染对象）。
        /// Culling mask (bitmask for filtering objects by layer).
        /// -1 表示渲染所有层（默认）。
        /// </summary>
        public int cullingMask = -1;

        /// <summary>
        /// 视口矩形（归一化坐标 0~1）。
        /// Viewport rectangle in normalized coordinates (0~1).
        /// X, Y = 左下角位置；Width, Height = 视口尺寸。
        /// </summary>
        public Vector4 viewportRect = new Vector4(0f, 0f, 1f, 1f);

        /// <summary>
        /// 是否允许 HDR 渲染。
        /// Whether HDR rendering is allowed.
        /// </summary>
        public bool allowHDR = false;

        /// <summary>
        /// 是否允许 MSAA 抗锯齿。
        /// Whether MSAA anti-aliasing is allowed.
        /// </summary>
        public bool allowMSAA = true;

        /// <summary>
        /// 目标渲染纹理（null 表示渲染到屏幕）。
        /// Target render texture (null means render to screen).
        /// </summary>
        public GE_2DRenderTexture targetTexture = null;

        /// <summary>
        /// 相机渲染管线：每帧 Updata 时执行 Execute()，渲染结果写入 CameraTargerColorRT。
        /// Camera render pipeline: Execute() runs every Updata and writes into CameraTargerColorRT.
        /// </summary>
        public GE_CameraRenderPipline renderPipline = null;
        
        public void AddRenderPiplineAuto(GE_CameraRenderPipline pipline)
        {
            if (pipline == null)
            {
                Console.WriteLine($"Camera:{cameraName}  挂载渲染管线失败：pipline 为 null");
                return;
            }

            if (pipline.Program == null)
            {
                Console.WriteLine($"Camera:{cameraName}  挂载渲染管线时未绑定 GE_GameProgram，场景渲染将不可用");
            }

            renderPipline = pipline;
            renderPipline.Camera = this;
            renderPipline.InitPipline();
        }
        
        public void AddRenderPiplineByClass<T>(GE_GameProgram program) where T : GE_CameraRenderPipline, new()
        {
            renderPipline = new T
            {
                Program = program,
            };
            renderPipline.Camera = this;
            renderPipline.InitPipline();
        }

        #endregion

        #region Computed Matrices

        /// <summary>
        /// 视图矩阵（世界空间到相机空间）。
        /// View matrix (world space to camera space).
        /// </summary>
        public Matrix4 ViewMatrix { get; private set; } = Matrix4.Identity;

        /// <summary>
        /// 投影矩阵（相机空间到裁剪空间）。
        /// Projection matrix (camera space to clip space).
        /// </summary>
        public Matrix4 ProjectionMatrix { get; private set; } = Matrix4.Identity;

        /// <summary>
        /// VP 矩阵（View * Projection）。
        /// VP matrix (View * Projection).
        /// </summary>
        public Matrix4 VPMatrix { get; private set; } = Matrix4.Identity;

        /// <summary>
        /// 逆 VP 矩阵（用于屏幕到世界的转换）。
        /// Inverse VP matrix (for screen-to-world conversion).
        /// </summary>
        public Matrix4 InverseVPMatrix { get; private set; } = Matrix4.Identity;

        #endregion

        #region Aspect Ratio

        /// <summary>
        /// 当前宽高比。
        /// Current aspect ratio.
        /// </summary>
        public float aspectRatio { get; set; } = 16f / 9f;

        #endregion

        #region Lifecycle

        public GE_Camera()
        {
            this.name = "Camera";
        }

        public override void Start()
        {
            base.Start();

            if (isMainCamera)
            {
                Main = this;
            }

            _allCameras.Add(this);
            _allCameras.Sort((a, b) => a.depth.CompareTo(b.depth));

            UpdateMatrices();
        }

        public override void Updata(GameTime gameTime)
        {
            base.Updata(gameTime);

            if (!enabled)
            {
                return;
            }

            UpdateMatrices();

            if (renderPipline == null)
            {
                return;
            }

            renderPipline.Execute();
            renderPipline.Present();
        }

        public override void Ondestory()
        {
            _allCameras.Remove(this);

            if (Main == this)
            {
                Main = null;
            }

            base.Ondestory();
        }

        #endregion

        #region Matrix Update

        /// <summary>
        /// 更新视图矩阵和投影矩阵。
        /// Update view matrix and projection matrix.
        /// </summary>
        public void UpdateMatrices()
        {
            UpdateViewMatrix();
            UpdateProjectionMatrix();
        }

        private void UpdateVPMatrix()
        {
            VPMatrix = ViewMatrix * ProjectionMatrix;
            Matrix4.Invert(VPMatrix, out Matrix4 invVP);
            InverseVPMatrix = invVP;
        }

        /// <summary>
        /// 根据实际视口尺寸同步宽高比并重建矩阵。
        /// Synchronize the aspect ratio with the actual viewport size and rebuild matrices.
        /// </summary>
        /// <param name="width">视口宽度（像素）。Viewport width in pixels.</param>
        /// <param name="height">视口高度（像素）。Viewport height in pixels.</param>
        public void SetViewportSize(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            aspectRatio = (float)width / height;
            UpdateMatrices();
        }

        /// <summary>
        /// 根据 Transform 组件更新视图矩阵。
        /// Update view matrix based on Transform component.
        /// </summary>
        public void UpdateViewMatrix()
        {
            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform == null)
            {
                ViewMatrix = Matrix4.Identity;
                UpdateVPMatrix();
                return;
            }

            Vector3 position = transform.GetWorldPosition();
            Quaternion rotation = transform.rotation;

            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation).Normalized();
            Vector3 up = Vector3.Transform(Vector3.UnitY, rotation).Normalized();

            ViewMatrix = Matrix4.LookAt(position, position + forward, up);
            UpdateVPMatrix();
        }

        /// <summary>
        /// 根据相机参数更新投影矩阵。
        /// Update projection matrix based on camera parameters.
        /// </summary>
        public void UpdateProjectionMatrix()
        {
            if (projection == CameraProjection.Perspective)
            {
                ProjectionMatrix = Matrix4.CreatePerspectiveFieldOfView(
                    MathHelper.DegreesToRadians(fieldOfView),
                    aspectRatio,
                    nearClipPlane,
                    farClipPlane
                );
            }
            else
            {
                float orthoHeight = orthographicSize;
                float orthoWidth = orthoHeight * aspectRatio;

                ProjectionMatrix = Matrix4.CreateOrthographicOffCenter(
                    -orthoWidth, orthoWidth,
                    -orthoHeight, orthoHeight,
                    nearClipPlane,
                    farClipPlane
                );
            }

            UpdateVPMatrix();
        }

        #endregion

        #region Coordinate Conversion

        /// <summary>
        /// 将世界空间点转换到屏幕空间。
        /// Convert a world space point to screen space.
        /// </summary>
        /// <param name="worldPosition">世界空间坐标。World space position.</param>
        /// <param name="screenWidth">屏幕宽度。Screen width.</param>
        /// <param name="screenHeight">屏幕高度。Screen height.</param>
        /// <returns>屏幕空间坐标（像素）。Screen space coordinates in pixels.</returns>
        public Vector3 WorldToScreenPoint(Vector3 worldPosition, int screenWidth, int screenHeight)
        {
            Vector4 viewPos = WorldToViewportPoint(worldPosition);

            float x = viewPos.X * screenWidth;
            float y = viewPos.Y * screenHeight;
            float z = viewPos.Z;

            return new Vector3(x, y, z);
        }

        /// <summary>
        /// 将世界空间点转换到视口空间（xy 为 0~1 归一化坐标，z 为 -1~1 的 NDC 深度）。
        /// Convert a world space point to viewport space (xy normalized 0~1, z is NDC depth in -1~1).
        /// </summary>
        /// <param name="worldPosition">世界空间坐标。World space position.</param>
        /// <returns>视口空间坐标。Viewport space coordinates.</returns>
        public Vector4 WorldToViewportPoint(Vector3 worldPosition)
        {
            Vector4 worldPos = new Vector4(worldPosition, 1.0f);
            Vector4 clipPos = worldPos * VPMatrix;

            if (clipPos.W == 0f)
            {
                return new Vector4(0, 0, 0, 0);
            }

            Vector3 ndcPos = new Vector3(clipPos.X, clipPos.Y, clipPos.Z) / clipPos.W;

            float x = (ndcPos.X + 1f) * 0.5f;
            float y = (ndcPos.Y + 1f) * 0.5f;
            float z = ndcPos.Z;

            return new Vector4(x, y, z, clipPos.W);
        }

        /// <summary>
        /// 将屏幕空间点转换到世界空间（在指定深度平面上）。
        /// Convert a screen space point to world space (at a specified depth plane).
        /// </summary>
        /// <param name="screenPosition">屏幕空间坐标（像素）。Screen space position in pixels.</param>
        /// <param name="screenWidth">屏幕宽度。Screen width.</param>
        /// <param name="screenHeight">屏幕高度。Screen height.</param>
        /// <returns>世界空间坐标。World space position.</returns>
        public Vector3 ScreenToWorldPoint(Vector3 screenPosition, int screenWidth, int screenHeight)
        {
            float normalizedX = screenPosition.X / screenWidth;
            float normalizedY = screenPosition.Y / screenHeight;
            float normalizedZ = screenPosition.Z;

            return ViewportToWorldPoint(new Vector4(normalizedX, normalizedY, normalizedZ, 1f));
        }

        /// <summary>
        /// 将视口空间点（归一化坐标）转换到世界空间。
        /// Convert a viewport space point (normalized coordinates) to world space.
        /// </summary>
        /// <param name="viewportPosition">视口空间坐标。Viewport space position.</param>
        /// <returns>世界空间坐标。World space position.</returns>
        public Vector3 ViewportToWorldPoint(Vector4 viewportPosition)
        {
            float ndcX = viewportPosition.X * 2f - 1f;
            float ndcY = viewportPosition.Y * 2f - 1f;
            float ndcZ = viewportPosition.Z;

            Vector4 clipPos = new Vector4(ndcX, ndcY, ndcZ, 1f);
            Vector4 worldPos = clipPos * InverseVPMatrix;

            if (worldPos.W == 0f)
            {
                return Vector3.Zero;
            }

            return new Vector3(worldPos.X, worldPos.Y, worldPos.Z) / worldPos.W;
        }

        #endregion

        #region Raycasting

        /// <summary>
        /// 从屏幕点生成一条射线到世界空间。
        /// Create a ray from a screen point into world space.
        /// </summary>
        /// <param name="screenPosition">屏幕空间坐标（像素）。Screen space position in pixels.</param>
        /// <param name="screenWidth">屏幕宽度。Screen width.</param>
        /// <param name="screenHeight">屏幕高度。Screen height.</param>
        /// <returns>世界空间射线。World space ray.</returns>
        public Ray ScreenPointToRay(Vector3 screenPosition, int screenWidth, int screenHeight)
        {
            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform == null)
            {
                return new Ray(Vector3.Zero, Vector3.UnitZ);
            }

            Vector3 origin = transform.GetWorldPosition();

            Vector3 nearPoint = ScreenToWorldPoint(new Vector3(screenPosition.X, screenPosition.Y, -1f), screenWidth, screenHeight);
            Vector3 farPoint = ScreenToWorldPoint(new Vector3(screenPosition.X, screenPosition.Y, 1f), screenWidth, screenHeight);

            Vector3 direction = Vector3.Normalize(farPoint - nearPoint);

            return new Ray(origin, direction);
        }

        /// <summary>
        /// 从视口点（归一化坐标）生成一条射线到世界空间。
        /// Create a ray from a viewport point (normalized coordinates) into world space.
        /// </summary>
        /// <param name="viewportPosition">视口空间坐标。Viewport space position.</param>
        /// <returns>世界空间射线。World space ray.</returns>
        public Ray ViewportPointToRay(Vector4 viewportPosition)
        {
            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform == null)
            {
                return new Ray(Vector3.Zero, Vector3.UnitZ);
            }

            Vector3 origin = transform.GetWorldPosition();

            Vector3 nearPoint = ViewportToWorldPoint(new Vector4(viewportPosition.X, viewportPosition.Y, -1f, 1f));
            Vector3 farPoint = ViewportToWorldPoint(new Vector4(viewportPosition.X, viewportPosition.Y, 1f, 1f));

            Vector3 direction = Vector3.Normalize(farPoint - nearPoint);

            return new Ray(origin, direction);
        }

        #endregion

        #region Utility Methods

        /// <summary>
        /// 判断一个点是否在相机的视锥体内。
        /// Check if a point is inside the camera's view frustum.
        /// </summary>
        /// <param name="worldPosition">世界空间坐标。World space position.</param>
        /// <returns>如果点在视锥体内返回 true。True if the point is inside the frustum.</returns>
        public bool IsPointInView(Vector3 worldPosition)
        {
            Vector4 viewportPoint = WorldToViewportPoint(worldPosition);

            return viewportPoint.X >= 0f && viewportPoint.X <= 1f &&
                   viewportPoint.Y >= 0f && viewportPoint.Y <= 1f &&
                   viewportPoint.Z >= -1f && viewportPoint.Z <= 1f;
        }

        /// <summary>
        /// 判断一个层是否在相机的裁剪掩码内。
        /// Check if a layer is included in the camera's culling mask.
        /// </summary>
        /// <param name="layer">层索引。Layer index.</param>
        /// <returns>如果层应该被渲染返回 true。True if the layer should be rendered.</returns>
        public bool IsLayerVisible(int layer)
        {
            return (cullingMask & (1 << layer)) != 0;
        }

        /// <summary>
        /// 设置正交相机的尺寸（同时保持宽高比）。
        /// Set the orthographic size while maintaining aspect ratio.
        /// </summary>
        /// <param name="size">正交半高尺寸。Orthographic half-height size.</param>
        public void SetOrthoSize(float size)
        {
            orthographicSize = size;
            UpdateProjectionMatrix();
        }

        /// <summary>
        /// 设置透视相机的 FOV。
        /// Set the perspective camera's field of view.
        /// </summary>
        /// <param name="fov">视野角度（度）。Field of view in degrees.</param>
        public void SetFOV(float fov)
        {
            fieldOfView = MathHelper.Clamp(fov, 1f, 179f);
            UpdateProjectionMatrix();
        }

        /// <summary>
        /// 设置裁剪面。
        /// Set clipping planes.
        /// </summary>
        /// <param name="near">近裁剪面。Near clipping plane.</param>
        /// <param name="far">远裁剪面。Far clipping plane.</param>
        public void SetClipPlanes(float near, float far)
        {
            nearClipPlane = Math.Max(near, 0.001f);
            farClipPlane = Math.Max(far, nearClipPlane + 0.001f);
            UpdateProjectionMatrix();
        }

        /// <summary>
        /// 使相机朝向目标点。
        /// Make the camera look at a target point.
        /// </summary>
        /// <param name="target">目标点。Target point.</param>
        /// <param name="worldUp">世界上方向。World up vector.</param>
        public void LookAt(Vector3 target, Vector3 worldUp)
        {
            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform != null)
            {
                transform.LookAt(target, worldUp);
                UpdateViewMatrix();
            }
        }

        /// <summary>
        /// 将相机移动到目标位置并朝向目标点。
        /// Move camera to position and make it look at target.
        /// </summary>
        /// <param name="position">相机位置。Camera position.</param>
        /// <param name="target">目标点。Target point.</param>
        /// <param name="worldUp">世界上方向。World up vector.</param>
        public void SetPositionAndLookAt(Vector3 position, Vector3 target, Vector3 worldUp)
        {
            GE_Transform transform = gameObject.getComponent<GE_Transform>();
            if (transform != null)
            {
                transform.position = position;
                transform.LookAt(target, worldUp);
                UpdateMatrices();
            }
        }

        /// <summary>
        /// 计算视锥体的六个面（用于裁剪）。
        /// Calculate the six planes of the view frustum (for culling).
        /// </summary>
        /// <returns>六个平面数组。Array of six planes.</returns>
        public GE_Plane[] GetFrustumPlanes()
        {
            Matrix4 invVP = InverseVPMatrix;

            Vector3[] corners = new Vector3[8];

            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? -1f : 1f;
                float y = (i & 2) == 0 ? -1f : 1f;
                float z = (i & 4) == 0 ? -1f : 1f;

                Vector4 clip = new Vector4(x, y, z, 1f);
                Vector4 world = clip * invVP;
                corners[i] = new Vector3(world.X, world.Y, world.Z) / world.W;
            }

            GE_Plane[] planes = new GE_Plane[6];

            planes[0] = new GE_Plane(corners[0], corners[1], corners[3]);
            planes[1] = new GE_Plane(corners[4], corners[7], corners[5]);
            planes[2] = new GE_Plane(corners[0], corners[2], corners[4]);
            planes[3] = new GE_Plane(corners[1], corners[7], corners[3]);
            planes[4] = new GE_Plane(corners[0], corners[5], corners[1]);
            planes[5] = new GE_Plane(corners[2], corners[3], corners[7]);

            return planes;
        }

        #endregion

        #region Static Helpers

        /// <summary>
        /// 按深度排序所有相机。
        /// Sort all cameras by depth.
        /// </summary>
        public static void SortCamerasByDepth()
        {
            _allCameras.Sort((a, b) => a.depth.CompareTo(b.depth));
        }

        /// <summary>
        /// 获取指定深度的相机。
        /// Get camera at specified depth index.
        /// </summary>
        /// <param name="index">深度索引。Depth index.</param>
        /// <returns>指定索引的相机。Camera at the specified index.</returns>
        public static GE_Camera GetCameraByDepth(int index)
        {
            if (index >= 0 && index < _allCameras.Count)
            {
                return _allCameras[index];
            }
            return null;
        }

        /// <summary>
        /// 清除主相机引用。
        /// Clear the main camera reference.
        /// </summary>
        public static void ClearMainCamera()
        {
            Main = null;
        }

        #endregion
    }
}