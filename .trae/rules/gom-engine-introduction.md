# GomEngine 快速上手指南

> 本文件面向 AI 与开发者，用于零上下文场景下快速理解 GomEngine 的架构、运行流程与扩展方式。
> 最后校验：2026-12-08，基于当前仓库最新代码。

---

## 1. 项目是什么

GomEngine 是一个 **Unity 风格（GameObject/Component 架构）的轻量级 3D 游戏引擎**，使用 C# / .NET 10 编写，基于 OpenGL 4 渲染。

| 项 | 值 |
|---|---|
| 语言/框架 | C# 12, .NET 10 (`net10.0`) |
| 渲染/窗口 | OpenTK 4.9.4（OpenGL 4 绑定 + GameWindow 主循环 + 数学库） |
| 图像加载 | StbImageSharp 2.30.15 |
| 输出类型 | Exe（单个演示程序） |
| 语义对标 | Unity（Scene / GameObject / Component / Transform / Camera / MeshFilter / MeshRenderer / Material / Shader） |

---

## 2. 项目结构

```
GomEngin_CSharp/GomEngin_CSharp/
├── GomEngin_CSharp.csproj          # 依赖 OpenTK + StbImageSharp；Assets 自动复制到输出目录
├── Program/                        # 【游戏层】入口 + 示例程序（与引擎解耦）
│   ├── Program.cs                  #     Main 入口：创建 profile → new GE_SimpleMeshRendProgram → Run()
│   ├── GE_SimpleMeshRendProgram.cs #     ⭐ 当前活动演示：3D 网格渲染（相机 + 旋转立方体）
│   ├── GE_ImageViewPrograme.cs     #     2D 图像 Blit 后处理演示（未被 Main 引用）
│   └── GE_LoopOutputText.cs        #     示例组件：每帧打印（演示自定义组件写法）
└── Libs/GomEngine/                 # 【引擎层】核心库
    ├── Engine/
    │   ├── GE_GameProgram.cs       #     主类：窗口 + 游戏主循环 + 生命周期虚方法
    │   ├── GE_Scene.cs             #     场景：持 id/name，创建时生成 GE_SceneAssets
    │   ├── GE_SceneAssets.cs       #     场景资源：List<GE_GameObject> + appendGameObject()
    │   ├── GE_GameObject.cs        #     实体：Dictionary<Type,object> 组件表 + 增删查
    │   ├── GE_Component.cs         #     组件基类：Start/Updata 等生命周期 + GameTime
    │   ├── GE_GameObjectLoopRun.cs #     帧调度器：遍历 GameObject/Component 反射回调
    │   ├── GE_RendTask.cs          #     渲染任务基类（后处理：InputRT→OutputRT）
    │   ├── GE_MeshRendTask.cs      #     3D 场景渲染任务（离屏 FBO 绘制网格）
    │   ├── GE_ColorAdjustmentRendTask.cs # 颜色调整后处理任务
    │   ├── GE_CameraRenderPipline.cs     #  相机渲染管线基类（Execute 渲染 + Present 输出）
    │   ├── GE_MeshColorAdjustRenderPipline.cs # 网格渲染+颜色调整的相机管线
    │   ├── GE_RenderTexture.cs     #     GE_2DRenderTexture(FBO+纹理) + GraphicTool 工具
    │   ├── GE_Material.cs          #     材质属性容器，统一下发 uniform
    │   ├── GE_Shader.cs            #     GLSL 编译/链接/Uniform/顶点属性封装
    │   └── GE_Mesh.cs              #     网格数据 + GE_BuiltinMesh 程序化生成
    ├── BuiltinComponent/
    │   ├── GE_Transform.cs         #     位置/旋转/缩放，父子世界矩阵
    │   ├── GE_Camera.cs            #     相机：投影/视图矩阵、屏幕↔世界转换、主相机
    │   ├── GE_MeshFilter.cs        #     网格引用数据
    │   ├── GE_MeshRenderer.cs      #     材质引用数据
    │   └── GE_GameObjectProps.cs   #     Tag / Layer
    └── TestFomEngine.cs            # 组件系统自检（未被调用）
Assets/Shader/                      # GLSL 着色器（相对路径加载，位于输出目录）
├── LightModel/Diffuse/Lambert.{vert,frag}    # 漫反射光照
└── BlitTexture/BlitTexture.{vert,frag}       # 全屏纹理 blit
```

> ⚠️ 注意：引擎类名普遍以 `GE_` 前缀命名；`Program.cs`（入口）与 `Program/` 目录（代码）同名易混淆。

---

## 3. 运行流程（生命周期）

### 3.1 启动入口

```csharp
// Program/Program.cs
GE_GameProgramProfile profile = new GE_GameProgramProfile();   // 窗口标题/频率/宽高
using (GE_SimpleMeshRendProgram game = new GE_SimpleMeshRendProgram(profile))
{
    game.Run();    // OpenTK 启动主循环
}
```

### 3.2 帧循环（由 OpenTK `GameWindow.Run()` 驱动）

```
Run()
 ├─ OnLoad()                     # 一次性初始化
 │   ├─ WindowWidth/Height = FramebufferSize
 │   ├─ GE_Camera.SetScreenSize()          # 同步主渲染目标尺寸（静态）
 │   ├─ InitializeGame()         # 【虚】创建 GameObject/组件 + 给相机挂 renderPipline
 │
 ├─ 循环 OnUpdateFrame(args)     # 逻辑帧（UpdateFrequency 默认 60Hz）
 │   ├─ GameTime.deltaTime  = args.Time
 │   ├─ GameTime.summedTime += deltaTime
 │   ├─ RunComponentQueue(GameTime)   # 【虚】 → GE_GameObjectLoopRun.EveryUpdate()
 │   │     └─ GE_Camera.Updata()      # 更新矩阵 → renderPipline.Execute() → renderPipline.Present()
 │   └─ CheckKeyBoardEscape()         # ESC 关闭窗口
 │
 ├─ 循环 OnRenderFrame(args)     # 渲染帧
 │   └─ SwapBuffers()            # 呈现（渲染已在 Updata 阶段完成）
 │
 ├─ OnFramebufferResize()        # 同步 GL.Viewport 与 WindowWidth/Height
 └─ OnUnload()                   # 清理
```

### 3.3 组件调度（核心机制）

`GE_GameObjectLoopRun.EveryUpdate()` 对每个 **active** 的 GameObject，遍历其所有组件：

```csharp
if (component.firstTimeRun) { type.GetMethod("Start").Invoke(...); }  // 仅首帧
type.GetMethod("Updata").Invoke(component, new object[]{ gameTime }); // 每帧
```

⚠️ **关键陷阱（务必牢记）**：
- 组件回调通过 **反射 + 方法名字符串** 调用：
  - 首帧调 `Start()`（由组件基类的 `Start` 置 `firstTimeRun=false`）
  - 每帧调 `Updata(...)` —— **拼写是 `Updata` 而非 `Update`**，这是引擎既有命名约定，改写引擎时不可随意重命名为 `Update`，否则反射会静默失效。
- 覆盖基类虚方法即被调用；也可只写不带 `override` 的同名方法（反射不受影响），但推荐 override。

---

## 4. 核心类职责速查

### 4.1 引擎框架

| 类 | 关键成员 | 说明 |
|---|---|---|
| `GE_GameProgram : GameWindow` | `Scene`, `WindowWidth/Height`, `GameTime` | 主类；虚方法：`InitializeGame` `RunComponentQueue`（渲染不在此层，由相机渲染管线完成） |
| `GE_GameProgramProfile` | `WindowTitle=60Hz` `1024x768` | 窗口配置 |
| `GE_Scene` | `name`, `id`, `sceneAssets` | 场景容器 |
| `GE_SceneAssets` | `gameObjectList`, `appendGameObject(go)` | 场景对象列表；追加时回写 `go.sceneAssets` |

### 4.2 实体组件

| 类 | 关键成员 | 说明 |
|---|---|---|
| `GE_GameObject` | `active`, `name`, `id`, `componentMap` | 构造时**自动附带** `GE_GameObjectProps` + `GE_Transform` |
| | `appendComponent<T>()` `getComponent<T>()` `deleteComponent<T>()` | 按类型增/查/删；同一类型默认**不可重复**添加 |
| `GE_Component` | `Start()` `Updata(GameTime)` `Onenable()` `Ondisable()` `Ondestory()` | 组件基类；`firstTimeRun` 控制 Start 只跑一次 |
| | `struct GameTime { float deltaTime; float summedTime; }` | 帧时间 |
| `GE_Transform` | `position` `rotation`(四元数) `scale` `Parent` | `LocalMatrix=S·R·T`；`WorldMatrix=Parent.WorldMatrix·LocalMatrix`；`Translate/Rotate/LookAt`；`Forward/Up/Right` |
| `GE_Camera` | `isMainCamera` `projection`(Perspective/Orthographic) `fieldOfView` `clearFlags` | 静态 `GE_Camera.Main`；`ViewMatrix`/`ProjectionMatrix`/`VPMatrix`/`InverseVPMatrix`；`SetViewportSize` 同步宽高比；`WorldToScreen/ScreenToWorld/ScreenPointToRay`；`GetFrustumPlanes` |
| `GE_MeshFilter` | `Mesh` | 持有 `GE_Mesh` 数据 |
| `GE_MeshRenderer` | `Material` | 持有 `GE_Material` |
| `GE_GameObjectProps` | `Tag`, `Layer` | 默认附加的属性容器 |

**关键规则**：
- 相机在 `Start()` 中若 `isMainCamera==true` 则设为 `GE_Camera.Main`，并注册进静态相机列表。**Main 相机必须在场景中创建且标记 `isMainCamera = true`，否则渲染任务直接 return。**
- 相机的 `VPMatrix` 在视图/投影矩阵更新后由 `UpdateVPMatrix()` 同步计算（含逆矩阵）。

### 4.3 渲染管线

| 类 | 说明 |
|---|---|
| `GE_CameraRenderPipline` | 可挂载到 `GE_Camera.renderPipline`：`CameraTargerColorRT` 为最终结果；相机每帧 `Updata` 调 `Execute()` 再调 `Present()`（有 `targetTexture` 输出该纹理，主相机输出到屏幕）；`Width/Height` 默认跟随 `GE_Camera.ScreenWidth/Height`；`EnsureCameraTarget()` 按尺寸自动重建 RT |
| `GE_MeshColorAdjustRenderPipline : GE_CameraRenderPipline` | 原 3D 演示渲染流程：`GE_MeshRendTask.Rend()` → `GE_ColorAdjustmentRendTask.Rend()` → 结果作为 `CameraTargerColorRT` |
| `GE_RendTask` | 渲染任务基类：`InputRT0`/`OutputRT0`(2D RenderTexture) + `shader0`/`material0`；`Rend()` 默认执行一次 `GraphicTool.Blit` |
| `GE_MeshRendTask : GE_RendTask` | 3D 渲染：绑定 `OutputRT0` FBO → 按相机 `clearFlags` 清屏 → 开深度测试 → 取 `GE_Camera.Main` 的 VP 矩阵 → 遍历所有 active GameObject（需同时有 MeshFilter+MeshRenderer+Transform 且 active）→ 计算 `MVP=Model·VP` → 上传 `uMVP/uModel/uView/uProjection` → 每帧临时建 VAO/VBO/EBO 绘制后删除 |
| `GE_2DRenderTexture` | FBO + 颜色纹理 + 可选深度 RBO；`Create()/Destroy()`；`QuickInit(w,h,...)` 重建尺寸 |
| `GraphicTool` | 静态工具：`Blit(material, src, dst)` 纹理拷贝、`RenderToScreen(material, src, w, h)` 上屏、`ClearAllBinding()` |
| `GE_Mesh` | `vertices` `frags`(三角面) `normals` `tangents` `uv0-3` `colors` |
| `GE_BuiltinMesh` | 静态内置网格：`CubeMesh`（六面体，每面独立顶点）、`SphereMesh`（经纬线生成） |
| `GE_Material` | 属性字典按类型分组（int/float/bool/vector/matrix/array/texture）；`DeliverPropertyToShader()` 统一上传；`UseShader()` |
| `GE_Shader` | 编译链接；uniform setter（`SetInt/SetFloat/SetMatrix4/...`）；`QiuckSetVertexAttribPointer(profiles)` 设置顶点属性布局 |

**渲染数据流**：

```
GE_Camera.Updata()
   └─ renderPipline.Execute()
        ├─ GE_MeshRendTask.Rend()      # Model(Transform.WorldMatrix) × View × Projection（GE_Camera.Main）
        │     └─ DrawElements ──► MeshRendTask.OutputRT0
        └─ GE_ColorAdjustmentRendTask.Rend()  # InputRT0=上一步结果 ──► OutputRT0
                                  └─► CameraTargerColorRT（最终结果）
   └─ renderPipline.Present()
        ├─ 相机有 targetTexture ──► GraphicTool.Blit 到该纹理
        └─ 主相机 ──► GraphicTool.RenderToScreen(CameraTargerColorRT) ──► 屏幕
OnRenderFrame → SwapBuffers()
```

**着色器规约**：
- 顶点属性布局（mesh 渲染固定）：`aPos(vec3)` `aNormal(vec3)` `aTangent(vec3)` `aUV(vec2)`
- 引擎约定 uniform：`uMVP` `uModel` `uView` `uProjection`（MeshRendTask 强制上传）
- `GE_2DRenderTexture` 可作 uniform 纹理（`GE_Material.Properties.RenderTextureProperties`）

---

## 5. 如何扩展

### 5.1 新增自定义组件

```csharp
// 与 GE_LoopOutputText.cs 同款模式
public class MyRotator : GE_Component
{
    public override void Start()
    {
        base.Start();          // 必须保留：否则 firstTimeRun 不会置 false，每帧反复调用 Start
        // 初始化
    }
    public override void Updata(GameTime gameTime)
    {
        var t = gameObject.getComponent<GE_Transform>();
        t.Rotate(new Vector3(0, 60 * gameTime.deltaTime, 0));
    }
}

// 使用
var go = new GE_GameObject("Spinner");
go.appendComponent<MyRotator>();
```

### 5.2 新增游戏程序

1. 继承 `GE_GameProgram`
2. 重写 `InitializeGame()` —— new `GE_GameObject`，挂组件，`Scene.sceneAssets.appendGameObject(go)`；给相机挂管线：`cameraComponent.AddRenderPiplineAuto(new GE_MeshColorAdjustRenderPipline(this))`（管线构造时传入 `this`，场景资源来自 `GE_GameProgram.Scene`）
3. 不再重写渲染虚方法：渲染由相机在 `Updata()` 中通过 `renderPipline.Execute()/Present()` 完成
4. 修改 `Program.cs` Main 中的实例化对象

### 5.3 自定义相机渲染管线

```csharp
public class MyPipline : GE_CameraRenderPipline
{
    public MyPipline(GE_GameProgram program) : base(program) { }

    public override void InitPipline()
    {
        // 挂载时调用一次：用 SceneAssets / Scene 创建 RendTask
    }

    public override void Execute()
    {
        // 在此自由组合 GE_MeshRendTask / GE_ColorAdjustmentRendTask / GraphicTool 等
        EnsureCameraTarget(Width, Height);   // 尺寸变化会自动重建 CameraTargerColorRT
        // ... 渲染并写入 CameraTargerColorRT
    }
}

cameraComponent.AddRenderPiplineAuto(new MyPipline(this));
```

> 管线通过 `Program` → `Scene` → `SceneAssets` 取场景资源，与相机 GameObject 是否已加入场景无关；新管线派生类不要自行保存 `sceneAssets` 副本，直接读 `SceneAssets` 属性即可。

### 5.4 渲染到屏幕与离屏链

- 渲染链由相机管线内部的 RendTask 串联组成，最终结果统一放在 `CameraTargerColorRT`
- `Present()` 决定输出：`camera.targetTexture != null` → 输出纹理；主相机 → 输出屏幕；否则仅保留在 RT 中
- 直接画 2D 图像到纹理，参照 `GE_ImageViewPrograme`（`GE_ImageBlitRenderPipline`：加载图片 → Blit 到 CameraTargerColorRT）

---

## 6. 已知限制与优化点（改动前必读）

1. **反射回调**：`GE_GameObjectLoopRun` 用反射调 `Start`/`Updata`，有性能开销且方法名拼写是硬编码契约。
2. **即绘即删**：`MeshRendTask.BindMeshAndDraw` 每帧重新创建并删除 VAO/VBO/EBO，未缓存到 Mesh。
3. **无物理/碰撞**：仅 `GE_Plane`（视锥体裁剪原语）与射线函数，无真实物理系统。
4. **场景纯代码构建**：无序列化/编辑器，无资源加载系统（除 StbImageSharp 图片）。
5. **渲染发生在 Updata 阶段**：相机 `Updata()` 内执行管线（含 `RenderToScreen`），`OnRenderFrame` 只做 `SwapBuffers`；`MeshRendTask` 仍固定使用 `GE_Camera.Main`。
6. **Framebuffer 生命周期**：`GE_2DRenderTexture.Destroy()` 需手动管理；`MeshRendTask.EnsureOutputSize()` 只在渲染尺寸变化时重建。
7. `RendTask.InputRT0` 需外部赋值，否则 `Blit` 使用空纹理。

---

## 7. 构建与运行

```bash
# 在 GomEngin_CSharp/GomEngin_CSharp 目录下
dotnet build
dotnet run
```

脚本/着色器资源（`Assets/`）已配置为 `CopyToOutputDirectory="PreserveNewest"`，会一并复制到输出目录，shader 以相对路径读取，因此**运行目录必须包含 `Assets/Shader/...`**。

> 快速验证引擎可用性：先看 `Program/Program.cs`（入口），再读 `Program/GE_SimpleMeshRendProgram.cs`（完整使用样例），然后按需深入 `Libs/GomEngine/Engine/` 与 `BuiltinComponent/`。