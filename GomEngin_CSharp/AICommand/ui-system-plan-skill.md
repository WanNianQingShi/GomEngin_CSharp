---
name: "gomengine-ui-system-plan"
description: "GomEngine 的 UI 系统设计与实施计划：架构、分阶段任务、文件清单、API 草案、集成改动点、验证与风险。当用户要求为 GomEngine 设计/实现 UI 系统，或编写 UI 组件、排查 UI 渲染与事件问题时调用。"
---

# GomEngine UI 系统设计与实施计划

> 本文是给 AI/开发者执行的“施工图”，不是已完成的功能说明。按阶段落地，每阶段都有验收标准。
> 基于仓库现状：C# 12 / .NET 10 / OpenTK 4.9.4，Unity 风格 GameObject/Component 架构，渲染由相机管线在 `Updata()` 内完成。

---

## 1. 目标与非目标

### 目标
- 屏幕空间（Screen Space Overlay）UI：面板、图片、文本、按钮、布局容器、滚动/遮罩。
- 与现有引擎风格一致：`GE_` 前缀、`GE_Component` 生命周期、`Scene.sceneAssets` 代码构建。
- 可组合渲染：UI 作为渲染任务接入相机管线，不破坏现有 3D 渲染与后处理链。
- 可交互：鼠标悬停/按下/点击/拖拽/滚轮事件分发到控件。
- 分阶段交付，每阶段可独立运行验证。

### 非目标（首版明确不做）
- 编辑器/序列化（引擎本身是纯代码构建场景）。
- 输入框、IME 中文输入、无障碍、富文本。
- 世界空间 UI（diegetic UI）——放到 Phase 4 可选。
- 动画系统（Tween）——只预留接口，不实现。

---

## 2. 现状事实（设计约束）

| 事实 | 位置 | 对 UI 设计的影响 |
|---|---|---|
| 渲染发生在 `GE_Camera.Updata()` 内：`renderPipline.Execute()` → `Present()` | `Engine/GE_Camera.cs`、`Engine/GE_CameraRenderPipline.cs` | UI 必须在渲染前完成布局/事件；UI 绘制要作为管线内的 RendTask |
| 组件回调通过反射按方法名调用，拼写是 `Updata` | `Engine/GE_GameObjectLoopRun.cs` | 新组件必须叫 `Updata`，不能写成 `Update` |
| `GE_Component.Start()` 负责把 `firstTimeRun` 置 false | `Engine/GE_Component.cs` | 自定义组件 `Start` 必须调用 `base.Start()` |
| `GE_GameObject` 构造时自动附带 `GE_GameObjectProps` + `GE_Transform` | `Engine/GE_GameObject.cs` | UI 对象也会带一个 3D Transform；UI 不应复用它做布局 |
| 组件表是 `Dictionary<Type, object>`，同类型默认不可重复添加 | `Engine/GE_GameObject.cs` | 一个 GameObject 只能挂一个同类型 UI 组件；多个元素用子 GameObject |
| 输入只有键盘 + 手柄，`GE_Input` 无鼠标 | `Input/GE_Input.cs` | 必须先扩展鼠标输入 |
| 输入注入发生在示例程序的 `RunComponentQueue` 覆盖里 | `Program/GE_SimpleMeshRendProgram.cs` | UI 更新必须排在输入注入之后 |
| `GraphicTool.Blit` 会 `GL.Clear` 目标颜色+深度 | `Engine/GE_RenderTexture.cs` | UI 叠加**不能**复用 Blit，必须新写“不清屏 + 混合”的绘制路径 |
| `GE_2DRenderTexture` 构造/`Create()` 一定建 FBO + 深度 RBO | `Engine/GE_RenderTexture.cs` | 纯纹理（图片、字体图集）另建轻量 `GE_Texture2D`，避免浪费 FBO |
| `GE_Material.MaterialProperty.TextureProperties` 支持直接传 GL 纹理 ID | `Engine/GE_Material.cs` | UI 纹理可以直接通过材质绑定，无需 RT 包装 |
| `GE_Shader` 每次构造都会编译/链接，并自动插入 `#version` + include 扩展 | `Engine/GE_Shader.cs` | UI 着色器与材质必须缓存，不能每帧/每元素 new |
| 场景渲染固定用 `GE_Camera.Main` 的 VP 矩阵 | `Engine/GE_MeshRendTask.cs` | 屏幕空间 UI 不需要相机矩阵，独立计算像素→NDC 即可 |
| 屏幕尺寸静态保存在 `GE_Camera.ScreenWidth/Height`，随窗口/Framebuffer 同步 | `BuiltinComponent/GE_Camera.cs`、`Engine/GE_GameProgram.cs` | UI 画布尺寸以此为准；鼠标坐标需按 DPI 缩放映射到 Framebuffer 像素 |

---

## 3. 总体架构

```
┌──────────────────────────────────────────────────────────────┐
│ 数据层（场景内 GameObject/Component）                          │
│  GE_UICanvas  GE_UIRectTransform  GE_UIImage  GE_UIText  ... │
└───────────────▲──────────────────────────────┬───────────────┘
                │ 布局/脏标记                    │ 可见元素+几何
┌───────────────┴──────────────────────────────▼───────────────┐
│ 更新层：GE_UISystem（每帧一次，在组件循环与渲染之前）           │
│  1) Layout Rebuild（脏标记驱动）                               │
│  2) Hit Test + 指针事件分发（GE_UIEventSystem）                 │
│  3) 控件状态迁移（hover/pressed/disabled → 触发重绘）           │
└───────────────▲──────────────────────────────┬───────────────┘
                │ 鼠标状态                      │ 顶点缓冲（NDC/UV/Color）
┌───────────────┴──────────────────────────────▼───────────────┐
│ 渲染层：GE_UIRendTask（相机管线 Execute 的最后一个任务）        │
│  绑定最终 RT → 关闭深度 → 开混合 → 按 Canvas 排序 → 批量绘制    │
└──────────────────────────────┬───────────────────────────────┘
                               │
┌──────────────────────────────▼───────────────────────────────┐
│ 输入层：GE_Input 扩展（键盘/手柄/鼠标 + DPI 映射）              │
└──────────────────────────────────────────────────────────────┘
```

分层原则：
- **UI 不依赖相机**：屏幕空间 UI 直接使用像素坐标，渲染任务只拿目标 RT 与屏幕尺寸。
- **UI 不污染 3D**：不复用 `GE_Transform` 的父子链，UI 自己维护矩形层级。
- **UI 不改变既有渲染契约**：`uMVP/uModel/uView/uProjection` 等约定保持不动。

---

## 4. 关键设计决策（含推荐与备选）

| 编号 | 决策 | 推荐方案 | 备选/理由 |
|---|---|---|---|
| D1 | 坐标系统 | 像素坐标，原点左上、y 向下；绘制时 CPU 转 NDC | 也可直接传 NDC，但布局/命中测试仍需像素 |
| D2 | 层级 | GameObject + `GE_UIRectTransform`（自带 Parent/children，忽略 `GE_Transform`） | 复用 `GE_Transform.Parent` 会与 3D 世界坐标冲突 |
| D3 | 渲染接入 | 新增 `GE_UIRendTask`，挂在相机管线 `Execute()` 末尾，直接绘制进 `CameraTargetColorRT` | 备选：`OnRenderFrame` 里画到默认帧缓冲（更简单但无法被 RT/后处理包含，且与 Present 双路径） |
| D4 | 文本 | Phase 1 引入 `StbTrueTypeSharp`（纯 C#，无原生依赖）做动态字形图集 | 备选：预烘焙位图字体（PNG + 度量 JSON，仅用现有 StbImageSharp，零新依赖，但字体固定、中文体积大） |
| D5 | 纹理 | 新增轻量 `GE_Texture2D`（仅纹理，无 FBO），供图片与字体图集使用 | 也可扩展 `GE_2DRenderTexture` 加 `EnableFBO` 开关，但改动面更大 |
| D6 | 批处理 | 按“同一纹理 + 同一着色器”合并为一次 DrawElements；顶点含 per-vertex 颜色 | 首版可每元素一次 Draw，但引擎已有“每帧即绘即删 VAO/VBO”的性能债，UI 应尽早避免 |
| D7 | 事件系统 | 静态 `GE_UIEventSystem` + 画布注册表，指针命中按“排序号降序 + 层级逆序” | 不做逐 GameObject 的碰撞体；屏幕空间 UI 用矩形命中即可 |

---

## 5. 详细设计

### 5.1 GE_UIRectTransform（矩形布局核心）

字段（对齐 Unity 语义，但用像素）：

```csharp
public class GE_UIRectTransform : GE_Component
{
    public Vector2 anchorMin = Vector2.Zero;     // 0~1，相对父矩形
    public Vector2 anchorMax = Vector2.Zero;     // 0~1
    public Vector2 pivot = new Vector2(0.5f, 0.5f);// 0~1，自身锚点
    public Vector2 anchoredPosition = Vector2.Zero;// 相对 anchor 参考点的偏移
    public Vector2 sizeDelta = Vector2.Zero;     // 尺寸增量
    public Vector2 offsetMin, offsetMax;         // 由上面推导/反推
    public Vector2 scale = Vector2.One;
    public float rotationDegrees = 0f;

    public GE_UIRectTransform Parent { get; private set; }
    public List<GE_UIRectTransform> Children { get; } = new();
    public Rect RectInPixels { get; private set; } // 最终屏幕像素矩形（左上原点）
}
```

计算规则（父矩形已知时）：

```
anchorRefMin = parentRect.min + anchorMin * parentRect.size
anchorRefMax = parentRect.min + anchorMax * parentRect.size
size         = (anchorRefMax - anchorRefMin) + sizeDelta
min          = anchorRefMin + anchoredPosition - pivot * size
```

- Canvas 根节点：父矩形 = `(0,0,ScreenWidth,ScreenHeight)`。
- 提供便捷 API：`SetRectTopLeft(x, y, w, h)`、`SetStretchAll(offset)`、`SetAnchoredPosition`。
- `rotationDegrees/scale` 仅影响绘制四边形顶点（CPU 2D 变换），不影响命中测试的简单实现（首版命中用轴对齐矩形；旋转元素命中可后续用逆变换精确化）。
- 变更时置 `layoutDirty`，由 `GE_UISystem` 统一重建；**不要在 `Updata` 里直接重算**。

> 注意：UI 元素 GameObject 会自动带 `GE_Transform`，忽略即可，不要混用两套层级。

### 5.2 GE_UICanvas 与排序

```csharp
public class GE_UICanvas : GE_Component
{
    public int sortingOrder = 0;            // 大者后画（在上层）
    public Vector2 referenceResolution = new Vector2(1920, 1080);
    public bool pixelPerfect = false;
    public GE_UIRectTransform Root;         // 画布矩形 = 屏幕像素
}
```

- Canvas 在 `Start()` 中向 `GE_UISystem` 注册；`Ondestory()` 中注销。
  - ⚠️ 现有 `Ondestory` 由终结器 `~GE_Component` 触发，不可靠；计划在 Phase 0 增加显式 `GE_GameObject.Destroy()` 或 `GE_UISystem.RemoveCanvas(canvas)`，示例程序退出时手动清理。
- 绘制顺序：`sortingOrder` 升序 → 画布内深度优先前序遍历（兄弟按 Children 顺序）。
- 命中顺序：`sortingOrder` 降序 → 元素逆序（最后画的先命中）。
- 元素归属画布：沿 `GE_UIRectTransform.Parent` 向上找到带 `GE_UICanvas` 的 GameObject；找不到则报错提示。
- `active`：`GameObject.active == false` 或 UI 组件 `active == false` 均不参与布局/绘制/命中。

### 5.3 UI 着色器与 GE_UIRendTask

新增资源：

```
Assets/Shader/UI/UI.vert
Assets/Shader/UI/UI.frag
Assets/Shader/UI/UIText.frag        # 字体图集（R8）专用变体
```

`UI.vert`（位置直接是 NDC，CPU 已完成像素→NDC）：

```glsl
#include "/Common/UIInput.glsl"   // 或直接写 layout(location=...)

layout (location = 0) in vec2 aPos;    // NDC (-1~1)
layout (location = 1) in vec2 aUV;
layout (location = 2) in vec4 aColor;

out vec2 uv;
out vec4 color;

void main()
{
    uv = aUV;
    color = aColor;
    gl_Position = vec4(aPos, 0.0, 1.0);
}
```

`UI.frag`：

```glsl
in vec2 uv;
in vec4 color;
out vec4 FragColor;

uniform sampler2D uTexture0;
uniform int uUseTexture;   // 0=纯色矩形，1=纹理

void main()
{
    vec4 tex = (uUseTexture == 1) ? texture(uTexture0, uv) : vec4(1.0);
    FragColor = tex * color;   // 直通 alpha，混合用 SrcAlpha/OneMinusSrcAlpha
}
```

文本变体（图集为单通道 alpha）：

```glsl
uniform sampler2D uTexture0;
uniform int uUseTexture;
void main()
{
    float a = texture(uTexture0, uv).r;
    FragColor = vec4(color.rgb, color.a * a);
}
```

`GE_UIRendTask` 伪代码（**不复用 GraphicTool.Blit**）：

```csharp
public class GE_UIRendTask
{
    public void Rend(GE_2DRenderTexture target)
    {
        if (target == null) return;

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, target.FBO);
        GL.Viewport(0, 0, target.Width, target.Height);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        foreach (var canvas in GE_UISystem.CanvasesSorted())
        {
            foreach (var element in canvas.EnumerateDrawOrder())   // 深度优先前序
            {
                if (!element.Visible) continue;
                if (element.ClipRect != null)                       // 遮罩：scissor 交集
                {
                    GL.Enable(EnableCap.ScissorTest);
                    GL.Scissor(ToBottomLeft(element.ClipRect, target.Height));
                }
                DrawElement(element);                               // 批量或逐个 DrawElements
                GL.Disable(EnableCap.ScissorTest);
            }
        }

        GL.Disable(EnableCap.Blend);
        GraphicTool.ClearAllBinding();
    }
}
```

要点：
- **不清屏**：UI 叠加在已有画面之上；`GL.Clear` 会把 3D 画面擦掉。
- **关闭深度**：UI 顺序由遍历顺序决定，不靠深度缓冲。
- **scissor 坐标**：OpenGL 左下原点，需要 `y = target.Height - rect.MaxY` 转换；嵌套遮罩取矩形交集；坐标取整并 clamp。
- **纹理缓存**：每个纹理对应一个 `GE_Material`，在任务初始化时创建并缓存；`Properties.TextureProperties["uTexture0"] = texId`，`uUseTexture = 1`。纯色元素共享一个无纹理材质。
- **批处理**：同一材质/纹理的连续元素累积到一个动态 VBO（`BufferData(DynamicDraw)` 或 `BufferSubData`），一次 `DrawElements`；切换纹理时 flush。
- **状态恢复**：结束时关闭混合/裁剪，解绑 VAO/纹理，避免污染后续任务。

渲染接入（推荐方式）：

在 `GE_MeshColorAdjustRenderPipline.Execute()` 末尾（`ColorAdjustTask.Rend()` 之后、`CameraTargetColorRT` 赋值之后）调用：

```csharp
CameraTargetColorRT = ColorAdjustTask.OutputRT0;
UIRendTask.Rend(CameraTargetColorRT);   // 新增字段，构造函数中创建
```

这样 UI 在颜色调整之后叠加，不会被后处理影响，并随 `Present()` 一起上屏。其它管线可按需复用 `GE_UIRendTask`。

> 备选接入：在 `GE_GameProgram.OnRenderFrame` 的 `SwapBuffers()` 之前直接画到默认帧缓冲。优点是零管线改动，缺点是无法被 RT 捕获、与 `Present()` 形成两条上屏路径，且离屏渲染场景下 UI 仍会盖在屏幕上。首版推荐管线内接入。

### 5.4 文本与字体图集

新增 `GE_Font` / `GE_FontAtlas`：

```csharp
public class GE_Font
{
    public int fontSize;                       // 栅格化字号（像素）
    public GE_FontAtlas Atlas;                 // 单页首版，1024x1024
    public bool TryGetGlyph(char c, out GE_Glyph glyph);
    public float GetLineHeight();
    public float MeasureText(string text);
}

public struct GE_Glyph
{
    public int X, Y, Width, Height;            // 图集像素
    public float AdvanceX;                     // 步进
    public float BearingX, BearingY;
}
```

- 实现：`StbTrueTypeSharp` 读取 TTF → `stbtt_BakeFontBitmap` 或逐字形 `MakeGlyphBitmap` 写入图集 → 上传到 `GE_Texture2D`（`R8` / `PixelFormat.Red`）。
- 图集打包：简单的行式装箱（row packer），padding 2px 防采样串色；图集满时新建页（多页 → 多纹理 → 多次 draw，首版可先只支持一页）。
- `GE_UIText` 组件字段：`text`、`font`、`fontSize`、`color`、`horizontalAlignment`、`verticalAlignment`、`wordWrap`、`lineSpacing`。
- 布局：按 Rect 宽度做换行（按空格/字符断行，中文按字符断行），逐字生成四边形；换行/对齐在布局重建时完成。
- 文本变化置 `layoutDirty`；字号变化重建字形缓存。

### 5.5 输入与事件系统

#### 输入扩展（`GE_Input`）

```csharp
public static void Update(
    IReadOnlyList<JoystickState>? joysticks,
    KeyboardState? keyboard,
    MouseState? mouse,
    Vector2 clientSize,
    Vector2 framebufferSize);

public static Vector2 MousePositionInPixels { get; }  // 已做 DPI 缩放
public static bool IsMouseButtonDown(MouseButton b);
public static bool IsMouseButtonPressed(MouseButton b);
public static bool IsMouseButtonReleased(MouseButton b);
public static Vector2 ScrollDelta { get; }
```

- 由 `GE_GameProgram` 新增虚方法 `InjectInput()`（在 `OnUpdateFrame` 中、`RunComponentQueue` 之前调用），示例程序把原来的注入逻辑迁到这里。
- **DPI 映射**：鼠标位置是窗口客户区坐标，渲染目标是 Framebuffer 像素；`scale = framebufferSize / clientSize`，鼠标坐标乘 scale 后再做命中测试。
- 每帧先 `GE_Input.Update(...)`，再 `GE_UISystem.Update(GameTime)`，最后 `RunComponentQueue`（组件更新与相机渲染）。

#### 事件系统（`GE_UIEventSystem`）

指针状态机：

1. **命中测试**：按排序遍历，找到 `raycastTarget && Visible && Contains(px,py) && 未被遮罩裁剪` 的最上层元素。
2. **悬停**：命中变化时派发 `PointerEnter` / `PointerExit`。
3. **按下**：`PointerDown` 时记录捕获元素（pointer capture），派发 `PointerDown`。
4. **拖拽**：捕获期间移动超过阈值（如 4px）派发 `BeginDrag/Drag`。
5. **抬起**：若抬起点仍在捕获元素上 → `PointerUp` + `Click`；否则 `PointerUp` 结束捕获。
6. **滚轮**：`ScrollDelta` 派发给命中元素最近的 `GE_UIScrollRect` 祖先。
7. **每帧**：向命中元素派发 `PointerMove`。

事件接口（放在 `GE_UIElement` 基类或单独接口）：

```csharp
public interface GE_IPointerHandler
{
    void OnPointerEnter(); void OnPointerExit();
    void OnPointerDown();  void OnPointerUp();  void OnClick();
    void OnBeginDrag();    void OnDrag(Vector2 delta);
    void OnScroll(Vector2 delta);
}
```

`GE_UIButton` 基于此实现：`normal/hover/pressed/disabled` 颜色过渡 + `event Action onClick`；禁用时 `raycastTarget` 仍可拦截或放行由 `interactable` 决定。

### 5.6 控件（按阶段递进）

- Phase 0：`GE_UIImage`（纯色/纹理，支持 `color`、`raycastTarget`、九宫格留待后续）。
- Phase 1：`GE_UIText`、`GE_UIButton`。
- Phase 2：`GE_UILayoutGroup`（Horizontal/Vertical/Grid）、`GE_UIContentSizeFitter`、`GE_UIScrollRect`、`GE_UIMask`、`GE_UICanvasScaler`。
- Phase 3：`GE_UIToggle`、`GE_UISlider`、`GE_UIProgressBar`、`GE_UIDropdown`（简单版）、过渡动画、九宫格。
- Phase 4（可选）：`GE_UIInputField`（含 IME）、世界空间 Canvas、动画/Tween、文本富样式。

---

## 6. 分阶段实施计划

### Phase 0：骨架与“能看见一个面板”

| 任务 | 产出文件 | 验收 |
|---|---|---|
| 轻量纹理 `GE_Texture2D`（无 FBO，支持从 `ImageResult`/原始字节上传、`UpdatePixels`） | `Engine/GE_Texture2D.cs` | 能加载 PNG 并在 UI 显示 |
| `GE_Input` 增加鼠标 + DPI 映射；`GE_GameProgram.InjectInput()` 钩子 | `Input/GE_Input.cs`、`Engine/GE_GameProgram.cs` | 打印鼠标像素坐标正确 |
| UI 着色器 | `Assets/Shader/UI/UI.vert`、`UI.frag` | 纯色矩形可见 |
| `GE_UIRectTransform`、`GE_UICanvas`、`GE_UIImage`、`GE_UISystem` | `Libs/GomEngine/UI/*.cs` | 面板按像素定位、随窗口缩放正确 |
| `GE_UIRendTask` + 接入 `GE_MeshColorAdjustRenderPipline` | `UI/GE_UIRendTask.cs`、`Engine/GE_MeshColorAdjustRenderPipline.cs` | 面板叠在 3D 场景之上，不擦除背景 |
| 示例：在 `GE_SimpleMeshRendProgram.InitializeGame` 建 Canvas + 半透明 Panel | `Program/GE_SimpleMeshRendProgram.cs` | `dotnet run` 可见面板 |

### Phase 1：文本与点击交互

| 任务 | 产出文件 | 验收 |
|---|---|---|
| 字体图集与字形度量（`StbTrueTypeSharp`，纯 C#） | `UI/Text/GE_Font.cs`、`GE_FontAtlas.cs`、`GE_Glyph.cs` | 中英文都能栅格化并显示 |
| `GE_UIText`（换行、对齐、颜色） | `UI/GE_UIText.cs`、`Assets/Shader/UI/UIText.frag` | 文本随 Rect 宽度换行 |
| 事件系统 + 指针状态机 | `UI/GE_UIEventSystem.cs`、`UI/GE_UIElement.cs` | 悬停/点击日志正确 |
| `GE_UIButton`（颜色过渡 + `onClick`） | `UI/GE_UIButton.cs` | 点击按钮触发回调 |
| 示例：面板 + 文本 + 按钮 | `Program/GE_SimpleMeshRendProgram.cs` | 点击按钮输出日志 |

### Phase 2：布局容器与裁剪

| 任务 | 产出文件 | 验收 |
|---|---|---|
| 水平/垂直/网格布局组 | `UI/Layout/GE_UILayoutGroup.cs` | 子元素自动排布 |
| 内容自适应尺寸 | `UI/Layout/GE_UIContentSizeFitter.cs` | 文本撑开面板 |
| 遮罩 + 滚动视图 | `UI/GE_UIMask.cs`、`UI/GE_UIScrollRect.cs` | 超出区域被裁剪、滚轮可滚动 |
| Canvas 缩放（参考分辨率） | `UI/GE_UICanvasScaler.cs` | 不同窗口尺寸下比例稳定 |

### Phase 3：常用控件与打磨

| 任务 | 产出文件 | 验收 |
|---|---|---|
| Toggle / Slider / ProgressBar / Dropdown | `UI/Widgets/*.cs` | 控件可操作且状态同步 |
| 九宫格图片 | `UI/GE_UIImage.cs`（扩展） | 拉伸不变形 |
| 按纹理合批 + 动态 VBO 复用 | `UI/GE_UIRendTask.cs`（扩展） | 100 个元素仍流畅 |
| 过渡动画（颜色/位置） | `UI/GE_UITransition.cs` | 悬停/按下平滑变化 |

### Phase 4（可选）：进阶能力

- `GE_UIInputField`（键盘输入；IME 需要平台层支持，单独评估）。
- 世界空间 Canvas（挂到 3D 物体上，用相机矩阵投影）。
- 富文本、图集多页、SDF 字体。

---

## 7. 集成改动点（逐文件）

| 文件 | 改动 |
|---|---|
| `Libs/GomEngine/Input/GE_Input.cs` | 扩展 `Update` 接收 `MouseState` 与尺寸；新增鼠标 API 与 DPI 映射 |
| `Libs/GomEngine/Engine/GE_GameProgram.cs` | 新增 `protected virtual void InjectInput()`；`OnUpdateFrame` 顺序改为：`GameTime` → `InjectInput()` → `GE_UISystem.Update(GameTime)` → `RunComponentQueue` → ESC |
| `Program/GE_SimpleMeshRendProgram.cs` | 把 `GE_Input.Update(...)` 迁移到 `InjectInput()` 覆盖；删掉/保留 `RunComponentQueue` 覆盖（避免重复注入） |
| `Libs/GomEngine/Engine/GE_MeshColorAdjustRenderPipline.cs` | 新增 `GE_UIRendTask UIRendTask` 字段；`Execute()` 末尾调用 `UIRendTask.Rend(CameraTargetColorRT)` |
| `Libs/GomEngine/Engine/GE_RenderTexture.cs` | 不改 Blit 语义；可补充注释说明 UI 必须自绘（避免误用） |
| `Libs/GomEngine/UI/*`（新增目录） | Canvas / RectTransform / 元素 / 事件 / 渲染任务 / 字体 |
| `Assets/Shader/UI/*`（新增） | UI 着色器；遵循 `Assets` 相对路径与 `#include "/..."` 约定 |
| `GomEngin_CSharp.csproj` | 若采用 `StbTrueTypeSharp`，新增 PackageReference（决策点 D4） |
| `AICommend/ui-system-plan-skill.md` | 本文件，随实现进度更新勾选状态 |

> 兼容性提醒：`GE_Input.Update` 签名变化会影响现有调用点（目前只有 `GE_SimpleMeshRendProgram`），可加可选参数重载以避免破坏外部调用。

---

## 8. API 草案（使用示例）

### 创建画布与元素

```csharp
// 1) Canvas 根节点
var canvasGo = new GE_GameObject("Canvas");
var canvas = canvasGo.appendComponent<GE_UICanvas>();
canvas.sortingOrder = 10;
Scene.sceneAssets.appendGameObject(canvasGo);

// 2) 面板（半透明纯色）
var panel = GE_UIFactory.CreateImage("Panel", canvasGo);
panel.Rect.SetRectTopLeft(40, 40, 480, 300);
panel.Color = new Color4(0f, 0f, 0f, 0.55f);

// 3) 文本
var title = GE_UIFactory.CreateText("Title", panel.gameObject);
title.Rect.SetRectTopLeft(16, 16, 448, 48);
title.Text = "GomEngine UI";
title.FontSize = 28;
title.Color = Color4.White;

// 4) 按钮
var button = GE_UIFactory.CreateButton("Start", panel.gameObject);
button.Rect.SetRectTopLeft(16, 200, 160, 48);
button.Label = "开始游戏";
button.onClick += () => Console.WriteLine("clicked!");
```

### 自定义 UI 元素

```csharp
public class GE_UIBar : GE_UIElement          // 或继承 GE_UIImage
{
    public float value = 0.5f;

    public override void Start()
    {
        base.Start();
        raycastTarget = false;
    }

    public override void Updata(GameTime gameTime)
    {
        base.Updata(gameTime);
        // 只改视觉数据并置脏标记；几何重建交给 GE_UISystem
        MarkVisualDirty();
    }
}
```

### 自定义渲染任务接入（任意管线）

```csharp
public override void Execute()
{
    // ... 原有渲染链
    CameraTargetColorRT = ColorAdjustTask.OutputRT0;
    UIRendTask.Rend(CameraTargetColorRT);
}
```

---

## 9. 验证与测试

1. **构建**：在 `GomEngin_CSharp/GomEngin_CSharp` 下 `dotnet build`。
2. **Phase 0**：运行后 3D 立方体正常、面板叠加且背景不被擦除；拉伸窗口面板保持像素定位。
3. **Phase 1**：文本换行/对齐正确；鼠标悬停与点击日志正确；DPI 缩放下命中点不偏移。
4. **Phase 2**：布局组与滚动视图工作；遮罩外元素不可见且不可点击。
5. **回归**：确认 3D 渲染、颜色后处理、相机 `Present()` 未受影响；确认 `Updata` 反射回调仍正常。
6. **性能**：100+ 元素时帧率稳定；UI 顶点缓冲不在每帧重建（仅脏时）。

---

## 10. 风险与已知限制

| 风险 | 说明 | 缓解 |
|---|---|---|
| 组件调度顺序 | 渲染在相机 `Updata` 内，UI 若晚于渲染更新会延迟一帧 | 用 `GE_UISystem` 独立更新阶段，固定在组件循环之前 |
| 反射回调拼写 | 写成 `Update` 会静默失效 | 所有 UI 组件统一 `Updata` |
| 鼠标坐标与 DPI | 窗口坐标 ≠ Framebuffer 像素 | 按 `framebuffer/client` 缩放，并写测试 |
| Blit 清屏 | 复用 `GraphicTool.Blit` 会擦掉 3D 画面 | UI 自绘：不清屏 + 混合 |
| 纹理/FBO 浪费 | `GE_2DRenderTexture` 必建 FBO | 图片与字体图集用 `GE_Texture2D` |
| 每帧新建 GL 资源 | 现有 Mesh 渲染即绘即删 | UI 缓存 VAO/VBO/材质/着色器 |
| `Ondestory` 不可靠 | 由终结器触发，注销时机不确定 | 增加显式 `Destroy`/注销 API，示例程序退出时手动清理 |
| 字体依赖 | 引擎当前无字体栅格化 | Phase 1 前确认 D4 决策（`StbTrueTypeSharp` vs 预烘焙图集） |
| 混合与状态污染 | 混合/裁剪/scissor 未复位会影响后续任务 | UI 任务结束时统一复位 GL 状态 |

---

## 11. 编码约定（必须遵守）

- 类名以 `GE_` 前缀；UI 代码放 `Libs/GomEngine/UI/`，命名空间沿用 `GomEngin_CSharp.Libs.GomEngine`（子目录可用子命名空间）。
- 生命周期方法拼写固定：`Start` / `Updata` / `Ondestory`；`Start` 中必须 `base.Start()`。
- 注释保持仓库风格：关键成员使用中英双语 XML 注释。
- 着色器放 `Assets/Shader/...`，以相对路径加载；`GE_Shader` 会自动补 `#version` 与 include 扩展，文件内不要再写 `#version`。
- 材质属性统一走 `GE_Material.MaterialProperty` + `ExecuteAllDeliverPropertyToShaderActions()`；纹理可直接用 `TextureProperties["uTexture0"] = texId`。
- 不修改现有渲染契约（`uMVP/uModel/uView/uProjection`、`GE_MeshRendTask` 的 `GE_Camera.Main` 依赖）。
- 任何 UI 元素都要能处理“窗口尺寸变化”和“父矩形变化”，不得缓存过期的像素矩形。

---

## 12. 交付清单 Checklist

- [ ] Phase 0：`GE_Texture2D`、鼠标输入、UI 着色器、`GE_UIRectTransform/GE_UICanvas/GE_UIImage/GE_UISystem/GE_UIRendTask`、管线接入、示例面板
- [ ] Phase 1：字体图集、`GE_UIText`、事件系统、`GE_UIButton`、示例文本+按钮
- [ ] Phase 2：布局组、内容自适应、遮罩+滚动、Canvas 缩放
- [ ] Phase 3：Toggle/Slider/ProgressBar/Dropdown、九宫格、合批、过渡
- [ ] 回归测试通过（3D + 后处理 + 相机 Present）
- [ ] 更新本文件的阶段勾选与决策记录（尤其 D4 字体依赖）