在 OpenTK 中实现 `GL_ARB_shading_language_include` 的核心思路，是**利用 OpenTK 已有的 P/Invoke 绑定，在 GPU 驱动中构建一个“虚拟文件系统”**。这与从本地磁盘 `#include` 文件的方式截然不同，所有被包含的代码都需要先通过 `glNamedStringARB` 上传到 OpenGL 上下文中，并赋予一个以 `/` 开头的路径名。

### 📋 第一步：检查扩展支持

在调用任何函数前，必须先确认驱动是否支持该扩展。在 OpenTK 中，标准的检查方式如下：

```csharp
bool supportsInclude = GL.GetString(StringName.Extensions)
                         .Contains("GL_ARB_shading_language_include");
if (!supportsInclude) {
    // 扩展不可用，需回退到构建期预处理方案
}
```
对于 OpenGL 3.0+ 的核心模式，更严谨的做法是使用 `GL.GetStringi` 逐一查询扩展列表，因为 `GL.GetString(StringName.Extensions)` 在核心模式下可能返回空字符串。

### 🔗 第二步：函数绑定现状

OpenTK 的 `GLCore.cs` 中实际上已经通过 `DllImport` 声明了部分关键函数，例如：
- `glNamedStringARB`（对应 `NamedStringARB`）
- `glGetNamedStringivARB`

但这些是 `internal` 方法，且**并非所有相关函数都有完整绑定**。一个稳健的实现需要自行补齐或封装以下全部函数：

| 函数 | 作用 |
| :--- | :--- |
| `glNamedStringARB` | 创建/更新一个命名字符串（核心） |
| `glDeleteNamedStringARB` | 删除命名字符串 |
| `glIsNamedStringARB` | 检查某个路径名是否已存在 |
| `glCompileShaderIncludeARB` | **关键**：带包含路径编译着色器 |
| `glGetNamedStringARB` | 获取命名字符串的内容 |
| `glGetNamedStringivARB` | 获取命名字符串的长度或类型 |

如果 OpenTK 版本较旧，可以通过 `GL.GetAddress("glNamedStringARB")` 获取函数指针，再用 `Marshal.GetDelegateForFunctionPointer` 手动构建委托来调用。

### 🗂️ 第三步：构建虚拟文件系统

所有将被 `#include` 的文件，都必须先注册到 OpenGL 中。命名字符串的路径**必须以 `/` 开头**，并且遵循 GLSL 附录 A 的路径规范。

```csharp
// 将 common/lighting.glsl 的内容注册为 "/common/lighting.glsl"
string source = File.ReadAllText("common/lighting.glsl");
GL.NamedStringARB(
    ArbShadingLanguageInclude.ShaderIncludeArb, // 类型固定为 SHADER_INCLUDE_ARB
    -1,                                         // name 长度，-1 表示 null 终止
    "/common/lighting.glsl",
    -1,                                         // string 长度，-1 表示 null 终止
    source
);
```
如果传入的长度为负数，驱动会将其视为以 `null` 结尾的字符串。命名空间是**全局**的，所有着色器共享同一套虚拟文件系统，因此路径规划需要像真实文件系统一样谨慎。

### 🎯 第四步：使用 `glCompileShaderIncludeARB` 编译

这是最容易出错的一步。注册了命名字符串之后，**不能**再使用普通的 `GL.CompileShader`，而必须调用 `glCompileShaderIncludeARB`，并通过其参数传入**包含搜索路径列表**，驱动才会在这些路径下解析 `#include` 指令。

```csharp
int shader = GL.CreateShader(ShaderType.VertexShader);
GL.ShaderSource(shader, mainShaderSource); // 主着色器源码照常传入

// 关键：使用扩展专用的编译函数，传入搜索路径
GL.CompileShaderIncludeARB(
    shader,
    1,                                    // 搜索路径数量
    new[] { "/common/" },                 // 驱动将在 "/common/" 下查找被包含文件
    null                                  // 长度数组，null 表示路径为 null 终止
);

GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
if (status == 0) {
    string log = GL.GetShaderInfoLog(shader);
    // 日志中会包含从虚拟路径解析出的包含链信息
}
```

着色的源码中，需要显式启用扩展，然后即可使用 `#include`：

```glsl
#version 330 core
#extension GL_ARB_shading_language_include : require
#include "/common/lighting.glsl"

void main() {
    // 使用 lighting.glsl 中的函数
}
```
使用 `: require` 而非 `: enable` 是更安全的选择，扩展不可用时编译会直接失败，而不是静默产生未定义行为。

### ⚠️ 关键注意事项

**`#version` 必须是物理第一行**。即使使用了 `#include`，主着色器的 `#version` 仍然必须位于所有其他指令之前。被包含文件中**不应包含** `#version` 或 `#extension` 声明，否则预处理后可能破坏规范要求，导致编译失败。

**生命周期管理**。命名字符串与 OpenGL 上下文绑定。上下文销毁或重建后，所有已注册的命名字符串**全部丢失**，需要重新注册。建议在上下文初始化阶段集中完成所有注册，并在上下文丢失/重建时执行相同的注册流程。

**兼容性现实**。`GL_ARB_shading_language_include` 虽然早在 2010 年就已批准，但它在桌面驱动上的实际支持并不均衡（部分 AMD/Intel 驱动历史上曾缺失该扩展）。如果目标用户群体硬件不确定，**将构建期文本预处理作为主方案、运行时扩展作为可选加速**，通常是更务实的工程选择。