# 50-07 · Logo设计技术规范 [现行 | 工具书 | v1.7 | 2026-11-21]

> 版本：v1.0 | 更新：2026-11-20 | 适用项目：SanGuoYanYi_WanXiangShu (三国演义·万象书)
> 三大方案并行交付：A-无尽卷轴 / B-分形八卦 / C-墨海涟漪
> 核心约束：**周目数无上限（∞）、世界规则程序化生成、支持玩家自定义/联机共创**

---

## 通用技术基线

| 项目 | 规范 |
|------|------|
| **投影** | 2.5D 等轴 2:1（X:-26.565° Y:26.565° Z:90°） |
| **基础单元** | 128×128 px 菱形格（菱形包围盒 128×64） |
| **色彩空间** | sRGB 导出，Linear 工作流 |
| **透明背景** | 必须，Alpha 通道干净 |
| **命名** | snake_case，小写：`logo_a_scroll_4k.png` |
| **交付格式** | 4K PNG (3840×2160) + PSD 分层 + SVG（方案B）+ WebM 4K60 循环动效 |
| **周目数上限** | 理论无上限，UI 支持至 **10^72 (不可思议)**，内部用 128-bit 整数 |

---

# 方案 A：无尽卷轴——页码系统设计规范

## A-1 页码显示系统

### A-1.1 页码格式定义
```typescript
// 页码显示状态机
type PageNumberFormat =
  | { type: 'arabic'; value: bigint }                    // 1 ~ 9999
  | { type: 'chinese'; value: bigint }                   // 一 ~ 九九九九
  | { type: 'chinese_large'; value: bigint }             // 万/亿/兆/京/垓/秭/穰/沟/涧/正/载/极/恒河沙/阿僧祇/那由他/不可思议/无量大数/大数
  | { type: 'scientific'; value: bigint; precision: 3 }  // 1.23e+15
  | { type: 'infinite'; symbol: '∞' }                    // 无限
  | { type: 'custom'; author: string; title: string }    // 玩家自定义页
  | { type: 'coop'; authors: string[]; title: string };  // 联机合著页
```

### A-1.2 中文大数单位映射表（按《数书》/现代标准）
| 阶数 | 单位 | 数值 | 显示示例 |
|------|------|------|----------|
| 10^4 | 万 | 10,000 | 第 12 万 周目 |
| 10^8 | 亿 | 100,000,000 | 第 3 亿 周目 |
| 10^12 | 兆 | 10^12 | 第 5 兆 周目 |
| 10^16 | 京 | 10^16 | 第 2 京 周目 |
| 10^20 | 垓 | 10^20 | 第 1 垓 周目 |
| 10^24 | 秭 | 10^24 | 第 7 秭 周目 |
| 10^28 | 穰 | 10^28 | 第 3 穰 周目 |
| 10^32 | 沟 | 10^32 | 第 9 沟 周目 |
| 10^36 | 涧 | 10^36 | 第 4 涧 周目 |
| 10^40 | 正 | 10^40 | 第 1 正 周目 |
| 10^44 | 载 | 10^44 | 第 6 载 周目 |
| 10^48 | 极 | 10^48 | 第 2 极 周目 |
| 10^52 | 恒河沙 | 10^52 | 第 5 恒河沙 周目 |
| 10^56 | 阿僧祇 | 10^56 | 第 3 阿僧祇 周目 |
| 10^60 | 那由他 | 10^60 | 第 1 那由他 周目 |
| 10^64 | 不可思议 | 10^64 | 第 7 不可思议 周目 |
| 10^68 | 无量大数 | 10^68 | 第 4 无量大数 周目 |
| 10^72 | 大数 | 10^72 | 第 9 大数 周目 |
| >10^72 | 无量/大数 | ∞ | **第 ∞ 周目** |

### A-1.3 页码切换阈值
| 当前值范围 | 显示格式 | 过渡动效 |
|------------|----------|----------|
| 1 ~ 9,999 | 阿拉伯数字 | 无 |
| 10,000 ~ 99,999,999 | 中文数字 + 万/亿 | 数字滚动 → 汉字展开 |
| 10^8 ~ 10^72 | 中文大数单位 | 单位标签飞入 |
| ≥ 10^72 | **第 ∞ 周目** | 金光绽放，数字消散为光点 |

### A-1.4 特殊页类型 UI 规范
```css
/* 玩家自定义页 */
.page-custom {
  border-left: 2px solid #FFD700;
  background: linear-gradient(90deg, transparent, rgba(255,215,0,0.05));
}
.page-custom::before { content: "✍ " attr(data-author); color: #B8860B; }

/* 联机合著页 */
.page-coop {
  border-left: 2px solid #00FFFF;
  background: linear-gradient(90deg, transparent, rgba(0,255,255,0.05));
}
.page-coop::before { content: "🤝 " attr(data-authors); color: #00BFFF; }

/* 官方隐藏页 */
.page-hidden {
  opacity: 0.6;
  filter: grayscale(0.3);
}
.page-hidden::after { content: " 🔒"; }
```

---

## A-2 翻页动效规范

| 阶段 | 时长 | 关键帧 | 音效 |
|------|------|--------|------|
| 1. 手指触碰页边 | 0.15s | 页边微翘 5° | 纸张摩擦 `page_touch.foley` |
| 2. 翻页发力 | 0.35s | 页面 0°→180°，透视变形 | 纸张翻动 `page_flip.foley` |
| 3. 墨迹重组 | 0.50s | 旧墨迹消散→新规则生成 | 墨迹流动 `ink_flow.synth` |
| 4. 新世界剪影显现 | 0.60s | 8-16 个微缩世界淡入 | 世界生成 `world_spawn.chime` |
| 5. 页码递增 | 0.30s | 数字滚动/单位切换 | 计数器 `counter_tick.ui` |
| 6. 稳定态呼吸 | 3.00s 循环 | 页边微光 1.0→1.1→1.0 | 环境音 `ambient_paper.amb` |

**总时长**：1.9s（可跳过）→ 3s 呼吸循环

---

## A-3 程序化生成暗示：墨迹→规则可视化

### A-3.1 墨迹重组 Shader 逻辑
```glsl
// 片段着色器：墨迹 → 规则树
uniform float u_progress;        // 0~1 翻页进度
uniform sampler2D u_inkNoise;    // 墨迹噪声图
uniform sampler2D u_ruleGlyphs;  // 规则符文字符集

void main() {
  // 1. 噪声采样决定墨迹密度
  float ink = texture(u_inkNoise, v_uv * 10.0).r;
  
  // 2. 进度控制墨迹消散与新符文生成
  float dissolve = smoothstep(0.0, 0.4, u_progress);
  float generate = smoothstep(0.4, 0.9, u_progress);
  
  // 3. 旧墨迹消散
  vec3 oldInk = vec3(0.05, 0.05, 0.08) * (1.0 - dissolve) * ink;
  
  // 4. 新规则符文生成（伪代码/八卦/二进制/道文）
  vec2 glyphUV = fract(v_uv * 32.0 + u_progress * 100.0);
  float glyph = texture(u_ruleGlyphs, glyphUV).r;
  vec3 newRule = vec3(0.12, 0.15, 0.20) * generate * glyph;
  
  // 5. 世界剪影叠加（极低透明度）
  vec3 worldSilhouette = sampleWorldSilhouettes(v_uv, u_progress) * 0.03;
  
  gl_FragColor = vec4(oldInk + newRule + worldSilhouette, 1.0);
}
```

### A-3.2 规则符文字符集规范
| 类别 | 字符数 | Unicode 范围 | 用途 |
|------|--------|--------------|------|
| 伪代码关键字 | 48 | 私有区 U+E000~U+E02F | `if/else/while/for/func/return` |
| 八卦符号 | 8 | U+2630~U+2637 | ☰☱☲☳☴☵☶☷ |
| 二进制/十六进制 | 22 | U+0030~U+0039 U+0041~U+0046 | `01AB CD3F` |
| 道教符咒 | 64 | 私有区 U+E100~U+E13F | 灵文/篆文风格 |
| 数学运算符 | 16 | U+2200~U+22FF | `∑∏∫∂∇∈∉⊂⊃` |

---

## A-4 特殊页模板（PSD 分层命名规范）

```
logo_a_scroll_4k.psd
├── BG_Paper_Texture          # 宣纸纹理（智能对象）
├── SCROLL_LeftAxis           # 左轴（智能对象）
│   ├── Axis_Core             # 轴心金属
│   ├── Text_三国演义          # 篆书智能对象
│   └── Glow_Breath           # 呼吸发光组
├── SCROLL_RightAxis          # 右轴（同上）
│   └── Text_万象书            # 草书智能对象
├── PAGES_Group               # 页组
│   ├── Page_Current          # 当前页
│   │   ├── Paper_Base        # 纸张基础
│   │   ├── Ink_Layer         # 墨迹层（智能滤镜）
│   │   ├── RuleGlyphs        # 规则符文（智能对象）
│   │   ├── WorldSilhouettes  # 世界剪影组（16层）
│   │   └── PageNumber        # 页码文本（文本图层）
│   ├── Page_Next_Preview     # 下一页预览（半透明）
│   └── Page_Previous_Shadow  # 上一页阴影
├── HAND_Finger               # 手指（可选，动效参考层）
├── LIGHT_Rim                 # 边缘金光
├── LIGHT_PageGlow            # 翻页微光
├── FX_InkParticles           # 墨迹粒子（After Effects 合成用）
└── GUIDES_Ruler              # 参考线（2.5D 等轴网格）
```

---

# 方案 B：分形八卦——SVG 矢量生成算法

## B-1 核心数据结构

```typescript
// 八卦定义
interface Trigram {
  name: '乾'|'坤'|'震'|'巽'|'坎'|'离'|'艮'|'兑';
  symbol: '☰'|'☱'|'☲'|'☳'|'☴'|'☵'|'☶'|'☷';
  binary: string;           // '111'|'110'|...
  element: '天'|'地'|'雷'|'风'|'水'|'火'|'山'|'泽';
  worldArchetype: WorldType; // 映射的世界原型
  color: string;            // 主色 #RRGGBB
  glowColor: string;        // 发光色
  iconPath: string;         // 微缩世界图标 SVG 路径
}

// 世界类型枚举（基础 8 + 融合无限）
type WorldType = 
  | 'history' | 'ghost' | 'xian' | 'mechanic' 
  | 'wuxia' | 'yaomo' | 'scifi' | 'mirror'
  | `fusion_${WorldType}_${WorldType}`  // 二阶融合
  | `fusion3_${WorldType}_${WorldType}_${WorldType}` // 三阶
  | 'custom' | 'coop' | 'unknown';

// 分形节点
interface FractalNode {
  trigram: Trigram;           // 本层卦位
  depth: number;              // 当前递归深度 (0 = 最外层)
  maxDepth: number;           // 最大渲染深度 (运行时动态)
  transform: Matrix2D;        // 2.5D 等轴变换矩阵
  children: FractalNode[];    // 8 个子卦位 (深度 < maxDepth)
  worldState: WorldState;     // 当前世界规则摘要
  playthrough: bigint;        // 周目编号
  isCustom: boolean;          // 玩家自定义
  isCoop: boolean;            // 联机共创
}
```

## B-2 2.5D 等轴变换矩阵

```typescript
// 等轴投影：菱形包围盒 128×64 → 等轴菱形
function getIsometricMatrix(centerX: number, centerY: number, scale: number): Matrix2D {
  const isoAngle = Math.PI / 6; // 30° = 26.565° 近似
  return {
    a: Math.cos(isoAngle) * scale,  // 0.866 * scale
    b: -Math.sin(isoAngle) * scale, // -0.5 * scale
    c: Math.cos(isoAngle) * scale,  // 0.866 * scale
    d: Math.sin(isoAngle) * scale,  // 0.5 * scale
    e: centerX,
    f: centerY
  };
}

// 八卦位置（单位菱形半径 = 1）
const TRIGRAM_POSITIONS: [number, number][] = [
  [0, -1.5],    // 乾 天 - 上
  [1.3, -0.75], // 兑 泽 - 右上
  [1.3, 0.75],  // 离 火 - 右下
  [0, 1.5],     // 震 雷 - 下
  [-1.3, 0.75], // 巽 风 - 左下
  [-1.3, -0.75],// 坎 水 - 左上
  [0, 0],       // 中央 - 万象书
  [0, -0.75]    // 艮 山 - 内层预留
];
```

## B-3 无限递归渲染算法（TypeScript 伪代码）

```typescript
class FractalBaguaRenderer {
  private svg: SVGSVGElement;
  private maxRenderDepth: number = 4; // 运行时可调，性能允许可增
  private currentPlaythrough: bigint = 1n;
  private zoomCenter: Trigram | null = null; // 当前缩放焦点
  
  // 生成完整分形树（惰性：只生成可见层级）
  generateFractal(rootTrigram: Trigram, depth: number = 0): FractalNode {
    const node: FractalNode = {
      trigram: rootTrigram,
      depth,
      maxDepth: this.maxRenderDepth,
      transform: this.computeTransform(rootTrigram, depth),
      children: [],
      worldState: this.generateWorldState(rootTrigram, depth),
      playthrough: this.computePlaythrough(depth),
      isCustom: false,
      isCoop: false
    };
    
    if (depth < this.maxRenderDepth) {
      // 生成 8 个子卦位（排除自身避免无限同构）
      const childTrigrams = this.getChildTrigrams(rootTrigram);
      node.children = childTrigrams.map(t => this.generateFractal(t, depth + 1));
    }
    return node;
  }
  
  // 渲染到 SVG
  renderToSVG(node: FractalNode, parentGroup: SVGGElement): void {
    const group = document.createElementNS('http://www.w3.org/2000/svg', 'g');
    group.setAttribute('transform', matrixToSVGTransform(node.transform));
    group.setAttribute('data-depth', node.depth.toString());
    group.setAttribute('data-trigram', node.trigram.name);
    group.setAttribute('data-playthrough', node.playthrough.toString());
    
    if (node.isCustom) group.classList.add('custom-world');
    if (node.isCoop) group.classList.add('coop-world');
    
    // 绘制菱形卦位
    const diamond = this.drawDiamond(node.trigram, node.depth);
    group.appendChild(diamond);
    
    // 绘制世界图标
    const icon = this.drawWorldIcon(node.trigram.worldArchetype, node.depth);
    group.appendChild(icon);
    
    // 绘制周目数（仅深度 0 和聚焦节点）
    if (node.depth === 0 || node.trigram === this.zoomCenter) {
      const playthroughText = this.drawPlaythroughNumber(node.playthrough);
      group.appendChild(playthroughText);
    }
    
    // 绘制世界规则摘要（悬停显示）
    const tooltip = this.drawWorldRules(node.worldState);
    group.appendChild(tooltip);
    
    // 递归渲染子节点
    if (node.depth < node.maxDepth) {
      const childrenGroup = document.createElementNS('http://www.w3.org/2000/svg', 'g');
      childrenGroup.classList.add('children-layer');
      node.children.forEach(child => this.renderToSVG(child, childrenGroup));
      group.appendChild(childrenGroup);
    }
    
    parentGroup.appendChild(group);
  }
  
  // 无限缩放动画：聚焦到指定卦位
  async zoomTo(trigram: Trigram, duration: number = 2000): Promise<void> {
    this.zoomCenter = trigram;
    // 计算目标变换矩阵
    const targetMatrix = this.computeFocusMatrix(trigram);
    // 启动 SVG SMIL 动画或 JS 插值
    await this.animateTransform(this.svg, targetMatrix, duration);
    this.maxRenderDepth = Math.min(this.maxRenderDepth + 1, 8); // 深入一层
    this.regenerate(); // 重新生成可见层级
  }
  
  // 周目数计算：每层深度 × 8^depth + 索引
  private computePlaythrough(depth: number): bigint {
    if (depth === 0) return this.currentPlaythrough;
    // 简化：每层周目数指数增长
    return this.currentPlaythrough * (8n ** BigInt(depth));
  }
}
```

## B-3 SVG 输出规范

```xml
<?xml version="1.0" encoding="UTF-8"?>
<svg xmlns="http://www.w3.org/2000/svg" 
     viewBox="-256 -256 512 512" 
     width="1024" height="1024"
     preserveAspectRatio="xMidYMid meet">
  <!-- 定义渐变与滤镜 -->
  <defs>
    <linearGradient id="grad-copper" x1="0%" y1="0%" x2="100%" y2="100%">
      <stop offset="0%" stop-color="#B8860B"/>
      <stop offset="50%" stop-color="#DAA520"/>
      <stop offset="100%" stop-color="#8B7500"/>
    </linearGradient>
    <filter id="glow-world" x="-50%" y="-50%" width="200%" height="200%">
      <feGaussianBlur stdDeviation="4" result="blur"/>
      <feMerge>
        <feMergeNode in="blur"/>
        <feMergeNode in="SourceGraphic"/>
      </feMerge>
    </filter>
    <!-- 八卦位颜色定义 -->
    <style><![CDATA[
      .trigram-qian { fill: url(#grad-qian); filter: url(#glow-world); }
      .trigram-kun { fill: url(#grad-kun); filter: url(#glow-world); }
      /* ... 8 个卦位 */
      .world-icon { opacity: 0.9; }
      .playthrough-number { font-family: 'SevenSegment', monospace; fill: #FFD700; }
      .custom-world .trigram-path { stroke: #FFD700; stroke-width: 2; }
      .coop-world .trigram-path { stroke: #00FFFF; stroke-width: 2; stroke-dasharray: 4 2; }
      .children-layer { opacity: 0.7; transform-origin: center; }
    ]]></style>
  </defs>
  
  <!-- 最外层八边形边框 -->
  <g id="outer-frame" class="outer-frame">
    <path class="frame-path" d="M0,-256 L148,-148 L256,0 L148,148 L0,256 L-148,148 L-256,0 L-148,-148 Z" 
          fill="none" stroke="url(#grad-copper)" stroke-width="3"/>
    <!-- 八卦位文字 -->
    <text class="trigram-label" x="0" y="-270" text-anchor="middle" font-family="LiShu" font-size="18" fill="#B8860B">三国演义</text>
  </g>
  
  <!-- 分形树根节点 -->
  <g id="fractal-root" transform="translate(0,0) scale(1)">
    <!-- 由 JS 动态注入 -->
  </g>
  
  <!-- 中央万象书 -->
  <g id="central-book" transform="translate(0,0)">
    <rect class="book-body" x="-32" y="-48" width="64" height="96" rx="4" fill="#1A1A2E" stroke="#B8860B"/>
    <text class="book-title" x="0" y="4" text-anchor="middle" font-family="ZhuanShu" font-size="14" fill="#FFD700">万象书</text>
    <text class="playthrough-display" x="0" y="28" text-anchor="middle" font-family="SevenSegment" font-size="10" fill="#FFD700">第 1 周目</text>
  </g>
</svg>
```

## B-4 交互与动效规范

| 交互 | 触发 | 动效 | 时长 |
|------|------|------|------|
| 鼠标悬停卦位 | `mouseenter` | 发光放大 1.1×、显示规则 tooltip | 200ms |
| 点击卦位聚焦 | `click` | 相机平滑缩放至该节点、深度+1、周目数更新 | 1500ms (easeOutCubic) |
| 滚轮缩放 | `wheel` | 指数缩放、动态增减 `maxRenderDepth` | 300ms |
| 拖拽旋转 | `mousedrag` | 2.5D 视角绕中心旋转 ±15° | 实时 |
| 周目递增 | 自动/手动 | 中央书脊数字滚动、金光扩散 | 800ms |
| 玩家自定义世界 | 右键菜单 | 卦位边框变金、显示“✍ 由 [玩家名] 书写” | 300ms |
| 联机共创 | 邀请接受 | 卦位边框变青、显示“🤝 合著者：A、B” | 300ms |

---

## B-5 性能优化策略

| 策略 | 实现 |
|------|------|
| **视锥剔除** | 只渲染视口内 + 1 层缓冲的节点 |
| **层级细节 (LOD)** | depth > 3 只绘制菱形轮廓，不绘图标/文字 |
| **实例化渲染** | 同层 8 个卦位使用 `<use>` 引用同一 Symbol |
| **脏标记更新** | 只重绘变化的分支（周目递增/聚焦切换） |
| **Web Workers** | 分形树生成/世界状态计算放入 Worker |
| **GPU 加速** | 发光/模糊用 CSS Filter / SVG Filter，避免 JS 计算 |

---

# 方案 C：墨海涟漪——Shader 规范

## C-1 核心 Shader 设计

### C-1.1 顶点着色器
```glsl
// ink_ripple.vert
#version 300 es
precision highp float;

in vec2 a_position;      // 屏幕空间四角顶点
in vec2 a_uv;            // UV [0,1]

out vec2 v_uv;
out vec2 v_worldPos;     // 世界坐标（用于等轴菱形变换）

uniform mat3 u_projection;     // 2.5D 等轴投影矩阵
uniform float u_time;          // 全局时间
uniform float u_playthrough;   // 当前周目 (float 近似)

void main() {
  v_uv = a_uv;
  
  // 等轴菱形坐标变换
  // 屏幕 UV → 等轴菱形 UV
  vec2 isoUV = vec2(
    a_uv.x - a_uv.y,           // X: 东西向
    (a_uv.x + a_uv.y - 1.0) * 0.5  // Y: 南北向（压缩 0.5）
  );
  
  // 应用投影矩阵
  vec3 projPos = u_projection * vec3(isoUV, 1.0);
  gl_Position = vec4(projPos.xy, 0.0, 1.0);
  
  v_worldPos = isoUV * 2.0 - 1.0; // [-1,1] 世界坐标
}
```

### C-1.2 片段着色器（核心涟漪算法）
```glsl
// ink_ripple.frag
#version 300 es
precision highp float;

in vec2 v_uv;
in vec2 v_worldPos;

out vec4 fragColor;

uniform float u_time;              // 全局时间 (秒)
uniform float u_playthrough;       // 当前周目 (1.0, 2.0, ...)
uniform vec2 u_resolution;         // 分辨率
uniform sampler2D u_noiseTex;      // 噪声纹理 (Perlin/Simplex)
uniform sampler2D u_ruleGlyphs;    // 规则符文字符集
uniform sampler2D u_worldSilhouettes; // 世界剪影图集

// 涟漪参数
#define MAX_RIPPLES 32
#define BASE_FREQ 0.8
#define RIPPLE_SPEED 0.3
#define DISPERSION 0.15

// 中文大数单位阈值
const float THRESHOLDS[17] = float[17](
  1e4, 1e8, 1e12, 1e16, 1e20, 1e24, 1e28,
  1e32, 1e36, 1e40, 1e44, 1e48, 1e52,
  1e56, 1e60, 1e64, 1e68
);
const char* CHINESE_UNITS[17] = string[17](
  "万", "亿", "兆", "京", "垓", "秭", "穰",
  "沟", "涧", "正", "载", "极", "恒河沙",
  "阿僧祇", "那由他", "不可思议", "无量大数"
);

// 2D 旋转矩阵
mat2 rot2(float a) {
  float s = sin(a), c = cos(a);
  return mat2(c, -s, s, c);
}

// 等轴菱形距离场（菱形 SDF）
float sdRhombus(vec2 p, float r) {
  p = abs(p);
  return max(abs(p.x) + abs(p.y) - r, 0.0);
}

// 涟漪波函数：菱形波前
float rippleWave(float dist, float phase, float freq, float amplitude) {
  // 菱形波：距离场 + 相位 + 频率调制
  float wave = sin(dist * freq + phase) * amplitude;
  // 涟漪边缘锐化
  wave *= smoothstep(0.0, 0.1, amplitude - abs(wave));
  return wave;
}

// 墨迹噪声采样
float sampleInkNoise(vec2 uv, float time) {
  vec3 n = texture(u_noiseTex, uv * 5.0 + time * 0.02).rgb;
  return (n.r + n.g + n.b) / 3.0;
}

// 规则符文采样
float sampleRuleGlyph(vec2 uv, float time, float playthrough) {
  // 根据周目选择字符集
  float setIdx = mod(playthrough * 0.1, 4.0); // 4 套字符集轮换
  vec2 glyphUV = fract(uv * 64.0 + vec2(time * 0.5, setIdx * 16.0));
  return texture(u_ruleGlyphs, glyphUV).r;
}

// 世界剪影采样
vec3 sampleWorldSilhouette(vec2 uv, float playthrough) {
  // 根据周目选择世界剪影
  int worldIdx = int(mod(playthrough, 8.0));
  vec2 atlasUV = vec2(
    fract(uv.x * 8.0 + float(worldIdx)),
    uv.y
  );
  return texture(u_worldSilhouettes, atlasUV).rgb;
}

// 中文大数单位格式化（返回显示字符串长度估计）
string formatChineseLargeNumber(float n) {
  // 实际在 CPU 侧格式化，这里仅示意
  // 返回：单位索引 + 数值
  return "";
}

void main() {
  // 1. 基础纸张底色
  vec3 paperColor = vec3(0.98, 0.97, 0.94); // 宣纸米白
  vec3 inkBase = vec3(0.05, 0.05, 0.08);    // 墨黑基底
  
  // 2. 计算到中心的菱形距离
  float dist = sdRhombus(v_worldPos, 1.0);
  float normDist = clamp(dist / 1.5, 0.0, 1.0); // 归一化到外边缘
  
  // 3. 涟漪系统：多层叠加
  vec3 rippleColor = vec3(0.0);
  float maxRippleAlpha = 0.0;
  
  for (int i = 0; i < MAX_RIPPLES; i++) {
    float rippleIndex = float(i);
    
    // 每圈涟漪参数
    float rippleRadius = (rippleIndex + 1.0) / float(MAX_RIPPLES) * 1.5;
    float ripplePhase = u_time * RIPPLE_SPEED - rippleRadius * BASE_FREQ;
    float rippleFreq = BASE_FREQ * (1.0 + rippleIndex * DISPERSION);
    float rippleAmplitude = 0.5 / (1.0 + rippleIndex * 0.1);
    
    // 周目驱动：每圈对应一个周目范围
    float ripplePlaythrough = u_playthrough * (1.0 + rippleIndex * 0.125);
    
    // 波函数
    float wave = rippleWave(dist, ripplePhase, rippleFreq, rippleAmplitude);
    
    // 涟漪颜色：根据周目映射世界色
    int worldIdx = int(mod(ripplePlaythrough, 8.0));
    vec3 worldColor = WORLD_PALETTE[worldIdx]; // 预定义 8 世界主色
    
    // 涟漪透明度随距离衰减
    float alpha = wave * (1.0 - normDist) * (1.0 / (1.0 + rippleIndex * 0.15));
    maxRippleAlpha = max(maxRippleAlpha, alpha);
    
    rippleColor += worldColor * alpha;
  }
  
  // 4. 墨迹噪声层（静态纹理 + 缓慢流动）
  float inkNoise = sampleInkNoise(v_uv * 2.0, u_time * 0.005);
  vec3 inkTexture = inkBase * (0.8 + 0.4 * inkNoise);
  
  // 5. 规则符文层（翻页/周目切换时显现）
  float ruleGlyph = sampleRuleGlyph(v_uv, u_time, u_playthrough);
  vec3 ruleColor = vec3(0.12, 0.15, 0.20) * ruleGlyph * smoothstep(0.3, 0.7, sin(u_time * 2.0));
  
  // 6. 世界剪影（极低透明度，随涟漪显现）
  vec3 worldSilhouette = sampleWorldSilhouette(v_uv, u_playthrough) * maxRippleAlpha * 0.03;
  
  // 7. 合成
  vec3 finalColor = paperColor;
  
  // 墨迹底纹
  finalColor = mix(finalColor, inkTexture, 0.15);
  
  // 涟漪叠加（正片叠底/滤色混合）
  finalColor = finalColor * (1.0 - maxRippleAlpha) + rippleColor * maxRippleAlpha;
  
  // 规则符文（正片叠底）
  finalColor = finalColor * (1.0 - ruleColor * 0.3) + ruleColor * 0.3;
  
  // 世界剪影（叠加）
  finalColor += worldSilhouette;
  
  // 7. 边缘晕影
  float vignette = 1.0 - smoothstep(0.7, 1.0, length(v_worldPos) * 0.7);
  finalColor *= vignette;
  
  // 8. 周目计数器（右下角，CPU 侧渲染文字，此处仅预留区域）
  // 实际文字由 UI 层渲染，Shader 只画背景
  
  fragColor = vec4(finalColor, 1.0);
}

// 世界色板（8 基础世界）
const vec3 WORLD_PALETTE[8] = vec3[](
  vec3(0.18, 0.49, 0.20),  // 史实·蜀汉绿
  vec3(0.08, 0.40, 0.75),  // 鬼神·幽冥蓝
  vec3(0.93, 0.77, 0.20),  // 仙道·金仙黄
  vec3(0.55, 0.55, 0.65),  // 机关·蒸汽灰
  vec3(0.65, 0.35, 0.25),  // 武侠·江湖褐
  vec3(0.55, 0.15, 0.55),  // 妖魔·妖紫
  vec3(0.20, 0.60, 0.85),  // 异星·星际青
  vec3(0.50, 0.50, 0.55)   // 镜像·镜银
);
```

## C-2 周目计数器 UI 组件规范

### C-2.1 计数器状态机
```typescript
interface PlaythroughCounterState {
  value: bigint;           // 当前周目
  displayMode: 'arabic' | 'chinese' | 'chinese_large' | 'scientific' | 'infinite';
  isAnimating: boolean;    // 是否正在递增动画
  targetValue: bigint;     // 动画目标值
  animationProgress: number; // 0~1
  showUnitLabel: boolean;  // 是否显示单位标签（万/亿/兆...）
  unitLabel: string;       // 当前单位文本
  isCustom: boolean;       // 玩家自定义世界
  isCoop: boolean;         // 联机共创
  authors: string[];       // 合著者列表
}
```

### C-2.2 计数器动画曲线
| 阶段 | 进度 | 效果 |
|------|------|------|
| 0.00~0.15 | 数字模糊放大 1.2× | 运动模糊 |
| 0.15~0.60 | 数字滚动/单位切换 | 弹性缓出 |
| 0.60~0.85 | 金光粒子爆发 | 粒子系统 |
| 0.85~1.00 | 稳定定型 | 微呼吸 |

### C-2.3 中文大数单位自动切换逻辑
```typescript
function formatPlaythrough(n: bigint): { text: string; unit: string } {
  if (n >= 10n ** 72n) return { text: '∞', unit: '' };
  
  const units = ['', '万', '亿', '兆', '京', '垓', '秭', '穰', '沟', '涧', '正', '载', '极', '恒河沙', '阿僧祇', '那由他', '不可思议', '无量大数', '大数'];
  
  let unitIndex = 0;
  let displayValue = n;
  
  while (displayValue >= 10000n && unitIndex < units.length - 1) {
    displayValue /= 10000n;
    unitIndex++;
  }
  
  // 小数部分保留 2 位
  const remainder = n % (10000n ** BigInt(unitIndex));
  if (remainder > 0n && unitIndex > 0) {
    const decimal = (remainder * 100n) / (10000n ** BigInt(unitIndex));
    return { 
      text: `${displayValue}.${decimal.toString().padStart(2, '0')}`, 
      unit: units[unitIndex] 
    };
  }
  
  return { text: displayValue.toString(), unit: units[unitIndex] };
}
```

---

## C-3 涟漪色彩映射表（周目→世界色）

| 周目模 8 | 世界 | 主色 | 涟漪内侧色 | 涟漪外侧色 | 粒子色 |
|----------|------|------|------------|------------|--------|
| 0 | 史实 | #2E7D32 | #4CAF50 | #1B5E20 | #81C784 |
| 1 | 鬼神 | #1565C0 | #2196F3 | #0D47A1 | #64B5F6 |
| 2 | 仙道 | #FFD600 | #FFEB3B | #F9A825 | #FFF59D |
| 3 | 机关 | #757575 | #9E9E9E | #424242 | #BDBDBD |
| 4 | 武侠 | #6D4C41 | #8D6E63 | #3E2723 | #A1887F |
| 5 | 妖魔 | #C62828 | #EF5350 | #B71C1C | #EF9A9A |
| 6 | 异星 | #00ACC1 | #26C6DA | #006064 | #80DEEA |
| 7 | 镜像 | #9E9E9E | #BDBDBD | #616161 | #E0E0E0 |

**融合世界色彩插值**：
```glsl
vec3 mixWorldColors(int idxA, int idxB, float t) {
  return mix(WORLD_PALETTE[idxA], WORLD_PALETTE[idxB], smoothstep(0.0, 1.0, t));
}
```

---

## C-4 玩家自定义/联机涟漪特征

| 类型 | 视觉特征 | Shader 修改 |
|------|----------|-------------|
| 玩家自定义 | 涟漪边缘金色描边、中心显示“✍ 作者名” | `rippleColor += vec3(1.0, 0.84, 0.0) * customMask;` |
| 联机共创 | 涟漪边缘青色虚线、干涉条纹 | `rippleColor += vec3(0.0, 1.0, 1.0) * coopMask * (1.0 + 0.5 * sin(dist * 20.0 - time * 5.0));` |
| 官方隐藏页 | 涟漪半透明灰、锁图标 | `alpha *= 0.4; color = vec3(0.3);` |

---

## C-5 性能与兼容性

| 平台 | Shader 版本 | 回退方案 |
|------|-------------|----------|
| Windows (DirectX11) | GLSL 3.30 / HLSL 5.0 | 完整功能 |
| macOS (Metal) | MSL 2.0 | 完整功能 |
| Linux (Vulkan) | SPIR-V | 完整功能 |
| Android (OpenGL ES 3.0) | ESSL 3.0 | 降低 MAX_RIPPLES 到 16 |
| Android TV | ESSL 3.0 | 关闭规则符文层 |
| Web (WebGL 2.0) | GLSL ES 3.00 | 降低 MAX_RIPPLES 到 12，关闭世界剪影 |

---

# 交付清单汇总

| 交付物 | 方案 A | 方案 B | 方案 C |
|--------|--------|--------|--------|
| **设计规范文档** | ✅ 本文档 A-1~A-4 | ✅ 本文档 B-1~B-5 | ✅ 本文档 C-1~C-5 |
| **PSD 分层源文件** | `logo_a_scroll_4k.psd` | - | - |
| **SVG 矢量源文件** | - | `logo_b_bagua.svg` + 生成脚本 | - |
| **Shader 源码** | - | - | `ink_ripple.vert/frag` + HLSL/MSL 移植版 |
| **动效预设** | AE/Spine 文件 | SVG SMIL / CSS Animation | Shadertoy 原型 + Unity/Godot 材质 |
| **字体包** | 宋刻/隶书/篆书/草书/喷溅合成字 | 七段数码管/算筹/篆书 | 七段数码管/喷溅合成字 |
| **色板规范** | ASE/JSON (含大数单位色) | ASE/JSON (8卦位+融合插值) | ASE/JSON (8世界+融合插值) |
| **测试用例** | 页码切换/特殊页/联机页 | 缩放深度/性能/自定义页 | 周目递增/色彩映射/性能基准 |

---

## 版本历史

| 版本 | 日期 | 变更 |
|------|------|------|
| v1.0 | 2026-11-20 | 初版：三大方案完整技术规范，支持无限周目（∞） |

---

*本规范为《三国演义·万象书》品牌视觉系统核心技术标准，所有美术/程序/特效制作须严格遵循。变更需经技术美术确认并更新版本号。*
