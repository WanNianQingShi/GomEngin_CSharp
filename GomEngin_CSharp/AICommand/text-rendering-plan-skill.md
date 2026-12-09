---
name: "gomengine-text-rendering-plan"
description: "GomEngine 文字渲染方案：字体栅格化选型、字形图集、排版换行、文本网格生成、着色器与渲染接入、性能与风险。当用户要设计/实现 UI 文本渲染、字体图集或排查文字显示问题时调用。"
---

# GomEngine 文字渲染方案

> 本文件是“施工图”，与 `ui-system-plan-skill.md` 配套：那份文档定义 UI 骨架，本文件只解决**文字怎么变成像素**。
> 基于仓库现状：C# 12 / .NET 10 / OpenTK 4.9.4 / StbImageSharp 2.30.15，渲染在 `GE_Camera.Updata()` 内由相机管线完成。

---

## 1. 目标与非目标

### 目标
- 屏幕空间 UI 文本：任意字号、任意颜色、任意透明度，可换行、可对齐。
- 中英文混排可用（中文按字符断行，英文按单词断行）。
- 与现有 `GE_` 组件体系、`GE_Material`、`GE_Shader` 约定无缝对接。
- 文本网格只在内容/尺寸变化时重建，稳定帧零分配。
- 同字体同图集的连续文本合并为一次 draw。

### 非目标（首版）
- 富文本（多颜色/多字号混排、超链接）。
- 阿拉伯文/希伯来文 RTL 双向排版、复杂连字（ligature）。
- Emoji 彩色字形（COLR/CPAL/SVG）。
- 编辑器内所见即所得排版、字体子集化工具链。

---

## 2. 现状约束（来自实际代码）

| 事实 | 位置 | 对文字渲染的影响 |
|---|---|---|
| 引擎无任何字体/字形栅格化能力，只有 `StbImageSharp` 解码位图 | `csproj`、`GE_RenderTexture.cs` | 必须新增字体库，或改用预烘焙位图字体 |
| `GE_Shader` 构造时自动在文件内容前插入 `#version 330 core` + include 扩展 | `GE_Shader.cs` `AutoInsertShaderTextHeader` | 着色器文件内**不能**再写 `#version` / `#extension` |
| `GE_Shader` 每次 `new` 都会编译链接 | `GE_Shader.cs` | 文本材质与着色器必须缓存，禁止逐字/逐帧创建 |
| 顶点属性通过 `QiuckSetVertexAttribPointer(profiles)` 按名字查 location 并设置 stride | `GE_Shader.cs` | 文本顶点布局可自由定义，但 stride 由 profile 的 Size 之和推导 |
| `GE_Material` 按类型字典上传 uniform，纹理绑定从 unit 0 顺序递增 | `GE_Material.cs` | 图集纹理可直接用 `TextureProperties["uTexture0"] = texId` |
| `GE_Material.UseShader()` = `Shader.Use()` + 全局/局部属性下发 | `GE_Material.cs` | 每批绘制前调用一次即可 |
| `GraphicTool.Blit` 会 `GL.Clear` 颜色+深度 | `GE_RenderTexture.cs` | 文本绝不能走 Blit，否则擦掉背景 |
| `GE_2DRenderTexture` 必建 FBO + 深度 RBO | `GE_RenderTexture.cs` | 字体图集是纯纹理，应使用轻量纹理对象 |
| UI 渲染任务建议「不清屏 + 开混合 + 关深度」 | `ui-system-plan-skill.md` §5.3 | 文本作为 UI 批次的一部分，共享这套 GL 状态 |
| 屏幕尺寸以 Framebuffer 像素为准 | `GE_GameProgram.cs`、`GE_Camera.cs` | 字号单位定为“Framebuffer 像素”，DPI 缩放由 CanvasScaler 统一处理 |
| 生命周期回调名为 `Updata`，`Start` 必须 `base.Start()` | `GE_Component.cs`、`GE_GameObjectLoopRun.cs` | 文本组件同样遵守，否则反射静默失效 |

---

## 3. 技术选型对比

| 方案 | 依赖 | 中文 | 缩放清晰度 | 实现量 | 内存 | 结论 |
|---|---|---|---|---|---|---|
| **A. 动态字形图集（StbTrueTypeSharp）** | 新增 1 个纯 C# 包 | 支持（按需栅格化） | 按字号栅格化，同字号清晰 | 中 | 图集 1~2 张 1024² | **推荐** |
| B. 预烘焙位图字体（PNG + 度量表） | 零新增依赖（StbImageSharp） | 支持但需预生成，中文图集巨大 | 固定字号清晰，放大糊 | 小 | 中文字库可达 10~40MB | 备选/降级 |
| C. SDF / MSDF 字体 | 新增离线工具链 | 支持 | 任意缩放锐利 | 大（需生成工具） | 小 | Phase 4 再考虑 |
| D. 系统字体 API（DirectWrite / FreeType 原生） | 原生互操作 | 支持 | 好 | 大且跨平台难 | 中 | 不推荐（破坏纯托管部署） |

推荐 A，理由：
1. `StbTrueTypeSharp` 是纯 C#（stb_truetype 的托管移植），与现有 `StbImageSharp` 同源，无原生 `.dll`/`.so` 打包问题，跨平台部署不变。
2. 只需按“实际用到的字符 + 实际字号”栅格化，中文场景不会把整个字库塞进显存。
3. 失败可平滑降级到方案 B（接口一致：都产出 `GE_FontAtlas` + `GE_GlyphMetrics`）。

> 若坚持零新增依赖，则先做方案 B：用 `GE_Texture2D` 加载一张预生成图集 PNG，度量表用 JSON 或硬编码结构体。二者共用同一套排版与渲染代码，切换只替换 `GE_FontAsset` 的加载实现。

---

## 4. 核心架构

```
                 ┌─────────────────────────────────────────┐
  字体文件 .ttf →│ GE_FontAsset                            │
                 │  ├ FontInfo（ascent/descent/lineGap）   │
                 │  ├ GlyphTable: char → GE_GlyphMetrics   │
                 │  ├ KerningTable（可选）                 │
                 │  └ Pages: List<GE_FontAtlasPage>        │
                 └───────────────┬─────────────────────────┘
                                 │ 按需栅格化 / 图集装箱
                 ┌───────────────▼─────────────────────────┐
                 │ GE_FontAtlasPage                        │
                 │  ├ GE_Texture2D（R8 单通道）            │
                 │  └ RowPacker（行式装箱，padding=1~2px） │
                 └───────────────┬─────────────────────────┘
                                 │ 字形矩形 + UV
   string + 字号 + Rect → ┌──────▼──────────────────────────┐
                 │ GE_TextLayout（纯算法，无 GL）           │
                 │  换行 → 行高 → 对齐 → 每字形摆放位置     │
                 └──────────────┬──────────────────────────┘
                                │ 摆放结果
                 ┌──────────────▼──────────────────────────┐
                 │ GE_TextMeshBuilder（纯算法，无 GL）      │
                 │  生成 float[] 顶点 + uint[] 索引         │
                 │  layout: aPos(2) aUV(2) aColor(4)       │
                 └──────────────┬──────────────────────────┘
                                │ 顶点/索引（脏时重建）
                 ┌──────────────▼──────────────────────────┐
                 │ GE_UIText（GE_Component）                │
                 │  text/font/fontSize/color/对齐/换行       │
                 └──────────────┬──────────────────────────┘
                                │ 收集批次
                 ┌──────────────▼──────────────────────────┐
                 │ UI 渲染任务（GE_UIRendTask 的文本 Pass） │
                 │  按 (shader, 图集页) 合批 → DrawElements  │
                 └─────────────────────────────────────────┘
```

分层原则：
- **排版与网格生成是纯 CPU 算法**，不碰 GL，可单测。
- **字体资源与 GL 纹理解耦**：`GE_FontAsset` 持有图集页，页里才持 `GE_Texture2D`。
- **文本组件只存数据与脏标记**，几何由 `GE_UISystem` 在布局阶段统一重建。

---

## 5. 数据结构定义

```csharp
// 单个字形在图集中的位置与排版度量（全部为像素单位）
public struct GE_GlyphMetrics
{
    public char Codepoint;      // 字符
    public int PageIndex;       // 所在图集页
    public int X, Y, W, H;      // 图集内像素矩形（含 padding）
    public float Advance;       // 水平步进（已乘以缩放）
    public float BearingX;      // 位图相对笔位的水平偏移
    public float BearingY;      // 位图相对基线的垂直偏移（向上为正）
}

// 字体资源：度量 + 字形表 + 图集页
public class GE_FontAsset
{
    public string Name;
    public int RasterizedSize;          // 该资源对应的栅格化字号（像素）
    public float Ascent;                // 基线到顶（正）
    public float Descent;               // 基线到底（负）
    public float LineGap;
    public float LineHeight => Ascent - Descent + LineGap;
    public Dictionary<char, GE_GlyphMetrics> Glyphs = new();
    public List<GE_FontAtlasPage> Pages = new();
    public bool IsSdf;                  // 预留：SDF 方案

    public bool TryGetGlyph(char c, out GE_GlyphMetrics g);
    public float GetKerning(char a, char b);   // 无 kern 表时返回 0
}

// 图集页：一张 R8 纹理 + 行式装箱器
public class GE_FontAtlasPage
{
    public GE_Texture2D Texture;
    public int Size;                    // 正方形边长，默认 1024
    public int CursorX, CursorY, RowHeight;
    public int Padding = 1;             // 防线性采样串色

    public bool TryAlloc(int w, int h, out int x, out int y);
}
```

`GE_UIText` 组件字段（数据层，不参与 GL）：

```csharp
public class GE_UIText : GE_UIElement
{
    public string text = "";
    public GE_FontAsset font;                 // null 时用默认字体
    public int fontSize = 16;                 // 目标显示字号（Framebuffer 像素）
    public Color4 color = Color4.White;
    public float lineSpacing = 0f;            // 额外行距（像素）
    public float characterSpacing = 0f;       // 额外字距（像素）
    public TextAlign horizontal = TextAlign.Left;
    public TextVerticalAlign vertical = TextVerticalAlign.Top;
    public bool wordWrap = true;
    public bool richText = false;             // 预留
}
```

关键点：**`fontSize` 是显示字号，`GE_FontAsset.RasterizedSize` 是栅格化字号**。二者不同（例如 UI 缩放导致显示 24px 但图集是 32px 栅格化），绘制时按 `fontSize / RasterizedSize` 等比缩放顶点，只在比例偏离过大时重新栅格化。

---

## 6. 字形栅格化（StbTrueTypeSharp）

### 6.1 加载与缩放

```csharp
using StbTrueTypeSharp;   // 包：StbTrueTypeSharp（纯 C# 移植）

byte[] fontData = File.ReadAllBytes("Assets/Fonts/SourceHanSansSC.ttf");
stbtt_fontinfo info = new stbtt_fontinfo();
unsafe { fixed (byte* p = fontData) { stbtt_InitFont(info, p, 0); } }

// 像素字号 → stbtt 缩放因子
float scale = stbtt_ScaleForPixelHeight(info, rasterSize);
int ascent, descent, lineGap;
stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);
// 换算成像素
float ascentPx  = ascent  * scale;
float descentPx = descent * scale;   // 负数
float lineGapPx = lineGap * scale;
```

要点：
- `ScaleForPixelHeight` 保证“大写字母高度 ≈ rasterSize 像素”，与 Unity/浏览器 `font-size` 语义接近。
- `stbtt_fontinfo` 内部保存指向 `fontData` 的裸指针，**必须把 `byte[]` 长期持有**（放在 `GE_FontAsset` 里），否则 GC 移动后指针悬空。

### 6.2 单字形栅格化流程

```csharp
// 1) 码点 → glyph index（处理缺失字符）
int gi = stbtt_FindGlyphIndex(info, codepoint);

// 2) 水平度量
int advance, lsb;
stbtt_GetGlyphHMetrics(info, gi, &advance, &lsb);

// 3) 位图包围盒（相对笔位/基线的偏移）
int x0, y0, x1, y1;
stbtt_GetGlyphBitmapBox(info, gi, scale, scale, &x0, &y0, &x1, &y1);
int w = x1 - x0, h = y1 - y0;

// 4) 在图集页中分配矩形（带 padding）
if (!page.TryAlloc(w + pad * 2, h + pad * 2, out int px, out int py))
    → 新建一页（或对超大字形单独成页）

// 5) 栅格化到图集页的指定区域（目标为 8bit 灰度）
stbtt_MakeGlyphBitmap(info, pagePtr, w, h, page.Stride, scale, scale, gi);

// 6) 记录度量
glyph.Advance  = advance * scale;
glyph.BearingX = x0 * scale;
glyph.BearingY = -y0 * scale;    // 注意：y0 向上为负，转成“基线向上为正”
glyph.X = px + pad; glyph.Y = py + pad; glyph.W = w; glyph.H = h;
```

### 6.3 图集页与装箱

- 页尺寸默认 `1024×1024`，`PixelInternalFormat.R8`，`PixelFormat.Red`，`PixelType.UnsignedByte`。
- 行式装箱：当前行放不下就换行（`CursorY += RowHeight + padding`），行放不下就新开一页。
- **padding = 1~2px** 且字形本身不写 padding 区域（保持 0），避免 `Linear` 采样把邻字串进来。
- 图集页更新后调用 `GE_Texture2D.UpdatePixels()`（内部 `GL.TexSubImage2D`），**不要整张重建纹理**。
- 首版可只支持 1 页；溢出时按“换字号/换字体资源”降级，或在 `GE_UIText` 里记录警告。

### 6.4 字号策略（重要）

| 场景 | 做法 |
|---|---|
| 首次使用某字体 | 按 `fontSize` 建一个 `GE_FontAsset`（`RasterizedSize = fontSize`） |
| 显示字号 < 栅格化字号 | 直接缩顶点（清晰度足够，避免再栅格化） |
| 显示字号 > 栅格化字号 × 1.25 | 新建/复用该字号的 `GE_FontAsset`（按字号缓存，LRU 上限 4~8 个） |
| UI 整体缩放（CanvasScaler） | 传进 `fontSize` 的已是缩放后的像素值，天然处理 |

缓存键：`(fontFile, rasterSize)` → `GE_FontAsset`。字体资源全局静态缓存，生命周期与 GL 上下文一致。

---

## 7. 排版算法（GE_TextLayout）

输入：`text`、`GE_FontAsset`、`fontSize`、可用宽度（`Rect.Width`）、`wordWrap`、`lineSpacing`、`characterSpacing`。
输出：若干行，每行含字形序列与坐标（相对文本矩形左上角）。

### 7.1 断行

1. 按 `\n` 先切硬换行。
2. 段内遍历字符，累加 `Advance + characterSpacing + kerning`：
   - 超过可用宽度 → 在**最后一个合法断点**回退。
   - 英文合法断点：空格、连字符 `-`、斜杠；找不到则强制按字符断（避免溢出）。
   - CJK（U+4E00–U+9FFF、U+3000–U+303F、U+FF00–U+FFEF）**每个字符都是合法断点**。
   - 断行后丢弃行首空格。
3. `wordWrap == false`：只在 `\n` 处断行，允许溢出（由遮罩裁剪）。

> 断点用“索引数组 + 贪心回退”实现，O(n)，不构建正则。

### 7.2 行高与基线

```
lineHeight = font.LineHeight * (fontSize / font.RasterizedSize) + lineSpacing
baselineY(i) = rect.Top + ascentPx + i * lineHeight      // y 向下为正
```

### 7.3 对齐

| 水平 | 计算 |
|---|---|
| Left | `x = rect.Left` |
| Center | `x = rect.Left + (rect.Width - lineWidth) / 2` |
| Right | `x = rect.Right - lineWidth` |

| 垂直 | 计算 |
|---|---|
| Top | 首行基线 = `rect.Top + ascentPx` |
| Middle | 首行基线 = `rect.Top + (rect.Height - totalTextHeight) / 2 + ascentPx` |
| Bottom | 首行基线 = `rect.Bottom - totalTextHeight + ascentPx` |

`totalTextHeight = lineCount * lineHeight - lineSpacing`（末行不计额外行距）。

### 7.4 字形摆放（像素，左上原点、y 向下）

```
penX = lineStartX
penY = baselineY
for glyph:
    quadLeft   = penX + glyph.BearingX * s
    quadTop    = penY - glyph.BearingY * s        // BearingY 向上为正 → y 向下要减
    quadRight  = quadLeft + glyph.W * s
    quadBottom = quadTop  + glyph.H * s
    penX += glyph.Advance * s + characterSpacing + kerning(a,b)
```

其中 `s = fontSize / font.RasterizedSize`。空字符（空格）只推进 `penX`，不产生四边形。

---

## 8. 顶点生成与坐标转换（GE_TextMeshBuilder）

### 8.1 顶点布局

| location | 属性 | 类型 | 说明 |
|---|---|---|---|
| 0 | `aPos` | vec2 | 直接写 NDC（-1~1），CPU 完成像素→NDC |
| 1 | `aUV` | vec2 | 图集 UV（0~1） |
| 2 | `aColor` | vec4 | 逐顶点颜色（含整体透明度） |

stride = `2 + 2 + 4 = 8` floats = 32 bytes。

> 也可以像 UI 方案那样在顶点着色器里用 `uScreenSize` 做像素→NDC，但会让 uniform 随窗口变化而失效，**推荐 CPU 端直接写 NDC**，顶点数据与窗口尺寸解耦（窗口变化时只需重建一次布局）。

### 8.2 像素 → NDC

```csharp
// 屏幕像素：左上原点，x 向右，y 向下；目标渲染尺寸 = target.Width/Height
static Vector2 PixelToNdc(float x, float y, int w, int h)
    => new Vector2(x / w * 2f - 1f, 1f - y / h * 2f);
```

注意：
- NDC 的 y 向上为正，因此 `1 - y/h*2` 完成翻转。
- 使用 `target.Width/Height`（Framebuffer 像素），不是窗口客户区尺寸。
- 坐标**不要**四舍五入到整数，保留小数可让字形落在子像素上，滚动时不会抖动；仅当 `pixelPerfect` 时把 `penX` 取整。

### 8.3 UV 计算

```csharp
float u0 = glyph.X / (float)page.Size;
float v0 = glyph.Y / (float)page.Size;
float u1 = (glyph.X + glyph.W) / (float)page.Size;
float v1 = (glyph.Y + glyph.H) / (float)page.Size;
```

**必须与上传行序一致**：图集数据按“从上到下”的行序上传，GL 中第一行数据对应 `t = 0`，所以 `glyph.Y` 较小 → `v` 较小 → 对应**字形顶部**。摆放时保持：

```
quadTop    ↔ (u0, v0)   quadBottom ↔ (u0, v1)
quadRight  ↔ (u1, v0)   ...
```

若发现文字上下颠倒，说明栅格化时做了 Y 翻转，二选一即可（推荐统一“不翻转位图 + 上面的映射”）。

### 8.4 四边形与索引

```csharp
int baseIndex = vertexCount;   // 已写入的顶点数
// 顺时针 4 顶点（左上、右上、右下、左下）
vertices.Add(PixelToNdc(left,  top),    new Vector2(u0, v0), color);
vertices.Add(PixelToNdc(right, top),    new Vector2(u1, v0), color);
vertices.Add(PixelToNdc(right, bottom), new Vector2(u1, v1), color);
vertices.Add(PixelToNdc(left,  bottom), new Vector2(u0, v1), color);
indices.Add(baseIndex + 0, baseIndex + 1, baseIndex + 2);
indices.Add(baseIndex + 0, baseIndex + 2, baseIndex + 3);
```

- 关闭背面剔除（`GL.Disable(EnableCap.CullFace)`），索引方向不敏感。
- 顶点数据用 `float[]` + 手写索引偏移写入，避免每字形分配 `Vector2` 结构体数组；也可以直接维护 `List<float>`。
- 文本网格重建只在 `text/fontSize/font/Rect/对齐/wordWrap` 变化时发生（脏标记）。

### 8.5 空文本与不可见处理

- `text` 为空 → 不产生顶点，仍参与布局（占位高度 = `lineHeight`）。
- `color.a == 0` 或 GameObject `active == false` → 跳过绘制，但保持布局尺寸，避免同排其它元素跳动。

---

## 9. 着色器

新增资源（`Assets` 已在 `csproj` 中配置 `CopyToOutputDirectory`）：

```
Assets/Shader/UI/UIText.vert
Assets/Shader/UI/UIText.frag
```

`UIText.vert`（**文件内不写 `#version`**，`GE_Shader` 会自动插入）：

```glsl
layout (location = 0) in vec2 aPos;
layout (location = 1) in vec2 aUV;
layout (location = 2) in vec4 aColor;

out vec2 vUV;
out vec4 vColor;

void main()
{
    vUV = aUV;
    vColor = aColor;
    gl_Position = vec4(aPos, 0.0, 1.0);
}
```

`UIText.frag`（图集为单通道 alpha）：

```glsl
in vec2 vUV;
in vec4 vColor;
out vec4 FragColor;

uniform sampler2D uTexture0;   // 字体图集页（R8）

void main()
{
    float a = texture(uTexture0, vUV).r;
    FragColor = vec4(vColor.rgb, vColor.a * a);
}
```

要点：
- 图集是灰度 alpha，采样 `.r` 即可；不读 `.a`（`R8` 的 alpha 恒为 1）。
- 混合必须 `SrcAlpha, OneMinusAlpha`（文字边缘的抗锯齿来自 8bit 灰度值）。
- 若后续做 SDF：`frag` 改成 `smoothstep(0.5 - w, 0.5 + w, a)`，顶点结构不变，只换材质与 `GE_FontAsset.IsSdf`。
- 想要描边/阴影：同一批顶点用不同 `uOutline` 材质偏移绘制一次（Phase 4）。

---

## 10. 渲染接入与批处理

### 10.1 绘制顺序

文本是 UI 元素的一种，绘制顺序由 UI 元素树顺序决定（见 `ui-system-plan-skill.md` §5.2）。因此**不能**把所有文本单独提到最后一趟绘制，否则会和图片/按钮背景的遮挡关系错乱。

实现方式：`GE_UIRendTask` 遍历元素时，文本元素向“当前批次”追加顶点；遇到以下情况先 flush：

1. 纹理（图集页）变化；
2. 着色器变化（UI 图片材质 vs 文本材质）；
3. `ClipRect` 变化（需要改 `GL.Scissor`）；
4. 遍历切换到下一个 Canvas。

### 10.2 批次绘制

```csharp
void FlushBatch()
{
    if (vertexCount == 0) return;

    material.Properties.TextureProperties["uTexture0"] = page.Texture.GLTextureID;
    material.UseShader();                       // 内部 Shader.Use + 属性下发

    // 动态缓冲：容量不足才扩容，避免每帧 GenBuffer
    if (VBO == 0) { VBO = GL.GenBuffer(); VAO = GL.GenVertexArray(); EBO = GL.GenBuffer(); }
    GL.BindVertexArray(VAO);
    GL.BindBuffer(BufferTarget.ArrayBuffer, VBO);
    GL.BufferData(BufferTarget.ArrayBuffer, vertexBytes, vertexData, BufferUsageHint.DynamicDraw);
    GL.BindBuffer(BufferTarget.ElementArrayBuffer, EBO);
    GL.BufferData(BufferTarget.ElementArrayBuffer, indexBytes, indexData, BufferUsageHint.DynamicDraw);

    material.Shader.QiuckSetVertexAttribPointer(TextAttribProfiles);   // aPos2 / aUV2 / aColor4

    GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
    ResetBatch();
}
```

GL 状态（由 UI 任务统一设置，文本复用）：

```csharp
GL.Disable(EnableCap.DepthTest);
GL.Disable(EnableCap.CullFace);
GL.Enable(EnableCap.Blend);
GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
// 注意：不清屏，否则会擦掉 3D 背景
```

### 10.3 与 UI 图片批次的区别

| 项 | UI 图片 | UI 文本 |
|---|---|---|
| 顶点 | `aPos2 + aUV2 + aColor4`（同布局） | 同布局 |
| 纹理 | 图片纹理（RGBA） | 字体图集页（R8） |
| 采样 | `.rgba` | `.r` 作 alpha |
| 着色器 | `UI.frag` | `UIText.frag` |
| 网格 | 每元素 4 顶点 | 每字形 4 顶点，随文本长度增长 |

> 若把图片与文本统一到一个着色器里用 `uUseTexture` + `uIsAlphaAtlas` 开关控制，可以进一步减少着色器切换；首版建议两个着色器，语义更清晰。

---

## 11. 集成点与文件清单

| 文件 | 类型 | 改动 |
|---|---|---|
| `Libs/GomEngine/UI/Text/GE_GlyphMetrics.cs` | 新增 | 字形度量结构体 |
| `Libs/GomEngine/UI/Text/GE_FontAtlasPage.cs` | 新增 | 图集页 + 行式装箱 |
| `Libs/GomEngine/UI/Text/GE_FontAsset.cs` | 新增 | 字体资源（度量/字形表/页/字号缓存） |
| `Libs/GomEngine/UI/Text/GE_FontLoader.cs` | 新增 | `StbTrueTypeSharp` 加载与栅格化 |
| `Libs/GomEngine/UI/Text/GE_FontCache.cs` | 新增 | 静态缓存 `(fontPath, rasterSize) → GE_FontAsset` |
| `Libs/GomEngine/UI/Text/GE_TextLayout.cs` | 新增 | 断行/行高/对齐/摆放（纯算法） |
| `Libs/GomEngine/UI/Text/GE_TextMeshBuilder.cs` | 新增 | 顶点与索引生成 |
| `Libs/GomEngine/UI/GE_UIText.cs` | 新增 | 文本组件（数据 + 脏标记） |
| `Libs/GomEngine/UI/GE_UIRendTask.cs` | 修改 | 增加文本批次 flush 与 scissor 处理 |
| `Libs/GomEngine/Engine/GE_Texture2D.cs` | 新增（若尚未实现） | 轻量纹理，支持 `R8` 与 `TexSubImage2D` 更新 |
| `Assets/Shader/UI/UIText.vert/.frag` | 新增 | 文本着色器 |
| `Assets/Fonts/*.ttf` | 新增资源 | 中文字体（注意体积与授权） |
| `GomEngin_CSharp.csproj` | 修改 | 增加 `StbTrueTypeSharp` 包引用（仅方案 A） |
| `Program/GE_SimpleMeshRendProgram.cs` | 修改 | 示例：一行文本 + 一个按钮标签 |

> `unsafe` 代码：`StbTrueTypeSharp` 的 API 大量使用指针，需在 `csproj` 加 `<AllowUnsafeBlocks>true</AllowUnsafeBlocks>`，或改用其托管封装重载（若提供）。这是方案 A 唯一的工程性代价。

---

## 12. 分阶段任务与验收

| 阶段 | 内容 | 验收 |
|---|---|---|
| T0 | `GE_Texture2D`（R8/`TexSubImage2D`）+ `UIText` 着色器 + 硬编码位图字体（用 StbImageSharp 加载一张预生成 PNG） | 屏幕上出现一行英文，颜色正确，背景不被擦除 |
| T1 | `GE_FontAsset`/`GE_FontAtlasPage` + 行式装箱 + 单行排版（不换行） | 任意字符串正确显示，字间距正常 |
| T2 | `GE_TextLayout` 断行 + 水平/垂直对齐 + 多行 | 中英文混排、按宽度换行、三种对齐正确 |
| T3 | `StbTrueTypeSharp` 动态栅格化 + 字号缓存 | 中文正常、切换字号清晰、图集页按需增长 |
| T4 | 合批 + 动态 VBO 复用 + 脏标记重建 | 200 字稳定帧、无每帧分配、稳定帧 0 次 `BufferData` |
| T5 | 描边/阴影/（可选）SDF | 视觉效果达标，顶点结构不变 |

每阶段都可独立运行验证，不阻塞 UI 其它模块。

---

## 13. 性能要点

| 项 | 做法 |
|---|---|
| 字形缓存 | 同字符同字号只栅格化一次；`Dictionary<char, GE_GlyphMetrics>` |
| 字体资源缓存 | `(fontPath, rasterSize)` 全局静态缓存，按 LRU 淘汰（上限 4~8） |
| 网格重建 | 脏标记驱动：内容/尺寸/字体/对齐变化才重建；稳定帧零重建 |
| 顶点缓冲 | VBO/EBO 常驻复用，`BufferData(DynamicDraw)` 覆盖；容量不足才扩容 |
| 合批 | 同图集页 + 同着色器 + 同 ClipRect 连续元素合并一次 `DrawElements` |
| 避免分配 | 顶点写入用 `float[]` 复用缓冲 + 计数，不用 `List<Vector2>` 逐字 `Add` |
| 图集上传 | 新增字形只 `TexSubImage2D` 局部更新，不重建整张纹理 |
| 空白裁剪 | 空字符不生成四边形；`color.a==0` 直接跳过 |
| 文字排版 | 只在布局阶段算一次，命中测试用整体 Rect，不逐字判断 |

---

## 14. 风险与边界情况

| 风险/边界 | 说明 | 处理 |
|---|---|---|
| Y 轴方向 | 图集行序、UV、NDC 三处都可能翻转 | 固定约定：图集从上到下、`v = Y/size`、NDC 用 `1 - y/h*2`；写一次验证用例 |
| 线性采样串色 | 相邻字形渗到边缘 | 图集 padding 1~2px + `ClampToEdge` |
| 图集溢出 | 中文大量字符 + 大字号 | 多页（多次 draw）或按字号分资源；溢出打警告不崩溃 |
| 字号切换模糊 | 显示字号远大于栅格化字号 | 超过 1.25× 时重新栅格化 |
| 子像素抖动 | 滚动时字形跳动 | 保留小数坐标；`pixelPerfect` 时才取整 |
| 中文断行 | 英文按空格断行对中文无效 | CJK 逐字可断；标点避头尾为可选增强 |
| 缺失字符 | 字体无该码点 | `stbtt_FindGlyphIndex` 返回 0 → 画 `□` 或跳过并计数警告 |
| 字体授权 | 中文字体体积大且可能有商用限制 | 选开源字体（如思源黑体/Noto Sans SC），记录在资源说明中 |
| `unsafe` 代码 | StbTrueTypeSharp 指针 API | `csproj` 开 `AllowUnsafeBlocks`，或改用托管重载 |
| GL 状态污染 | 混合/scissor/深度未复位 | UI 任务结束时统一复位 |
| 每帧 `new GE_Shader` | 触发编译链接 | 材质与着色器静态缓存，只 `new` 一次 |
| GC 与裸指针 | `byte[]` 被回收导致字体指针悬空 | `GE_FontAsset` 长期持有 `byte[]`，字体资源不释放 |
| 高 DPI | 窗口坐标 ≠ Framebuffer 像素 | 字号与坐标一律用 Framebuffer 像素，输入层做缩放映射 |

---

## 15. 测试用例清单

1. **单字符**：`"A"`、`"中"`、`" "`、`"\n"` 各自位置与尺寸正确。
2. **基线对齐**：`"Hg"` 的降部（g 下伸）不越界、`"A"` 顶部贴齐。
3. **多行**：`"Hello\nWorld"` 行高 = `LineHeight + lineSpacing`。
4. **换行**：宽度限制下英文按单词断、中文按字符断、超长单词强制断。
5. **对齐**：Left/Center/Right 在相同文本下水平位置关系正确；Top/Middle/Bottom 垂直正确。
6. **颜色与透明**：`alpha=0.5` 与背景混合结果符合预期。
7. **字号切换**：16/24/48 三档均清晰，无拉伸模糊。
8. **图集增长**：输入 2000 个不重复汉字不崩溃（或按设计降级并告警）。
9. **窗口缩放**：拉伸窗口后文本按像素定位不偏移、不拉伸变形。
10. **性能**：200 字稳定帧，稳定帧内无 `BufferData`/无新分配（用计数器验证）。
11. **回归**：3D 场景 + 颜色后处理 + UI 文本同屏，3D 画面未被擦除、UI 在最上层。

---

## 16. 交付 Checklist

- [ ] T0：`GE_Texture2D`（R8 + `TexSubImage2D`）、`UIText` 着色器、位图字体通路
- [ ] T1：`GE_FontAsset` / `GE_FontAtlasPage` / 行式装箱 / 单行排版
- [ ] T2：`GE_TextLayout` 断行 + 对齐 + 多行
- [ ] T3：`StbTrueTypeSharp` 动态栅格化 + 字号缓存（含 `AllowUnsafeBlocks`）
- [ ] T4：合批 + VBO 复用 + 脏标记重建 + 性能用例通过
- [ ] T5（可选）：描边 / 阴影 / SDF
- [ ] 测试用例 1~11 通过
- [ ] 更新本文件的阶段勾选与选型记录

---

## 17. 需要确认的决策点

| 编号 | 决策 | 推荐 | 影响 |
|---|---|---|---|
| T-D1 | 字体方案 | **A：`StbTrueTypeSharp` 动态图集** | 新增 1 个 NuGet 包 + 开 `unsafe` |
| T-D2 | 降级方案 | 保留 B：预烘焙图集（零依赖） | 接口一致，只需替换加载器 |
| T-D3 | 顶点坐标 | **CPU 直接写 NDC** | 顶点与窗口尺寸解耦 |
| T-D4 | 图集格式 | `R8` 单通道 | 显存最省，着色器采样 `.r` |
| T-D5 | 文本绘制位置 | 跟随 UI 元素树顺序（不单独提到最后） | 保证与图片/按钮的遮挡正确 |

确认 T-D1 后即可从 T0 开始；若希望零新增依赖，则直接走 B，跳过 T3 的字体库引入，其余阶段完全复用。