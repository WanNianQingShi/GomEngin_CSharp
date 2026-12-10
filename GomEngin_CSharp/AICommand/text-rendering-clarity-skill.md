---
name: "gomengine-text-rendering-clarity"
description: "GomEngine 文字渲染原理与清晰度控制：字形栅格化、R8 图集、排版网格、混合链路，以及文字发虚的四个根因与修复全过程。当排查文字模糊/发虚/字距抖动，或要改动文字渲染与 UI 混合时调用。"
---

# GomEngine 文字渲染原理与清晰度控制

> 本文是**已实现方案**的原理说明与清晰度调优记录，与 `text-rendering-plan-skill.md`（施工图/设计选型）互补：
> 那份讲"怎么设计"，本文讲"实际怎么跑起来的、为什么糊、怎么修到清晰"。
> 代码基线：.NET 10 / OpenTK 4.9.4 / StbTrueTypeSharp 1.26.13。

---

## 1. 适用范围

| 场景 | 是否适用 |
|---|---|
| 排查文字发虚、边缘发灰、字距忽宽忽窄 | ✅ 第 7 章 |
| 新增文本绘制入口（面板标签、调试 HUD） | ✅ 第 5、6 章 |
| 修改 UI 管线混合方式 | ✅ 第 6.3、7.4 节 |
| 换字体库 / 换 SDF 方案 | ⚠️ 先看 `text-rendering-plan-skill.md` §3 |

---

## 2. 全链路总览

```
.ttf/.ttc 字体文件
   │  File.ReadAllBytes + GCHandle(Pinned)          ← 裸指针必须固定
   ▼
GE_FontAsset.Load(path, fontIndex, rasterSize)      ← 静态缓存：path|index|size
   │  按需：stbtt_FindGlyphIndex → HMetrics → BitmapBox
   │        → 行式装箱 → stbtt_MakeGlyphBitmap（8bit 灰度）
   ▼
1024×1024 R8 图集纹理                                ← 每字形一次 glTexSubImage2D 局部更新
   │  GE_GlyphMetrics{ X,Y,W,H, Advance, BearingX, BearingY }
   ▼
GE_TextRenderer / GE_CrispTextRenderer               ← 排版 + 生成顶点（CPU）
   │  像素坐标（左上原点、y 向下）→ NDC
   ▼
UIText.vert / UIText.frag                            ← frag: alpha = texture(uTexture0, vUV).r
   ▼
GE_UIRenderPipline.Execute()                         ← 画进 CameraTargetColorRT（Rgba8）
   ▼
GE_UIRenderPipline.Present()                         ← 全屏 quad 预乘混合叠加到屏幕
```

关键事实：**文字不经过主相机的后处理**。UI 相机在场景列表中最后加入，渲染顺序即列表顺序，所以文字绕开了颜色调整等 Pass。

---

## 3. 字体与栅格化（`GE_FontAsset`）

### 3.1 加载与生命周期

```csharp
byte[] fontData = File.ReadAllBytes(path);
fontDataHandle = GCHandle.Alloc(fontData, GCHandleType.Pinned);
fontDataPtr = (byte*)fontDataHandle.AddrOfPinnedObject();
int offset = StbTrueType.stbtt_GetFontOffsetForIndex(fontDataPtr, fontIndex);
StbTrueType.stbtt_InitFont(fontInfo, fontDataPtr, offset);
```

- `stbtt_fontinfo` 内部保存**裸指针**，`byte[]` 被 GC 移动后指针悬空 → 必须 Pin 且由 `GE_FontAsset` 长期持有。
- `.ttc` 字体集合用 `fontIndex` 选字面（微软雅黑 `msyh.ttc` 用 0）。
- 缓存键 `$"{path}|{fontIndex}|{rasterSize}"`，同三元组复用同一实例与同一张图集。

### 3.2 度量换算

```csharp
pixelScale = stbtt_ScaleForPixelHeight(fontInfo, rasterSize);
stbtt_GetFontVMetrics(fontInfo, &ascent, &descent, &lineGap);
Ascent  =  ascent  * pixelScale;   // 正
Descent =  descent * pixelScale;   // 负
LineGap =  lineGap * pixelScale;
LineHeight => Ascent - Descent + LineGap;
```

`ScaleForPixelHeight` 的语义是"大写字母高度 ≈ rasterSize 像素"，与 CSS `font-size` 接近。

### 3.3 单字形流程

```csharp
int glyphIndex = stbtt_FindGlyphIndex(fontInfo, c);
if (glyphIndex == 0 && c != '?') glyphIndex = missingGlyphIndex;   // 缺字回退 '?'

stbtt_GetGlyphHMetrics(fontInfo, glyphIndex, &advance, &lsb);
glyph.Advance = advance * pixelScale;                              // ← 浮点，典型 8.53 这种值

stbtt_GetGlyphBitmapBox(fontInfo, glyphIndex, pixelScale, pixelScale, &x0,&y0,&x1,&y1);
int w = x1 - x0, h = y1 - y0;                                      // w/h 为整数
if (w <= 0 || h <= 0) return glyph;                                // 空格只贡献 Advance

TryAlloc(w + GlyphPadding*2, h + GlyphPadding*2, out px, out py);  // GlyphPadding = 2
stbtt_MakeGlyphBitmap(fontInfo, dst, w, h, AtlasSize, pixelScale, pixelScale, glyphIndex);

glyph.BearingX = x0;
glyph.BearingY = -y0;      // y0 向上为负 → 统一成"基线向上为正"
```

要点：
- `stbtt_MakeGlyphBitmap` 输出 **8bit 灰度抗锯齿**，边缘过渡完全由这张位图提供，着色器不做任何额外平滑。
- `Advance` 是浮点且**不做取整**——这是后续字距与清晰度问题的源头（见 7.2）。
- 缺字回退到 `?`，不崩溃。

### 3.4 图集

| 项 | 值 | 说明 |
|---|---|---|
| 尺寸 | 1024×1024，单页 | 满页打印警告并跳过该字形（不崩溃） |
| 格式 | `R8` / `Red` / `UnsignedByte` | 着色器采样 `.r` 当 alpha |
| 装箱 | 行式：行满换行，行高取本行最大 | `TryAlloc` |
| padding | 2px，且 padding 区域保持 0 | 防线性采样串色 |
| 过滤 | 引擎创建时为 `Linear`/`Linear` + `ClampToEdge` | 演示层可按需改 `Nearest`，见 7.3 |
| 更新 | 每字形一次 `glTexSubImage2D` 局部上传 | 不重建整张纹理 |

### 3.5 上传子区域的两个必设状态（踩过的坑）

```csharp
GL.PixelStore(PixelStoreParameter.UnpackRowLength, AtlasSize);  // 源缓冲行跨度 = 图集宽度
GL.PixelStore(PixelStoreParameter.UnpackAlignment, 1);           // 字形行字节数常非 4 的倍数
GL.TexSubImage2D(..., x, y, w, h, PixelFormat.Red, PixelType.UnsignedByte, p);
// 上传后恢复 UnpackRowLength = 0、UnpackAlignment = 4
```

`glTexSubImage2D` 没有行跨度参数，驱动默认源数据"每行紧密排列、行宽 = 上传宽度 w"。源缓冲是 1024 宽图集里的子矩形，不设 `UnpackRowLength` 就会整体错位，字形只剩稀疏横条。**只设 `UnpackAlignment=1` 不够。**

---

## 4. 排版与网格生成

### 4.1 坐标约定

| 空间 | 原点 | 方向 | 用途 |
|---|---|---|---|
| 像素空间 | 渲染目标左上角 | x 右、y **下** | 排版计算 |
| NDC | 屏幕中心 | y **上** | 顶点输出 |
| 屏幕中心坐标系 | 屏幕中心 | y 上 | UI 面板（`GE_UIRect`） |

像素 → NDC（CPU 侧完成，顶点与相机解耦）：

```csharp
ndcX =  x / targetWidth  * 2f - 1f;
ndcY =  1f - y / targetHeight * 2f;
```

`targetWidth/Height` 必须是**渲染目标像素**（Framebufer 像素），不是窗口客户区尺寸。

### 4.2 锚点解析

```csharp
// GE_UIAnchorUtil.ResolveTopLeft(anchor, offset, w, h)
Vector2 p = GetAnchorPoint(anchor, w, h);              // 屏幕中心坐标系
return new Vector2(w * 0.5f + p.X, h * 0.5f - p.Y) + offset;
```

注意 `Center` / `MiddleLeft` / `MiddleRight` 三个锚点会引入 `h * 0.5f`：**窗口高度为奇数时结果带 `.5`**，直接导致半像素偏移（见 7.2）。

### 4.3 字形摆放

```
scale      = FontSize / Font.RasterizedSize
lineHeight = Font.LineHeight * scale + LineSpacing
baseline   = origin.Y + Font.Ascent * scale
penX       = origin.X

每字形：
  left   = penX + BearingX * scale
  top    = baseline - BearingY * scale
  right  = left + W * scale
  bottom = top  + H * scale
  UV     = (X, Y, X+W, Y+H) / AtlasSize      // 图集从上到下，v 小 = 字形顶部
  penX  += Advance * scale + CharacterSpacing
```

### 4.4 顶点格式与缓冲

| location | 属性 | 类型 |
|---|---|---|
| 0 | `aPos` | vec2（已是 NDC） |
| 1 | `aUV` | vec2 |
| 2 | `aColor` | vec4 |

stride = 8 floats = 32 bytes。每字形 4 顶点 + 6 索引；空格等无位图字形只推进 `penX`。

网格重建由**脏标记快照**驱动：文本、锚点、字号、颜色、位置、行距、字距、目标尺寸任一变化才重建；稳定帧只做一次 `DrawElements`。VAO/VBO/EBO 在首次绘制时创建后常驻复用。

---

## 5. 着色器

`Assets/Shader/UI/UIText.vert`（文件内**不能**写 `#version`，`GE_Shader` 会自动插入）：

```glsl
in vec2 aPos; in vec2 aUV; in vec4 aColor;
out vec2 vUV; out vec4 vColor;
void main() { vUV = aUV; vColor = aColor; gl_Position = vec4(aPos, 0.0, 1.0); }
```

`Assets/Shader/UI/UIText.frag`：

```glsl
uniform sampler2D uTexture0;
void main() {
    float alpha = texture(uTexture0, vUV).r;     // R8 图集，.r 即覆盖率
    FragColor = vec4(vColor.rgb, vColor.a * alpha);
}
```

要点：图集是单通道，采样 `.r`（`R8` 的 `.a` 恒为 1，读 `.a` 会得到全不透明）；抗锯齿完全来自 8bit 灰度值，**片元着色器不做 smoothstep 之类的二次平滑**。

---

## 6. 管线集成（`GE_UIRenderPipline`）

### 6.1 绘制流程

```
Execute()
  Camera.SetViewportSize / orthographicSize / UpdateProjectionMatrix
  EnsureCameraTarget(width, height, enableDepth: false)      // Rgba8，尺寸与屏幕一致
  BindFramebuffer(CameraTargetColorRT.FBO) + Viewport
  ClearColor(0,0,0,0) + Clear(Color)                          // UI 层从全透明开始
  Disable(DepthTest) / Enable(Blend)
  DrawUIObjects()        // Layer == UI 的 GameObject，用 UISolid + uColor
  Texts      → text.Draw(width, height)                        // 引擎 GE_TextRenderer
  CrispTexts → text.Draw(width, height)                        // 演示层像素对齐渲染器
  Disable(Blend) + GraphicTool.ClearAllBinding()

Present()                // IgnorePresentLimit = true
  BindFramebuffer(0) + Viewport(ScreenWidth, ScreenHeight)
  Disable(DepthTest) / Enable(Blend)
  DrawFullscreenQuad(CameraTargetColorRT)                      // BlitTexture 原样输出
```

### 6.2 为什么不会糊在"上屏"这一步

- `GE_CameraRenderPipline.Width/Height` 默认等于 `GE_Camera.ScreenWidth/Height`（Framebufer 像素），RT 与屏幕 **1:1**。
- 全屏 quad 覆盖整个视口，每个片元中心正好落在纹素中心 → 线性采样权重为 1，等价于最近邻，**不产生重采样模糊**。
- 文字画进 RT 后绕开主相机的颜色调整 Pass，不存在后处理缩放。

### 6.3 混合链路（清晰度的隐藏杀手）

早期实现两段都用 `BlendFunc(SrcAlpha, OneMinusSrcAlpha)`，而 RT 是从 `(0,0,0,0)` 清起的：

```
RT 阶段：  rgb   = c·a + 0·(1-a) = c·a
           alpha = a·a + 0·(1-a) = a²          ← alpha 被平方
上屏阶段： out   = RT.rgb · RT.a + dst·(1-RT.a)
                = c·a³ + dst·(1-a²)             ← 覆盖率变成 a³ 量级
```

抗锯齿边缘被压暗，笔画变细、整体发灰。修复方式是让 RT 存**预乘 alpha**：

```csharp
// Execute()：RGB 预乘、alpha 正确累加
GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha,
                     BlendingFactorSrc.One,      BlendingFactorDest.OneMinusSrcAlpha);

// Present()：预乘混合上屏
GL.BlendFunc(BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);
```

验证：`out = c·a + dst·(1-a)`，与标准 alpha 混合一致；UI 面板（`UISolid.frag` 输出 `vec4(uColor)`）在同一套状态下同样正确。

---

## 7. 清晰度控制全过程

### 7.1 清晰度的判定标准

文字清晰 = **1 个图集纹素恰好覆盖 1 个屏幕像素**，且屏幕像素中心与纹素中心重合。破坏这个等式的因素只有四类：

1. 四边形边界不在整数像素上（亚像素定位）
2. 采样方式在已对齐时仍做插值（过滤方式）
3. 边缘覆盖率被混合链路改写（alpha 处理）
4. 栅格化字号 ≠ 显示字号（非 1:1 缩放）

### 7.2 根因一：亚像素定位

来源：

- `Advance = advance * pixelScale` 是浮点，`penX` 逐字累加 → **除第一个字形外，每个字形的 `left` 都是小数**
- `MiddleLeft` / `Center` 等锚点引入 `screenHeight * 0.5f`，奇数高度时 origin 带 `.5`
- 引擎 `GE_TextRenderer` 全程浮点，不做取整

后果：采样点偏离纹素中心 → 双线性插值把整段文字糊一遍，同时字距忽宽忽窄。

修法（`GE_CrispTextRenderer`）：原点、基线、笔位、四边形四条边、步进全部取整。

```csharp
int originX = (int)MathF.Round(resolved.X);
int originY = (int)MathF.Round(resolved.Y);
int baseline = originY + (int)MathF.Round(Font.Ascent * scale);
...
int left   = penX + (int)MathF.Round(glyph.BearingX * scale);
int top    = baseline - (int)MathF.Round(glyph.BearingY * scale);
int width  = Math.Max(1, (int)MathF.Round(glyph.W * scale));
int height = Math.Max(1, (int)MathF.Round(glyph.H * scale));
penX += (int)MathF.Round(glyph.Advance * scale + CharacterSpacing);   // 逐字取整，防止漂移累积
```

取整后 `right = left + width` 仍落在整数像素上，UV 保持图集原始矩形归一化值不变。

### 7.3 根因二：过滤方式

引擎建图集时用 `Linear`/`Linear`。整数对齐后采样点落在纹素中心，Linear 与 Nearest 等价；但只要有 0.5 像素偏差，Linear 立刻把字糊掉，Nearest 至少保持锐利。另外 UV 用的是精确 texel 边界（`X / AtlasSize`），未做半纹素内缩，Linear 下边缘片元会与 padding 的 0 值混合 → 笔画边缘发虚。

修法：按是否 1:1 动态选择过滤（纹理参数是纹理对象自身状态，绑定后设置即可持续生效）：

```csharp
bool pixelAligned = FontSize == Font.RasterizedSize;
GL.BindTexture(TextureTarget.Texture2D, Font.AtlasTextureId);
GL.TexParameter(..., TextureMinFilter, (int)(pixelAligned ? TextureMinFilter.Nearest : TextureMinFilter.Linear));
GL.TexParameter(..., TextureMagFilter, (int)(pixelAligned ? TextureMagFilter.Nearest : TextureMagFilter.Linear));
```

注意：过滤参数写在纹理对象上，同一个 `GE_FontAsset` 实例若同时被引擎 `GE_TextRenderer` 使用会共享这组参数（1:1 场景无副作用，缩放场景需自行保证字号一致）。

### 7.4 根因三：两次非预乘混合

见 6.3。这是"看起来糊但查不出采样问题"的那一类，表现为边缘发灰、笔画变细。

### 7.5 根因四：栅格化字号 ≠ 显示字号

`scale = FontSize / RasterizedSize`。`scale != 1` 即双线性缩放。实际踩到的例子：显示字号 25 配 `Load(path, 0, 16)`，`scale = 1.5625`。

修法：**按显示字号栅格化**，`Load(path, fontIndex, fontSize)`，缓存键已含字号，天然支持多字号并存。

### 7.6 修复落地位置

引擎层 `Libs/GomEngine` 未做任何改动，全部落在演示层：

| 文件 | 改动 |
|---|---|
| `Program/GE_CrispTextRenderer.cs` | 新增：整数对齐排版 + 按 1:1 切换 Nearest/Linear |
| `Program/GE_UIRenderPipline.cs` | 新增 `CrispTexts` 列表；`Execute()` 改 `BlendFuncSeparate`；`Present()` 改预乘混合 |
| `Program/GE_SimpleMeshRendProgram.cs` | 两段文字改用 `GE_CrispTextRenderer`；字号与栅格化字号对齐（16/25 → 25/25） |

引擎 `GE_TextRenderer` 与 `Texts` 列表保留原样，可随时对照两种效果。

### 7.7 取舍说明

| 方案 | 清晰度 | 代价 |
|---|---|---|
| 整数对齐 + Nearest（当前） | 最锐利 | 缩放/滚动时字形按整像素跳变，动画会有 1px 阶梯 |
| 子像素定位 + Linear | 略软 | 滚动平滑，适合连续移动的文本 |
| subpixel 栅格化（`stbtt_MakeGlyphBitmapSubpixel`） | 兼顾 | 需要 3 份水平偏移的图集或动态重栅格化，成本高 |
| SDF / MSDF | 任意缩放锐利 | 需离线工具链，边缘需 `smoothstep` 重建，小字号易糊 |

结论：**静态 UI 文本用整数对齐 + Nearest；需要连续位移的文本再单独走子像素路径。**

---

## 8. 诊断方法论

渲染结果不符预期时，按"有无 → 错位 → 变形 → 清晰度"顺序二分：

1. **有无**：`glReadPixels` 按区域统计非透明像素数，远低于预期说明整条链路断了（常见于图集上传错位、混合状态未开）。
2. **错位**：把目标区域读回并打印 ASCII art（按 alpha 映射字符），若"每字形只剩一两条横线"基本就是 `UnpackRowLength` 缺失。
3. **变形**：确认图集行序、UV、NDC 三处 Y 方向约定是否一致（图集从上到下 → `v = Y/size` → NDC 用 `1 - y/h*2`）。
4. **清晰度**：把文字区域放大截图逐像素看——若笔画内部有过渡色（既非纯色也非背景）且边界不在整像素上，就是亚像素定位 + 线性插值；若边缘整体偏暗偏细，查混合链路。

自检清单：

- [ ] `FontSize == Font.RasterizedSize`（`scale == 1`）
- [ ] 四边形四条边都是整数像素（打印一次 `left/top/width/height` 验证）
- [ ] 图集过滤为 `Nearest`（1:1 场景）
- [ ] RT 尺寸 == 屏幕尺寸，且 `Present()` 用预乘混合
- [ ] 目标尺寸用 Framebufer 像素而非客户区尺寸

---

## 9. 已知限制与后续增强

| 限制 | 说明 | 方向 |
|---|---|---|
| 单页图集 1024² | 字号大 + 字符多时溢出，打印警告并跳过 | 多页图集，按页分批 draw |
| 无 hinting | stbtt 默认不做 hinting，16px 以下小字偏糊 | subpixel 栅格化或改用带 hinting 的栅格器 |
| 无 kerning | 只用 `Advance`，未读 kern 表 | `stbtt_GetKerning` + 排版期累加 |
| 无断行 | 只处理 `\n` | 见 `text-rendering-plan-skill.md` §7.1 |
| 无 mipmap | 缩小显示时会闪烁 | 缩放场景生成 mipmap 并用 `LinearMipmapLinear` |
| 高 DPI | 系统缩放下窗口坐标 ≠ Framebufer 像素 | 字号与坐标统一用 Framebufer 像素，或按 `FramebufferSize / ClientSize` 放大字号后重新栅格化 |
| 混合状态 | 引擎 `Texts` 走同一条预乘路径 | 若将来把文字直接画到屏幕，需自带预乘混合 |

---

## 10. 相关文件索引

| 文件 | 职责 |
|---|---|
| `Libs/GomEngine/UI/GE_FontAsset.cs` | 字体加载、字形栅格化、图集与局部上传 |
| `Libs/GomEngine/UI/GE_TextRenderer.cs` | 引擎文字渲染器（浮点排版，未改） |
| `Libs/GomEngine/UI/GE_UIAnchor.cs` | 锚点枚举与两套坐标换算 |
| `Libs/GomEngine/UI/GE_UIRect.cs` | 面板锚点定位组件 |
| `Program/GE_CrispTextRenderer.cs` | 像素对齐文字渲染器（清晰度修复） |
| `Program/GE_UIRenderPipline.cs` | UI 相机管线：绘制文字 + 预乘混合上屏 |
| `Program/GE_SimpleMeshRendProgram.cs` | 演示：字体查找、两段调试文字 |
| `Assets/Shader/UI/UIText.vert` / `.frag` | 文字着色器 |
| `Assets/Shader/UI/UISolid.vert` / `.frag` | UI 纯色面板着色器 |
| `Assets/Shader/BlitTexture/BlitTexture.frag` | 上屏用的原样输出 |
