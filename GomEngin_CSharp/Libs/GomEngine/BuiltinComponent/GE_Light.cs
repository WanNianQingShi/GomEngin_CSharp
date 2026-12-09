using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace GomEngin_CSharp.Libs.GomEngine.BuiltinComponent
{
    /// <summary>
    /// 光源类型。
    /// Light type.
    /// </summary>
    public enum LightType
    {
        /// <summary>
        /// 方向光：只有方向没有位置，光照强度不随距离衰减。
        /// Directional light: direction only, no distance attenuation.
        /// </summary>
        Directional,

        /// <summary>
        /// 点光源：向所有方向发光，按 Range 衰减。
        /// Point light: emits in all directions, attenuates by Range.
        /// </summary>
        Point,

        /// <summary>
        /// 聚光灯：在圆锥范围内发光，按 Range 与 SpotAngle 衰减。
        /// Spot light: emits inside a cone, attenuates by Range and SpotAngle.
        /// </summary>
        Spot,

        /// <summary>
        /// 面光源：矩形或圆盘发光区域。
        /// Area light: rectangular or disc emitting surface.
        /// </summary>
        Area
    }

    /// <summary>
    /// 面光源形状。
    /// Area light shape.
    /// </summary>
    public enum LightAreaShape
    {
        /// <summary>矩形。Rectangle.</summary>
        Rectangle,

        /// <summary>圆盘。Disc.</summary>
        Disc
    }

    /// <summary>
    /// 阴影类型。
    /// Shadow type.
    /// </summary>
    public enum LightShadowType
    {
        /// <summary>不投射阴影。No shadows.</summary>
        None,

        /// <summary>硬阴影（边缘锐利，开销较低）。Hard shadows (sharp edges, cheaper).</summary>
        Hard,

        /// <summary>软阴影（边缘柔和，开销较高）。Soft shadows (soft edges, more expensive).</summary>
        Soft
    }

    /// <summary>
    /// 光照渲染优先级。
    /// Light render priority.
    /// </summary>
    public enum LightRenderMode
    {
        /// <summary>由引擎按重要程度自动决定。Decided automatically by the engine.</summary>
        Auto,

        /// <summary>逐像素渲染，视觉质量优先。Per-pixel, quality first.</summary>
        Important,

        /// <summary>逐顶点渲染，性能优先。Per-vertex, performance first.</summary>
        NotImportant
    }

    /// <summary>
    /// 光源组件：对标 Unity 的 Light，按 <c>/Common/Lighting.glsl</c> 的 uniform 契约向全局着色器下发数据。
    /// Light component: Unity-like Light, delivers data to global shaders following the uniform contract of /Common/Lighting.glsl.
    /// </summary>
    /// <remarks>
    /// /Common/Lighting.glsl 由 GE_GameProgram.PrepareShaderIncludeFiles() 注册为命名字符串 "/Common/Lighting.glsl"，
    /// 由 GE_Shader 通过 glCompileShaderIncludeARB 解析 #include，因此本组件只需保证 uniform 名称与类型严格一致。
    /// 场景中所有启用的光源被压缩进固定长度的数组 uniform（上限 MaxLightCount = 9，与 GLSL 中的 MAX_LIGHTS 一致），
    /// 由 GE_GlobalShaderProperty 在每次绘制时统一下发，着色器通过 uLightNumber 得知有效光源数量。
    /// </remarks>
    public class GE_Light : GE_Component
    {
        #region Shader Contract

        /// <summary>
        /// 单帧最多上传的光源数量，必须与 /Common/Lighting.glsl 中的 MAX_LIGHTS 一致。
        /// Max lights uploaded per frame, must match MAX_LIGHTS in /Common/Lighting.glsl.
        /// </summary>
        public const int MaxLightCount = 9;

        /// <summary>
        /// 光源数量 uniform（int）。Light count uniform (int).
        /// </summary>
        public const string UniformLightNumber = "uLightNumber";

        /// <summary>
        /// 光源类型数组 uniform（int，取值与 LightType 枚举顺序一致：0/1/2/3）。
        /// Light type array uniform (int, matches LightType order: 0/1/2/3).
        /// </summary>
        public const string UniformLightType = "uLightType";

        /// <summary>
        /// 光源方向数组 uniform（vec3，世界空间，着色点指向光源）。
        /// Light direction array uniform (vec3, world space, surface-to-light).
        /// </summary>
        public const string UniformLightDirWS = "uLightDirWS";

        /// <summary>
        /// 光源颜色数组 uniform（vec4：xyz = 颜色，w = 强度）。
        /// Light color array uniform (vec4: xyz = color, w = intensity).
        /// </summary>
        public const string UniformLightColor = "uLightColor";

        /// <summary>
        /// 光照范围数组 uniform（float）。Light range array uniform (float).
        /// </summary>
        public const string UniformRange = "uRange";

        /// <summary>
        /// 聚光灯锥体底部的全角度数组 uniform（float，度）。
        /// Spot cone full angle array uniform (float, degrees).
        /// </summary>
        public const string UniformSpotAngle = "uSpotAngle";

        /// <summary>
        /// 聚光灯内锥与外锥的比例数组 uniform（float，0~1）。
        /// Spot inner/outer cone ratio array uniform (float, 0~1).
        /// </summary>
        public const string UniformSpotInnerRatio = "uSpotInnerRatio";

        /// <summary>
        /// 环境光颜色 uniform（定义在 /Common/Lighting.glsl 中，不属于单个光源）。
        /// Ambient color uniform (declared in /Common/Lighting.glsl, not owned by a single light).
        /// </summary>
        public const string UniformAmbientColor = "uAmbientColor";

        /// <summary>
        /// 光照公共块的虚拟路径（以 '/' 开头）。
        /// Virtual path of the shared lighting include block (must start with '/').
        /// </summary>
        public const string ShaderIncludePath = "/Common/Lighting.glsl";

        #endregion

        #region Static

        private static readonly List<GE_Light> _allLights = new List<GE_Light>();

        /// <summary>
        /// 场景中所有已启动的光源（按启动顺序）。
        /// All started lights in the scene (in startup order).
        /// </summary>
        public static IReadOnlyList<GE_Light> AllLights => _allLights.AsReadOnly();

        /// <summary>
        /// 最近一次上传的有效光源数量（不会超过 MaxLightCount）。
        /// Number of valid lights uploaded last time (never exceeds MaxLightCount).
        /// </summary>
        public static int LightNumber { get; private set; }

        // 复用缓冲区避免每帧分配；GE_GlobalShaderProperty 保存的是引用，修改后在下次绘制时生效
        private static readonly int[] _lightTypeBuffer = new int[MaxLightCount];
        private static readonly Vector3[] _lightDirBuffer = new Vector3[MaxLightCount];
        private static readonly Vector4[] _lightColorBuffer = new Vector4[MaxLightCount];
        private static readonly float[] _rangeBuffer = new float[MaxLightCount];
        private static readonly float[] _spotAngleBuffer = new float[MaxLightCount];
        private static readonly float[] _spotInnerRatioBuffer = new float[MaxLightCount];

        #endregion

        #region Light Settings

        /// <summary>
        /// 光源类型。默认方向光。
        /// Light type. Directional by default.
        /// </summary>
        public LightType type = LightType.Directional;

        /// <summary>
        /// 光源启用状态。
        /// Whether this light is enabled.
        /// </summary>
        public bool enabled = true;

        /// <summary>
        /// 光照范围（仅 Point / Spot / Area 生效）。
        /// Light range (Point / Spot / Area only).
        /// </summary>
        public float range = 10f;

        /// <summary>
        /// 聚光灯锥体底部的全角度（度，仅 Spot 生效）。
        /// Full angle at the base of the spot cone in degrees (Spot only).
        /// </summary>
        public float spotAngle = 30f;

        /// <summary>
        /// 聚光灯内锥与外锥的比例，用于计算内锥角（0~1）。
        /// Ratio between inner and outer spot cone, used to derive the inner angle (0~1).
        /// </summary>
        public float spotInnerRatio = 0.8f;

        /// <summary>
        /// 面光源形状（仅 Area 生效）。
        /// Area light shape (Area only).
        /// </summary>
        public LightAreaShape areaShape = LightAreaShape.Rectangle;

        /// <summary>
        /// 面光源尺寸（仅 Area 生效，X/Y 为矩形宽高或圆盘直径）。
        /// Area light size (Area only, X/Y for rectangle extents or disc diameter).
        /// </summary>
        public Vector2 areaSize = Vector2.One;

        /// <summary>
        /// 光源颜色（线性空间）。
        /// Light color (linear space).
        /// </summary>
        public Vector3 color = Vector3.One;

        /// <summary>
        /// 光源强度。方向光建议默认 0.5，其他类型建议 1。
        /// Light intensity. 0.5 is recommended for directional, 1 for the others.
        /// </summary>
        public float intensity = 0.5f;

        /// <summary>
        /// 间接光乘数：小于 1 时每次反弹变暗，大于 1 时每次反弹变亮，0 表示只发射直接光。
        /// Indirect multiplier: below 1 dims each bounce, above 1 brightens it, 0 means direct light only.
        /// </summary>
        public float indirectMultiplier = 1f;

        /// <summary>
        /// 光照渲染优先级。
        /// Light render priority.
        /// </summary>
        public LightRenderMode renderMode = LightRenderMode.Auto;

        /// <summary>
        /// 剔除掩码：哪些层受此光源影响（-1 表示全部）。
        /// Culling mask: which layers are affected by this light (-1 means all).
        /// </summary>
        public int cullingMask = -1;

        #endregion

        #region Shadows

        /// <summary>
        /// 阴影类型。
        /// Shadow type.
        /// </summary>
        public LightShadowType shadowType = LightShadowType.None;

        /// <summary>
        /// 阴影强度（0~1）。
        /// Shadow strength (0~1).
        /// </summary>
        public float shadowStrength = 1f;

        /// <summary>
        /// 阴影贴图分辨率（像素）。
        /// Shadow map resolution in pixels.
        /// </summary>
        public int shadowResolution = 1024;

        /// <summary>
        /// 阴影偏置（0~2），用于避免自阴影瑕疵。
        /// Shadow bias (0~2), avoids self-shadowing artifacts.
        /// </summary>
        public float shadowBias = 0.05f;

        /// <summary>
        /// 法线偏置（0~3），沿表面法线收缩阴影投射面。
        /// Normal bias (0~3), shrinks shadow casters along the surface normal.
        /// </summary>
        public float shadowNormalBias = 0.4f;

        /// <summary>
        /// 渲染阴影时的近裁剪面（0.1~10）。
        /// Near clip plane used when rendering shadows (0.1~10).
        /// </summary>
        public float shadowNearPlane = 0.2f;

        #endregion

        #region Other Settings

        /// <summary>
        /// Cookie 遮罩纹理：通过它投射带图案的光照。
        /// Cookie mask texture: casts patterned illumination through it.
        /// </summary>
        public GE_2DRenderTexture cookie;

        /// <summary>
        /// 是否绘制直径为 Range 的光球形光晕。
        /// Whether to draw a spherical halo with diameter equal to Range.
        /// </summary>
        public bool drawHalo = false;

        #endregion

        #region Lifecycle

        public GE_Light()
        {
            this.name = "Light";
        }

        public override void Start()
        {
            base.Start();

            if (!_allLights.Contains(this))
            {
                _allLights.Add(this);
            }

            // 首帧渲染前也保证数组 uniform 已就绪
            UploadAllLights();
        }

        public override void Updata(GameTime gameTime)
        {
            base.Updata(gameTime);

            // 数组 uniform 必须整批上传，所以每个光源都触发一次；每帧最多 9 个光源，开销可忽略
            SyncGlobalUniforms();
        }

        public override void Ondestory()
        {
            _allLights.Remove(this);
            UploadAllLights();

            base.Ondestory();
        }

        #endregion

        #region Uniform Delivery

        /// <summary>
        /// 将当前光源列表整批写入全局数组 uniform，由 GE_Material 在绘制时统一下发。
        /// Push the whole light list into global array uniforms, delivered by GE_Material during drawing.
        /// </summary>
        public static void SyncGlobalUniforms()
        {
            UploadAllLights();
        }

        /// <summary>
        /// 立即收集并上传全部光源；超出 MaxLightCount 的光源会被忽略。
        /// Collect and upload all lights immediately; lights beyond MaxLightCount are ignored.
        /// </summary>
        public static void UploadAllLights()
        {
            int count = 0;

            for (int i = 0; i < _allLights.Count && count < MaxLightCount; i++)
            {
                GE_Light light = _allLights[i];
                if (light == null || !light.enabled)
                {
                    continue;
                }

                if (light.gameObject != null && !light.gameObject.active)
                {
                    continue;
                }

                _lightTypeBuffer[count] = (int)light.type;
                _lightDirBuffer[count] = light.GetLightDirectionWS();
                _lightColorBuffer[count] = new Vector4(light.color.X, light.color.Y, light.color.Z, light.intensity);
                _rangeBuffer[count] = light.range;
                _spotAngleBuffer[count] = light.spotAngle;
                _spotInnerRatioBuffer[count] = light.spotInnerRatio;
                count++;
            }

            LightNumber = count;

            GE_GlobalShaderProperty.SetGlobalInt(UniformLightNumber, count);
            GE_GlobalShaderProperty.SetGlobalIntArray(UniformLightType, _lightTypeBuffer);
            GE_GlobalShaderProperty.SetGlobalVector3Array(UniformLightDirWS, _lightDirBuffer);
            GE_GlobalShaderProperty.SetGlobalVector4Array(UniformLightColor, _lightColorBuffer);
            GE_GlobalShaderProperty.SetGlobalFloatArray(UniformRange, _rangeBuffer);
            GE_GlobalShaderProperty.SetGlobalFloatArray(UniformSpotAngle, _spotAngleBuffer);
            GE_GlobalShaderProperty.SetGlobalFloatArray(UniformSpotInnerRatio, _spotInnerRatioBuffer);
        }

        /// <summary>
        /// 设置全局环境光颜色（uAmbientColor 定义在 /Common/Lighting.glsl 中）。
        /// Set the global ambient color (uAmbientColor is declared in /Common/Lighting.glsl).
        /// </summary>
        public static void SetGlobalAmbient(Vector3 ambientColor)
        {
            GE_GlobalShaderProperty.SetGlobalVector3(UniformAmbientColor, ambientColor);
        }

        #endregion

        #region Queries

        /// <summary>
        /// 获取世界空间光照方向（着色点指向光源，即 Transform.Forward 的反向）。
        /// Point / Spot / Area 暂未提供逐光源世界位置，同样用该方向作为光轴近似。
        /// Get the world-space light direction (surface-to-light, i.e. the opposite of Transform.Forward).
        /// Point / Spot / Area have no per-light world position yet, so this direction doubles as their light axis.
        /// </summary>
        public Vector3 GetLightDirectionWS()
        {
            GE_Transform transform = gameObject?.getComponent<GE_Transform>();
            if (transform == null)
            {
                return Vector3.UnitY;
            }

            Vector3 direction = -transform.Forward;
            return direction.LengthSquared <= 1e-8f ? Vector3.UnitY : direction.Normalized();
        }

        /// <summary>
        /// 获取世界空间位置（Point / Spot / Area 的发射中心）。
        /// Get the world-space position (emission center for Point / Spot / Area).
        /// </summary>
        public Vector3 GetWorldPosition()
        {
            GE_Transform transform = gameObject?.getComponent<GE_Transform>();
            return transform?.GetWorldPosition() ?? Vector3.Zero;
        }

        /// <summary>
        /// 获取聚光灯外锥半角（弧度）。
        /// Get the outer spot cone half angle in radians.
        /// </summary>
        public float GetSpotOuterHalfAngleRadians()
        {
            return MathHelper.DegreesToRadians(spotAngle) * 0.5f;
        }

        /// <summary>
        /// 获取聚光灯内锥与外锥的余弦阈值，用于平滑边缘衰减。
        /// Get the cosine thresholds of the inner and outer spot cone for smooth edge falloff.
        /// </summary>
        public void GetSpotConeCosines(out float cosOuter, out float cosInner)
        {
            float outer = GetSpotOuterHalfAngleRadians();
            float inner = outer * MathHelper.Clamp(spotInnerRatio, 0f, 1f);
            cosOuter = MathF.Cos(outer);
            cosInner = MathF.Cos(inner);
        }

        /// <summary>
        /// 判断某个层是否受此光源影响。
        /// Check whether a layer is affected by this light.
        /// </summary>
        public bool AffectsLayer(int layer)
        {
            return (cullingMask & (1 << layer)) != 0;
        }

        #endregion
    }
}