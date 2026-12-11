---
name: "gomengine-dev"
description: "GomEngine (C#/OpenTK OpenGL4, Unity-style GameObject/Component) dev playbook: lifecycle, render pipeline, GL state pitfalls, UI/input/font, ShaderToy porting, native-crash debugging. Invoke when writing or debugging GomEngine Programs, components, pipelines or shaders."
---

# GomEngine 开发手册（实战知识浓缩版）

> 本 Skill 是对仓库内 `Libs/GomEngine` 逐文件阅读后的**实测结论**汇总，用于替代"重新读一遍引擎源码"。
> 只记录**已验证的事实 + 踩过的坑**。若与 `.trae/rules/gom-engine-introduction.md` 冲突，**以本文件为准**（rules 文件有若干过期描述，见第 9 节）。

---

## 1. 五条必须记住的硬约束

1. **组件回调是虚方法派发，不是反射。** 自定义组件必须写 `public override void Start()` / `public override void Updata(GameTime)`；只写同名但无 `override` 的方法**不会**被调用。拼写是 `Updata`（引擎历史命名，不可改成 `Update`）。
2. **`Start()` 里必须调用 `base.Start()`**，否则 `firstTimeRun` 不置 false，`Start()` 每帧重复执行。
3. **主相机必须加入场景、`isMainCamera = true`、并挂载 `renderPipline`**，三者缺一不渲染（`GE_Camera.Updata` 中 `renderPipline == null` 直接 return）。
4. **调用 `VertexAttribPointer` 前必须绑定 VBO。** 这是本仓库最高频的原生崩溃原因，详见第 4 节。
5. **着色器文件内不要写 `#version`，且文件末尾必须有换行符。** 引擎会自动注入 `#version 330 core`，缺末尾换行会让 NVIDIA 编译器报 `unexpected $end`。

---

## 2. 真实运行流程（逐行核对过）

```
GameWindow.Run()
 ├─ OnLoad()                          // GL 上下文已就绪
 │   ├─ WindowWidth/Height = FramebufferSize
 │   ├─ GE_Camera.SetScreenSize(w,h)  // 静态，同步 ScreenWidth/ScreenHeight
 │   ├─ PrepareShaderIncludeFiles()   // 注册 Assets/ShaderLib/** 到虚拟路径 /xxx.glsl
 │   └─ InitializeGame()              // 【虚】建场景、建 GameObject、挂管线
 │
 ├─ 每逻辑帧 OnUpdateFrame(args)
 │   ├─ GameTime.deltaTime = args.Time; summedTime += deltaTime
 │   ├─ RunComponentQueue(GameTime)   // 【虚】默认 → GE_GameObjectLoopRun.EveryUpdate
 │   │     for 每个 active GameObject: for 每个 Component:
 │   │        if (firstTimeRun) component.Start();   // 虚调用
 │   │        component.Updata(gameTime);            // 虚调用
 │   │     → GE_Camera.Updata() 内部: UpdateMatrices()
 │   │                                 → renderPipline.Execute()
 │   │                                 → renderPipline.Present()
 │   └─ CheckKeyBoardEscape()         // ESC → this.Close()
 │
 ├─ 每渲染帧 OnRenderFrame(args)
 │   └─ SwapBuffers()                 // 仅呈现，渲染已在 Updata 阶段完成
 │
 ├─ OnFramebufferResize → GL.Viewport + SetScreenSize
 └─ OnUnload()
```

**推论（写代码时要用到）：**
- 渲染时机在**组件循环内部**，所以 `RunComponentQueue` 里可以"先更新交互状态再 base.RunComponentQueue"，保证同帧渲染读到最新状态（本仓库 `GE_ShaderToyGalleryProgram` 就是这么做的）。
- `GE_GameObjectLoopRun.EveryUpdate` 遍历的是构造时传入的**同一个 List 引用**，运行时 `appendGameObject` 会即时生效（无快照）。
- 每帧只渲染一次（一个相机一次 `Execute`），多相机按 `depth` 排序依次 `Execute/Present`。

---

## 3. 组件 / 场景 / 相机 API 速查

### 3.1 GameObject
- `new GE_GameObject(name)` **自动附带** `GE_GameObjectProps` + `GE_Transform`；再 `appendComponent<GE_GameObjectProps>()` 会打印"已存在Component…跳过添加操作"（正常现象）。
- `appendComponent<T>(bool allowRebuild = false)`：默认同类型不可重复；`getComponent<T>()`；`deleteComponent<T>()`。
- `appendComponent` 会把 `sceneAssets` 注入新组件，所以**必须先 `appendGameObject` 再取组件引用**更稳妥（或直接用返回值）。

### 3.2 场景
```csharp
Scene.sceneAssets.appendGameObject(go);   // 回写 go.linkScene / go.sceneAssets 并加入列表
```

### 3.3 相机
```csharp
GE_Camera cam = go.appendComponent<GE_Camera>();
cam.cameraName = "...";
cam.isMainCamera = true;
cam.projection = CameraProjection.Orthographic;   // UI / 全屏着色器用正交
cam.clearFlags = CameraClearFlags.SolidColor;
cam.AddRenderPiplineAuto(new MyPipline(this));    // 内部会调 InitPipline()
```
- 静态：`GE_Camera.Main`、`GE_Camera.ScreenWidth/Height`、`GE_Camera.AllCameras`（按 depth 排序）。
- `GE_Camera.Updata` = `UpdateMatrices()` → `renderPipline.Execute()` → `renderPipline.Present()`。
- `camera.targetTexture != null` 时 `Present()` 输出到该纹理，否则主相机输出到屏幕。

---

## 4. ⚠️ OpenGL 状态陷阱（本仓库崩溃头号来源）

### 4.1 `VertexAttribPointer` 捕获"当前绑定的 ArrayBuffer"

`GL.VertexAttribPointer(loc, size, type, false, stride, offset)` 会把**此刻绑定的 `ArrayBuffer`** 记为该 attribute 的数据源。若此刻绑定的是 0，attribute 就指向空缓冲，`DrawElements` 直接触发原生访问违规（进程被杀，**没有托管堆栈**）。

**引擎侧放大这个问题的地方：**
`GraphicTool.Blit` / `RenderToScreen` 每次结束都执行 `ClearAllBinding()`：
```csharp
GL.BindVertexArray(0);
GL.BindBuffer(BufferTarget.ArrayBuffer, 0);      // ← 解绑 VBO
GL.BindBuffer(BufferTarget.ElementArrayBuffer, 0);
```
并且它们内部的临时 VAO/VBO/EBO 用完即 `GL.Delete*`。所以**每帧管线跑完后 ArrayBuffer 一定是 0**。

**正确写法（自建全屏四边形时必须照抄）：**
```csharp
GL.BindVertexArray(vao);
GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);        // ← 必须！顺序在 VertexAttribPointer 之前
GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
shader.QiuckSetVertexAttribPointer(profiles);        // 内部调用 VertexAttribPointer
GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
GL.BindVertexArray(0);
```
> 只 `BindVertexArray` 是不够的：VAO 虽记录了 VBO，但紧接着的 `VertexAttribPointer` 会把它**覆盖**成 0。

### 4.2 引擎不保证混合 / 深度状态
每帧 `Execute` 开头显式设置，不要依赖上一帧残留：
```csharp
GL.Disable(EnableCap.DepthTest);
GL.Disable(EnableCap.CullFace);
GL.Enable(EnableCap.Blend);
GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
```

### 4.3 临时 GL 对象必须自己删
`GL.GenBuffer/GenVertexArray/GenFramebuffer/GenTexture` 生成的对象不会自动回收。临时对象用完 `GL.Delete*`；长期对象用 `GE_2DRenderTexture.Create()/Destroy()` 管理。

### 4.4 `GE_Shader` 有终结器，会在 GC 线程删 Program
```csharp
~GE_Shader() { Dispose(); ... }   // GL.DeleteProgram 在 GC 线程执行，此时通常无当前 GL 上下文
```
**结论：不要把 `GE_Shader` 放成短生命周期局部变量**（每帧 `new` 会随机在 GC 时崩）。用字段/字典缓存，长生命周期持有；确实要销毁就显式 `Dispose()`。

### 4.5 `GE_Component` 也有终结器调 `Ondestory()`
清理逻辑不要只依赖 GC。

---

## 5. 着色器（GE_Shader）约定

### 5.1 加载与自动注入
```csharp
new GE_Shader("Assets/Shader/X/Foo");            // → Foo.vert + Foo.frag
new GE_Shader(".../Fullscreen.vert", ".../Bar.frag");  // 显式指定
```
引擎自动在源码前拼接：
```
#version 330 core
#extension GL_ARB_shading_language_include : require
```
**因此：**
- 源文件**禁止**写 `#version`（重复声明会编译失败）。
- 源文件**末尾必须有换行**（否则 `unexpected $end at token "<EOF>"`）。
- 该 `#extension ... : require` 是无条件注入的，若显卡不支持 ARB_include 扩展会报错；本机 NVIDIA 支持。

### 5.2 #include
- 根目录 `Assets/ShaderLib`（相对运行目录），递归注册为虚拟路径 `/子路径/文件.glsl`。
- 用法：`#include "/Common.glsl"`。
- 目录不存在会打印 `[GomEngine] ShaderLib directory not found` 且 include 全部失效。

### 5.3 uniform 缺失是静默的
`GetUniformLocationCached` 找不到时**只打印一次** `Uniform 'x' not found.` 然后跳过上传。
→ 看到 `Uniform 'iMouse' not found.` 属正常（该着色器没用这个变量），**不是错误**。

### 5.4 引擎强制上传的 uniform（`GE_MeshRendTask`）
`uMVP`、`uModel`、`uView`、`uProjection`（固定取 `GE_Camera.Main` 的矩阵）。
顶点属性固定布局：`aPos(vec3)`、`aNormal(vec3)`、`aTangent(vec3)`、`aUV(vec2)`。

### 5.5 顶点属性布局设置
```csharp
shader.QiuckSetVertexAttribPointer(new List<GE_VertexAttribProfile> {
    new GE_VertexAttribProfile("aPos", 2),
});
```
- 该函数按 profile 顺序累加 stride/offset，`GetAttribLocation == -1` 时跳过（不报错）。
- **调用前必须已 `BindVertexArray` + `BindArrayBuffer`**（见 4.1）。

---

## 6. 材质与纹理

```csharp
GE_Material mat = new GE_Material(shader);
mat.Properties.Vector2Properties["uResolution"] = size;   // 键 = uniform 名
mat.Properties.FloatProperties["uTime"] = t;
mat.Properties.IntProperties["uFlag"] = 1;
mat.Properties.RenderTextureProperties["uTexture0"] = rt; // GE_2DRenderTexture
shader.Use();
mat.DeliverPropertyToShader(mat.Properties);              // 一次性上传全部
```
- 纹理从 `TextureUnit.Texture0` 起**顺序分配**，并自动 `Shader.SetInt(uniform, unit)`。
- 每种属性是独立字典，**放错字典就不会上传**（例如把 float 放进 `Vector2Properties` 会静默失效）。
- `Properties.RenderTextureProperties.Clear()` 可避免上一帧残留纹理被误绑定。

---

## 7. UI / 输入 / 字体（应用层常用）

### 7.1 坐标约定（统一，不要混用）
- **屏幕像素、左上原点、Y 向下** —— 与 `GE_Input.MousePosition` 完全一致。
- `GE_UIAnchorUtil.ResolveTopLeft(anchor, offset, w, h)` 返回左上原点像素坐标（`offset` 的 Y 向下）。
- `GE_UIAnchorUtil.ResolveCentered(...)` 返回**屏幕中心坐标系、Y 向上**（用于正交相机下的 Mesh/Quad 摆放）。两者**不要混用**。

### 7.2 输入（静态门面，必须每帧注入）
```csharp
// 必须在组件更新之前注入（建议重写 RunComponentQueue 时第一行调用）
GE_Input.Update(JoystickStates, KeyboardState, MouseState);

GE_Input.MousePosition        // 窗口像素，左上原点
GE_Input.MouseDelta           // 像素位移，Y 向下为正
GE_Input.MouseScrollDelta
GE_Input.IsMouseDown/Pressed/Released(MouseButton.Left)
GE_Input.IsKeyDown/Pressed/Released(Keys.A)
```
`GE_Input` 读取的是**注入的快照**，不注入则全部返回 false / 零值。

### 7.3 字体与文字
```csharp
GE_FontAsset font = GE_FontAsset.Load(path, fontIndex /*ttc 用 0*/, rasterSize);  // 带缓存
font.TryGetGlyph(c, out GE_GlyphMetrics g);   // g.Advance / g.BearingX / g.W / g.H
```
`GE_CrispTextRenderer`（`GomEngin_CSharp.Program` 命名空间，**应用层类，非引擎底层**）：
- `Draw(targetWidth, targetHeight)` 画到**当前绑定的 FBO**，调用方需先 `Enable(Blend)` + `Disable(DepthTest)`。
- 显示字号 == 栅格化字号时自动切 Nearest 采样 → 笔画最清晰。想清晰就"每个字号单独 `Load` 一份字体"。
- 中文需系统字体（`msyh.ttc` / `simhei.ttf`），路径用 `Environment.GetFolderPath(SpecialFolder.Fonts)`。
- 文字宽度估算：累加 `glyph.Advance * (fontSize / font.RasterizedSize)`（`font` 用固定 32px 的度量字体）。

### 7.4 布局与命中共用一份数据
把 `GE_UIBox`（像素矩形）存成 `List`/数组，**绘制和点击检测读同一份**，避免"画在这里点在那里"。
命中检测按绘制顺序**从后往前**（后绘制的在上层）：
```csharp
for (int i = boxes.Count - 1; i >= 0; i--)
    if (ContainsPoint(point, boxes[i])) return i;
```

### 7.5 全屏四边形
4 顶点 `aPos(vec2)` = `(-1,1)(-1,-1)(1,-1)(1,1)` + 索引 `0,1,2, 0,2,3`；片元用 `gl_FragCoord.xy / uResolution`，需要"左上原点 Y 向下"时用 `vec2(gl_FragCoord.x, uResolution.y - gl_FragCoord.y)`。

---

## 8. ShaderToy 移植配方（已验证可跑）

1. 顶点着色器统一用一份 `Fullscreen.vert`（仅 `in vec2 aPos; gl_Position = vec4(aPos,0,1);`）。
2. 片元文件**顶部**注入标准头（不要 `#version`）：
```glsl
uniform vec3  iResolution;
uniform float iTime;
uniform int   iFrame;
uniform vec4  iMouse;

out vec4 FragColor;   // ShaderToy 的 fragColor 改名为 FragColor
```
3. 把 ShaderToy 里的 `mainImage(out vec4 fragColor, in vec2 fragCoord)` **原样保留**，在文件**底部**追加：
```glsl
void main() { mainImage(FragColor, gl_FragCoord.xy); }
```
4. 若有 `Common.glsl` 依赖，**内联合并进同一文件**（引擎 include 需要 `Assets/ShaderLib` 且虚拟路径匹配，内联最省事）。
5. `#if HW_PERFORMANCE` 等 ShaderToy 专有宏，加 `#ifndef HW_PERFORMANCE` 防护或删掉。
6. 上传：
```csharp
shader.SetVector3("iResolution", new Vector3(w, h, 1f));
shader.SetFloat("iTime", t);
shader.SetInt("iFrame", frame);
shader.SetVector4("iMouse", mouse);   // ShaderToy 约定：原点左下、按下时 zw 有效，否则 0
```
7. **缩略图 = 把同一个着色器渲染进小尺寸离屏 RT**（320×192 足够），再作为纹理贴到卡片，天然"实时缩略图"。

---

## 9. 与 `.trae/rules/gom-engine-introduction.md` 的差异（该文件已过期处）

| rules 文件说法 | 实际情况（以源码为准） |
|---|---|
| 组件回调"通过反射 + 方法名字符串调用" | `GE_GameObjectLoopRun.EveryUpdate` 是**直接虚调用** `component.Start()` / `component.Updata(...)`；无反射 |
| "也可只写不带 override 的同名方法" | **错误**。无 `override` 不参与多态，不会被调用 |
| `GE_Shader` 无生命周期说明 | 有终结器在 GC 线程 `GL.DeleteProgram`，短生命周期对象会随机崩溃 |

---

## 10. 原生崩溃排查方法论（无托管堆栈时用）

**症状**：窗口闪退/卡死，控制台无异常堆栈；退出码 `3221226505`(0xC0000409) 或 `0xC0000005`。

1. **确认是原生崩溃**：查事件日志
```powershell
Get-WinEvent -LogName Application -MaxEvents 40 |
  Where-Object { $_.ProviderName -match 'Application Error' } |
  Select-Object TimeCreated, Id, Message -First 3
```
   出错模块 `ntdll.dll` + `0xc0000409` ⇒ 典型的 GL 状态/越界导致的原生崩溃。

2. **抓 dump + 看栈**（比加日志快得多）
```powershell
$env:DOTNET_DbgEnableMiniDump=1; $env:DOTNET_DbgMiniDumpType=2
$env:DOTNET_DbgMiniDumpName='...\crash.dmp'
dotnet run --no-build
# 崩溃后：
dotnet-dump analyze crash.dmp -c "pstacks" -c "exit"
```
   `pstacks` 能直接给出 `GL.DrawElements ← 你的方法 ← Execute ← GE_Camera.Updata` 这样的调用链，**栈顶是 `GL.*` 就说明是 GL 调用参数/状态问题**。

3. **二分探针**：在 `Execute()` 里逐步注释绘制步骤（清屏 → 背景 → 卡片 → 文字），定位到具体哪一次 draw。

4. **常见结论对照**
   - 崩在 `DrawElements` ⇒ 顶点属性/缓冲/EBO 绑定问题（见 4.1）。
   - 崩在 `GL.BindFramebuffer`/`FramebufferTexture2D` ⇒ RT 尺寸为 0 或已 `Destroy()` 后被复用。
   - 崩在 `Uniform*` ⇒ shader `Handle` 已被终结器删除（见 4.4）。

5. **不要复用同一个终端跑 `dotnet run`**：后续命令会杀掉前台进程，造成"莫名退出"的假象。用独立终端 + `blocking:false`。

---

## 11. 构建与运行

```powershell
cd GomEngin_CSharp/GomEngin_CSharp
dotnet build
dotnet run --no-build
```
- 目标框架 `net10.0`；依赖 OpenTK 4.9.4 + StbImageSharp。
- `Assets/**` 通过 csproj `CopyToOutputDirectory=PreserveNewest` 复制到输出目录；**着色器用相对路径加载，运行目录必须含 `Assets/`**。
- 入口在 `Program/Program.cs` 的 `Main`，切换 Program 只需改实例化的类型。
- 仅剩的可空性 `CS860x` 警告不影响运行。

---

## 12. 新功能落地清单（照做即可）

1. **新 Program**：继承 `GE_GameProgram` → 重写 `InitializeGame()` 建相机+挂管线；如需每帧交互，重写 `RunComponentQueue()` 并**先注入输入**再 `base.RunComponentQueue()`。
2. **新组件**：`override Start()`（含 `base.Start()`）+ `override Updata(GameTime)`。
3. **新管线**：继承 `GE_CameraRenderPipline` → `InitPipline()` 建资源 → `Execute()` 里 `EnsureCameraTarget(w,h)` 后渲染到 `CameraTargerColorRT`（注意字段名拼写是 **Targer**）→ `Present()` 交给基类。
4. **新着色器**：无 `#version`、末尾留空行、`aPos` 契约对齐。
5. **验证**：`dotnet build` 0 错误 → 独立终端 `dotnet run` 观察 30 秒无退出 → 需要时截图统计像素确认有内容。