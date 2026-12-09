# 光源 Light

## 属性

### 光源设置

| 属性（中英） | 功能（中英对照） |
|---|---|
| 类型 / Type | 中文：当前光源类型。可能值为 Directional、Point、Spot 和 Area（Rectangle 或 Disc 光源）。有关这些值的信息，请参阅光源类型。<br>English: The current type of light. Possible values are Directional, Point, Spot and Area (Rectangle or Disc light). For information on these values, see Types of Light. |
| 范围 / Range | 中文：定义从对象中心发出的光传播的距离（仅 Point 和 Spot 光源）。<br>English: Define how far the light emitted from the center of the object travels (Point and Spot lights only). |
| 聚光灯角度 / Spot Angle | 中文：定义聚光灯锥体底部的角度（以度为单位）（仅 Spot 光源）。<br>English: Define the angle (in degrees) at the base of a spot light’s cone (Spot light only). |
| 颜色 / Color | 中文：使用拾色器来设置发光的颜色。<br>English: Use the color picker to set the color of the light. |
| 强度 / Intensity | 中文：设置光源亮度。Directional 光源默认值为 0.5。Point、Spot 或 Area（Rectangle 或 Disc）光源默认值为 1。<br>English: Set the brightness of the light. The default value for a Directional light is 0.5. The default value for a Point, Spot or Area (Rectangle or Disc) light is 1. |
| 间接乘数 / Indirect Multiplier | 中文：使用此值改变间接光强度。如果将 Indirect Multiplier 设置为小于 1 的值，反射光每次反弹都会变暗。大于 1 的值会使光每次反弹更亮。例如，当阴影中的暗表面（如洞穴内部）需要更亮以显示细节时，这很有用。如果要使用 Enlighten Realtime Global Illumination，但希望限制单个实时光源使其仅发射直接光，请将其 Indirect Multiplier 设置为 0。<br>English: Use this value to vary the intensity of indirect light. If you set Indirect Multiplier to a value lower than 1, the bounced light becomes dimmer with every bounce. A value higher than 1 makes light brighter with each bounce. This is useful, for example, when a dark surface in shadow (such as the interior of a cave) needs to be brighter to make detail visible. If you want to use Enlighten Realtime Global Illumination, but want to limit a single real-time Light so that it only emits direct light, set its Indirect Multiplier to 0. |

### 阴影 / Shadows

| 属性（中英） | 功能（中英对照） |
|---|---|
| 阴影类型 / Shadow Type | 中文：确定此光源投射硬阴影、软阴影还是完全不投射阴影。硬阴影产生边缘锐利的阴影。与软阴影相比，硬阴影不真实，但处理开销更少，在许多用途中可以接受。软阴影还倾向于减少阴影贴图的“块状”锯齿效应。<br>English: Determine whether this Light casts Hard Shadows, Soft Shadows, or no shadows at all. Hard Shadows produces shadows with a sharp edge. Hard shadows aren’t realistic compared to Soft Shadows but they involve less processing, and are acceptable for many purposes. Soft shadows also tend to reduce the “blocky” aliasing effect from the shadow map. |
| 烘焙阴影角度 / Baked Shadow Angle | 中文：如果 Mode 设置为 Baked 或 Mixed，Type 设置为 Directional，Shadow Type 设置为 Soft Shadows，此属性会为阴影边缘添加一些人工柔化，使其看起来更自然。<br>English: If Mode is set to Baked or Mixed, Type is set to Directional, and Shadow Type is set to Soft Shadows, this property adds some artificial softening to the edges of shadows and gives them a more natural look. |
| 烘焙阴影半径 / Baked Shadow Radius | 中文：如果 Mode 设置为 Baked 或 Mixed，Type 设置为 Point 或 Spot，Shadow Type 设置为 Soft Shadows，此属性会为阴影边缘添加一些人工柔化，使其看起来更自然。<br>English: If Mode is set to Baked or Mixed, Type is set to Point or Spot, and Shadow Type is set to Soft Shadows, this property adds some artificial softening to the edges of shadows and gives them a more natural look. |

#### 实时阴影 / Realtime Shadows


| 属性（中英） | 功能（中英对照） |
|---|---|
| 强度 / Strength | 中文：使用滑动条来控制此光源所投射阴影的暗度（以 0 和 1 之间的值表示）。默认情况下，此值设置为 1。<br>English: Use the slider to control the darkness of the shadows cast by this Light (as a value between 0 and 1). By default, this is set to 1. |
| 分辨率 / Resolution       | 中文：控制阴影贴图的渲染分辨率。较高的分辨率会增加阴影的保真度，但需要更多的 GPU 时间和内存使用量。<br>English: Control the rendering resolution of the shadow map. Higher resolutions increase shadow fidelity but require more GPU time and memory usage. |
| 偏置 / Bias | 中文：使用滑动条控制阴影从光源推开的距离，定义为 0 到 2 之间的值。这有助于避免错误的自阴影瑕疵。有关更多信息，请参阅阴影故障排除。默认设置为 0.05。<br>English: Use the slider to control the distance at which shadows are pushed away from the light, defined as a value between 0 and 2. This is useful for avoiding false self-shadowing artifacts. See Shadow troubleshooting for more information. This is set to 0.05 by default. |
| 法线偏置 / Normal Bias | 中文：使用滑动条来控制阴影投射面沿着表面法线收缩的距离（定义为 0 到 3 之间的值）。这可用于避免错误的自阴影瑕疵。请参阅关于阴影贴图和 Bias 属性的文档以了解更多信息。默认情况下，该值设置为 0.4。<br>English: Use the slider to control the distance by which shadow-casting surfaces are shrunk along the surface normal (defined as a value between 0 and 3). This is useful for avoiding false self-shadowing artifacts. See the documentation on shadow maps and the Bias property for more information. By default, this value is set to 0.4. |
| 近裁剪面 / Near Plane | 中文：使用滑动条控制渲染阴影时近裁剪平面的值，定义为 0.1 到 10 之间的值。此值被钳制为 0.1 单位或光源 Range 属性的 1%，以较低者为准。默认设置为 0.2。<br>English: Use the slider to control the value for the near clip plane when rendering shadows, defined as a value between 0.1 and 10. This value is clamped to 0.1 units or 1% of the light’s Range property, whichever is lower. This is set to 0.2 by default. |

### 其他设置 / Other Settings

| 属性（中英） | 功能（中英对照） |
|---|---|
| Cookie 遮罩 / Cookie | 中文：指定一个纹理遮罩，阴影通过它投射（例如，用于创建剪影或光源的图案化照明）。有关更多信息，请参阅 Cookies。<br>English: Specify a Texture mask through which shadows are cast (for example, to create silhouettes, or patterned illumination for the Light). For more information, see Cookies. |
| 绘制光晕 / Draw Halo | 中文：勾选此框可绘制直径为 Range 值的光球形光晕。也可以使用 Halo 组件实现此效果。注意，Halo 组件是在 Light 组件的光晕之外额外绘制的，并且 Halo 组件的 Size 参数决定其半径，而不是直径。<br>English: Tick this box to draw a spherical Halo of light with a diameter equal to the Range value. You can also use the Halo component to achieve this. Note that the Halo component is drawn in addition to the halo from the Light component, and that the Halo component’s Size parameter determines its radius, not its diameter. |
| 光晕 / Flare | 中文：如果要在光源位置渲染光晕，请将资源置于此字段中以用作其源。<br>English: If you want to set a flare to render at the light’s position, place the asset in this field to use as its source. |
| 渲染模式 / Render Mode | 中文：使用此下拉选单来设置所选光源的渲染优先级。这会影响光照保真度和性能。<br>English: Use this drop-down to set the render priority of the selected Light. This affects lighting fidelity and performance. |
| 剔除遮罩 / Culling Mask | 中文：使用此属性可选择性排除对象组，使其不受光源影响。有关更多信息，请参阅层。<br>English: Use this property to selectively exclude groups of objects from being affected by the Light. For more information, see Layers. |