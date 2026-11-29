# 50-06 · 2.5D素材生成Prompt列表（外置出图工具书） [现行 | 工具书 | v1.7 | 2026-11-21]

> 版本：v1.0 | 更新：2026-11-20 | 配合 10-美术规范.md 使用
> 所有 Prompt 基于统一参数：2.5D 等轴投影 (2:1)、左上 45° 光源、透明背景、128x128 基础帧
> 直接复制到 Midjourney / Stable Diffusion / ComfyUI / DALL-E 等模型批量生成

---

## 使用说明

| 参数 | 推荐值 | 说明 |
|------|--------|------|
| Aspect Ratio | 1:1 | 正方形画布，便于切帧 |
| Sampler | DPM++ 2M Karras / Euler a | 高质量采样 |
| Steps | 28-35 | 细节保真 |
| CFG Scale | 6-8 | 提示词遵循度 |
| Negative Prompt | 统一见文末 | 必加

---

## 第 1 批：地形瓦片（优先级最高，共 42 组）

### 1.1 基础地形（每类 3 变体 = 21 张）

#### 草地 Grassland
```
2.5D isometric seamless tile grassland, Three Kingdoms style, lush green grass with subtle height variation, scattered wildflowers, soft soil patches, top-down orthographic projection 2:1 ratio, warm directional lighting from top-left, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：干燥夏季草黄绿色，花朵较少
- 变体 03：春季鲜嫩草鲜艳，露珠

#### 泥土/裸地 Dirt
```
2.5D isometric seamless tile dirt ground, Three Kingdoms style, compacted earth with subtle cracks, small pebbles, footprints texture, top-down orthographic projection 2:1 ratio, warm directional lighting from top-left, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：雨后湿泥，颜色更深，有反光水洼
- 变体 03：干旱裂土，沙漠边缘过渡

#### 沙漠 Desert
```
2.5D isometric seamless tile desert sand, Three Kingdoms style, fine golden sand dunes texture, wind ripples, scattered dry grass tufts, bleached bones half-buried, top-down orthographic projection 2:1 ratio, harsh top lighting, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：岩石沙漠，砾石混合沙
- 变体 03：绿洲边缘，湿润沙过渡到草地

#### 岩石/山脉 Rock Mountain
```
2.5D isometric seamless tile rocky mountain terrain, Three Kingdoms style, layered sedimentary rock, moss in crevices, jagged edges, scree slopes, top-down orthographic projection 2:1 ratio, cool directional lighting from top-left, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：火山玄武岩，深色多孔纹理
- 变体 03：雪峰过渡，冰覆岩石

#### 雪地 Snow
```
2.5D isometric seamless tile snow covered ground, Three Kingdoms style, pristine white snow with subtle blue shadows, wind-swept drifts, frozen grass tips poking through, top-down orthographic projection 2:1 ratio, cool diffuse lighting, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：压实雪路，灰白，有脚印
- 变体 03：冰面，反光，裂纹

#### 沼泽/湿地 Marsh
```
2.5D isometric seamless tile marsh wetland, Three Kingdoms style, dark waterlogged soil, reeds and cattails, lily pads, methane bubbles, murky green-brown water patches, top-down orthographic projection 2:1 ratio, muted directional lighting, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：浅水区，芦苇更明显
- 变体 03：泥炭沼泽，更暗，植被稀疏

#### 农田 Farmland
```
2.5D isometric seamless tile cultivated farmland, Three Kingdoms style, neat crop rows (wheat/rice), irrigation ditches, rich dark soil ridges, scarecrow silhouette, top-down orthographic projection 2:1 ratio, warm golden hour lighting, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 变体 02：收割季，金黄小麦待收
- 变体 03：刚耕种，裸露垄沟

### 1.2 地形过渡/边缘（16 种邻接 = 16 张）
> 格式：terrain_A_to_B_direction，方向为 A 向 B 的边缘朝向

| 组合 | Prompt 关键词片段 |
|------|-------------------|
| grass_to_dirt | grass transitioning to dirt, organic curved boundary, soil mixing into grass roots |
| grass_to_rock | grass meeting rocky outcrop, soil thinning, moss on stone edges |
| grass_to_sand | grassland fading into desert, sand blowing over grass tips |
| grass_to_snow | grass covered by advancing snow line, frost on blades |
| grass_to_marsh | grassland becoming waterlogged, reeds invading |
| grass_to_farm | wild grass meeting cultivated rows, fence posts |
| dirt_to_rock | compacted earth meeting bedrock, scree slope |
| dirt_to_sand | dry earth cracking into sand dunes |
| dirt_to_snow | frozen dirt, ice crystals in cracks |
| dirt_to_marsh | muddy ground turning to standing water |
| dirt_to_farm | path worn into dirt, leading to fields |
| rock_to_snow | rocky peak snow line, ice in crevices |
| rock_to_marsh | rocky shore, water pooling in hollows |
| sand_to_marsh | coastal wetland, salt crust on sand |
| sand_to_farm | desert agriculture, irrigation turning sand to soil |
| farm_to_marsh | paddy fields, flooded crop rows |

> 每个过渡生成 4 方向变体（SE, E, NE, S 边缘），共 64 张，建议用脚本批量渲染。

### 1.3 道路/河流/桥梁

#### 道路 Road
```
2.5D isometric seamless tile dirt road, Three Kingdoms style, worn earthen path, wheel ruts, packed center, loose gravel edges, top-down orthographic projection 2:1 ratio, warm directional lighting, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 直道 EW：straight east-west orientation
- 直道 NS：straight north-south orientation
- 曲道 SE：curved turn southeast, natural widening
- 十字路口：four-way intersection, center packed
- T字路口：three-way junction

#### 河流 River
```
2.5D isometric seamless tile river water, Three Kingdoms style, flowing blue-green water, subtle foam lines indicating current, pebbles visible in shallows, reeds on banks, top-down orthographic projection 2:1 ratio, specular highlights animated, hand-painted strategy game aesthetic, transparent background, 128x128, tileable edges --v 6 --ar 1:1
```
- 直流 NS/EW、弯曲 NE/SE/SW/NW、分叉、汇流

#### 桥梁 Bridge
```
2.5D isometric wooden bridge, Three Kingdoms style, arched timber structure, rope railings, weathered planks, stone abutments, spans 2 tiles (256x128), top-down orthographic projection 2:1 ratio, warm lighting, transparent background --v 6 --ar 2:1
```
- 木桥、石拱桥、浮桥

---

## 第 2 批：建筑/设施（共 22 栋）

### 2.1 民居/农舍（1x1，3 变体）
```
2.5D isometric Three Kingdoms peasant house, 1x1 tile (128x192), thatched roof with ridge ornament, whitewashed mud walls, wooden door, small shuttered window, smoking chimney, vegetable patch beside, warm top-left lighting, transparent background, game-ready asset --v 6 --ar 1:1
```
- 变体 02：瓦片屋顶，富裕农户
- 变体 03：竹屋，南方风格

### 2.2 军营/兵营（2x2，2 变体）
```
2.5D isometric Three Kingdoms barracks, 2x2 tiles (256x256), rectangular compound, wooden palisade wall, gate with watchtower, drill ground inside, weapon racks, banner poles flying faction flag, campfires, warm top-left lighting, transparent background --v 6 --ar 1:1
```
- 变体 02：石质堡垒风格，永久驻军

### 2.3 铁匠铺/作坊（1x1，2 变体）
```
2.5D isometric Three Kingdoms blacksmith forge, 1x1 tile (128x192), stone hearth with bellows, anvil outside, weapon/armor displays on walls, spark particles, chimney with heavy smoke, warm orange glow from forge, transparent background --v 6 --ar 1:1
```

### 2.4 市场/商铺（2x2，2 变体）
```
2.5D isometric Three Kingdoms marketplace, 2x2 tiles (256x256), open courtyard, covered stalls with colorful awnings, goods displayed (silk, pottery, grain), merchant NPCs, stone paving, fountain center, warm bustling atmosphere, transparent background --v 6 --ar 1:1
```

### 2.5 仓库/粮仓（1x1，2 变体）
```
2.5D isometric Three Kingdoms granary, 1x1 tile (128x192), raised wooden floor on stilts, tiled roof with ventilation, heavy timber door with seal, rat guards, grain sacks stacked inside visible, warm lighting, transparent background --v 6 --ar 1:1
```

### 2.6 箭塔/瞭望塔（1x1，3 变体）
```
2.5D isometric Three Kingdoms arrow tower, 1x1 tile (128x256), tapered wooden tower, platform with crenellations, archer silhouette, rope ladder, faction banner atop, stone base, defensive stakes around, transparent background --v 6 --ar 1:2
```
- 变体：石塔、信号烽火台

### 2.7 城门/关隘（2x2，2 变体）
```
2.5D isometric Three Kingdoms city gate, 2x2 tiles (256x256), massive timber doors with iron bands, gatehouse with murder holes, guardian statues flanking, portcullis detail, stone archway, faction colors, imposing scale, transparent background --v 6 --ar 1:1
```

### 2.8 宫殿/主公府（3x3，1 栋核心）
```
2.5D isometric Three Kingdoms imperial palace, 3x3 tiles (384x384), multi-building complex, glazed tile roofs with dragon ridges, red columns, golden ornamented eaves, courtyards with pine/crane, throne hall central, defensive walls, grand scale, transparent background --v 6 --ar 1:1
```

### 2.9 装饰物 Props（单独 64x64~128x128）
| 物品 | Prompt 关键词 |
|------|---------------|
| 松树 | pine tree, conical shape, layered needles, snow on branches option |
| 竹林 | bamboo grove, tall slender stalks, dense leaves, swaying animation ready |
| 岩石 | weathered boulder, moss patches, lichen, irregular silhouette |
| 旗帜 | faction banner, silk, pole, wind fluttering, faction color/emblem |
| 井 | stone well, wooden crank, bucket, mossy bricks, water reflection |
| 石碑 | stone stele, inscribed, moss in grooves, turtle base |
| 篝火 | campfire, logs, glowing embers, smoke particles, animated frames |
| 栅栏 | wooden fence, horizontal rails, posts, weathered, 1 tile segment |

---

## 第 3 批：角色单位动画补全（现有 20+ 武将 x 5 动作 x 4 方向）

> 现有资产仅单张立绘，需补全 Spritesheet。按势力分批生成。

### 3.1 蜀汉核心武将（5 名 x 5 动作 = 25 组）

#### 刘备 Liu Bei
```
# 待机
2.5D isometric sprite sheet Liu Bei idle animation, Three Kingdoms, benevolent middle-aged man, green-brown hanfu robes, jade belt, calm breathing, gentle smile, hands clasped, 4 directions (S, SE, E, NE), 6 frames each, 128x128 per frame, transparent background, consistent top-left lighting --v 6 --ar 4:1

# 行走
2.5D isometric sprite sheet Liu Bei walking animation, Three Kingdoms, same appearance, natural stride, robes flowing, 4 directions, 8 frames each, 128x128 per frame, transparent background --v 6 --ar 4:1

# 攻击
2.5D isometric sprite sheet Liu Bei attack animation, Three Kingdoms, double-handed sword (shuang gu jian), elegant overhead slash, 4 directions, 6 frames each, anticipation/active/recovery, 128x128 per frame, transparent background --v 6 --ar 4:1

# 受击
2.5D isometric sprite sheet Liu Bei hurt animation, Three Kingdoms, recoil backward, grimace, 4 directions, 3 frames each, 128x128 per frame, transparent background --v 6 --ar 4:1

# 死亡
2.5D isometric sprite sheet Liu Bei death animation, Three Kingdoms, kneel then fall forward, sword clatters, peaceful expression, 4 directions, 6 frames each, final frame holds corpse, 128x128 per frame, transparent background --v 6 --ar 4:1
```

#### 关羽 Guan Yu
> 红脸、长髯、青龙偃月刀、绿袍红甲
```
2.5D isometric sprite sheet Guan Yu [idle/walk/attack/hurt/death], Three Kingdoms, red face long beard, green dragon crescent blade massive, green robe red armor, imposing stature, 4 directions, [6/8/6/3/6] frames, 128x128 per frame, transparent background --v 6 --ar 4:1
```

#### 张飞 Zhang Fei
> 黑脸、豹头环眼、丈八蛇矛、黑金甲
```
2.5D isometric sprite sheet Zhang Fei [idle/walk/attack/hurt/death], Three Kingdoms, black face fierce eyes, serpent spear, black gold armor, muscular, roaring, 4 directions, [6/8/6/3/6] frames, 128x128 per frame, transparent background --v 6 --ar 4:1
```

#### 赵云 Zhao Yun
> 白银甲、青釭剑、温文尔雅、银枪白马
```
2.5D isometric sprite sheet Zhao Yun [idle/walk/attack/hurt/death], Three Kingdoms, silver-white armor, gentle determined face, long spear, flowing white cape, elegant posture, 4 directions, [6/8/6/3/6] frames, 128x128 per frame, transparent background --v 6 --ar 4:1
```

#### 诸葛亮 Zhuge Liang
> 羽扇、鹤氅、道家学者风、智慧气质
```
2.5D isometric sprite sheet Zhuge Liang [idle/walk/attack/hurt/death], Three Kingdoms, feather fan, crane-feather robe, wise calm expression, taoist scholar, attacks with magical scroll/talisman, 4 directions, [6/8/6/3/6] frames, 128x128 per frame, transparent background --v 6 --ar 4:1
```

### 3.2 曹魏核心武将（4 名）
| 武将 | 特征关键词 |
|------|------------|
| 曹操 Cao Cao | 霸业蓝袍、佩剑、锐利眼神、折扇、短须 |
| 司马懿 Sima Yi | 紫袍、鹤氅、阴沉深邃、手持羽扇或拂尘 |
| 张辽 Zhang Liao | 银白甲、双戟、威猛、魏军飞将 |
| 徐晃 Xu Huang | 巨斧、壮硕、忠诚、黄甲 |

### 3.3 东吴核心武将（4 名）
| 武将 | 特征关键词 |
|------|------------|
| 孙权 Sun Quan | 方颌大口、青红袍、宝剑、江东虎踞 |
| 周瑜 Zhou Yu | 美周郎、羽扇、青衫、都督风度 |
| 陆逊 Lu Xun | 白袍、少年英杰、火攻手势、谦逊 |
| 甘宁 Gan Ning | 锦帆贼、铃铛、弯刀、豪迈 |

### 3.4 群雄/其他（6 名）
| 武将 | 特征关键词 |
|------|------------|
| 吕布 Lu Bu | 赤兔马、方天画戟、无双、战神气质 |
| 貂蝉 Diao Chan | 红衣、舞姿、闭月羞花、扇或绢 |
| 黄忠 Huang Zhong | 白须、劲弓、老当益壮、黄甲 |
| 张角 Zhang Jiao | 黄巾、符咒、雷法、狂气 |
| 华佗 Hua Tuo | 青囊书、药箱、仁医、白须 |
| 左慈 Zuo Ci | 羽衣、仙鹤、隐士、五雷正法 |

### 3.5 通用兵种（8 类 x 4 方向 x 4 动作 = 128 组）
> 复用基础模型，换装备/配色

| 兵种 | 装备/配色 | Prompt 基础 |
|------|-----------|-------------|
| 步兵 | 刀盾/枪、势力色布甲 | conscript spearman, leather armor, faction color sash |
| 精锐步兵 | 重甲、长戟、盾阵 | elite infantry, lamellar armor, tower shield, disciplined |
| 轻骑兵 | 弯刀/矛、轻甲、马匹 | light cavalry, curved saber, barded horse, flowing scarf |
| 重骑兵 | 长枪、全身铠、马铠 | cataphract, full plate, lance, armored horse, imposing |
| 弓兵 | 复合弓、箭筒、轻便服 | archer, composite bow, quiver, leather vest, focused aim |
| 弩兵 | 连弩、护胸、站射姿 | crossbowman, repeating crossbow, pavise shield, kneeling |
| 投石/攻城 | 简易投石机、工兵 | siege engineer, traction trebuchet, leather apron |
| 策士/军师 | 羽扇、道袍、无武器 | strategist, feather fan, scholar robe, calm gesture |

---

## 第 4 批：特效/粒子（共 30 组）

### 4.1 技能特效（按元素分类）
| 特效 | Prompt 关键词 | 尺寸/帧 |
|------|--------------|---------|
| 火球术 | fireball, swirling flames, ember trails, explosive impact, orange-red gradient | 128x128, 8帧 |
| 火墙 | wall of fire, vertical curtain, roaring flames, heat distortion | 128x256, 12帧 |
| 陨石/火雨 | meteor shower, flaming rocks falling, smoke trails, impact craters | 256x256, 16帧 |
| 冰锥/冻结 | ice spikes, crystalline blue, frost particles, freezing vapor | 64x128, 8帧 |
| 雷击/闪电 | lightning bolt, jagged electric arc, blinding flash, ozone glow | 64x256, 6帧 |
| 治疗光环 | healing aura, soft green-gold particles rising, gentle pulse, soothing | 128x128, 12帧循环 |
| 护盾/护佑 | divine shield, golden geometric barrier, shimmering hexagons, holy light | 128x128, 8帧循环 |
| 毒雾/瘟疫 | poison cloud, sickly green-purple, swirling miasma, skull motes | 128x128, 16帧循环 |
| 召唤/传送 | summoning circle, runic glyphs glowing, particle vortex, dimensional rift | 128x128, 12帧 |
| 嗜血/狂暴 | blood rage, red mist, pulsing veins, dark aura, feral glow | 128x128, 8帧循环 |

### 4.2 通用受击/战斗特效
| 特效 | Prompt 关键词 | 尺寸/帧 |
|------|--------------|---------|
| 斩击命中 | slash hit, white flash, curved motion blur, sparks, impact lines | 64x64, 6帧 |
| 刺击命中 | thrust hit, sharp linear flash, penetration spark, dust puff | 64x64, 5帧 |
| 钝击/重击 | blunt impact, shockwave ring, debris spray, screen shake indicator | 96x96, 7帧 |
| 箭矢命中 | arrow impact, shaft sticking, splinter wood, small blood mist | 48x48, 4帧 |
| 爆炸/火药 | explosion, fireball expansion, shockwave, smoke mushroom, debris | 128x128, 10帧 |
| 闪避/招架 | parry spark, metallic clang, angled deflection lines, white flash | 64x64, 4帧 |
| 眩晕/眩晕星 | dizzy stars, spinning birds, circular orbit, cartoon style | 48x48, 8帧循环 |
| 击退/倒地 | knockback dust cloud, sliding feet marks, impact crater | 96x64, 5帧 |

### 4.3 环境/氛围粒子（循环）
| 特效 | Prompt 关键词 | 尺寸 |
|------|--------------|------|
| 风吹落叶 | wind leaves, autumn colors, spiraling descent, transparent | 64x64 |
| 河面涟漪 | water ripples, caustics, subtle foam, seamless loop | 128x64 |
| 篝火火花 | campfire embers, golden sparks rising, fading, warm glow | 48x48 |
| 烟囱烟气 | chimney smoke, gray plumes, wind drift, dissipating | 64x96 |
| 祭坛/香火 | incense smoke, thin vertical wisps, sacred atmosphere | 32x96 |
| 雪花飘落 | snowflakes, varied shapes, gentle drift, accumulation | 64x64 |
| 沙尘暴 | sandstorm, coarse grains, horizontal streaks, haze | 128x64 |

---

## 第 5 批：UI 图标（共 50+ 个）

### 5.1 资源/货币/基础
```
# 统一风格：64x64, 圆形/六边形外框, 扁平化+微投影, 势力色强调
# 金币
2.5D isometric UI icon gold coin, Three Kingdoms, round square-hole cash coin (ban liang / wu zhu), gold metallic sheen, subtle embossed characters, thin dark rim, transparent background, 64x64 --v 6 --ar 1:1

# 粮食
2.5D isometric UI icon grain/food, Three Kingdoms, rice sheaf bundle, golden husks, red silk binding, transparent background, 64x64 --v 6 --ar 1:1

# 木材
2.5D isometric UI icon wood/logs, Three Kingdoms, stacked timber logs, bark texture, axe mark ends, transparent background, 64x64 --v 6 --ar 1:1

# 铁矿/金属
2.5D isometric UI icon iron ore, Three Kingdoms, rough metallic chunks, dark gray with rust streaks, crystalline facets, transparent background, 64x64 --v 6 --ar 1:1

# 人口/兵力
2.5D isometric UI icon population, Three Kingdoms, minimalist helmet silhouette, faction color accent, transparent background, 64x64 --v 6 --ar 1:1

# 士气/令牌
2.5D isometric UI icon morale, Three Kingdoms, command flag/tally, tiger tally (hu fu) shape, gold/bronze, transparent background, 64x64 --v 6 --ar 1:1
```

### 5.2 兵种/单位图标（8 种）
```
2.5D isometric UI icon infantry, Three Kingdoms, simplified helmet + spear silhouette, green accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon cavalry, Three Kingdoms, horse head profile + lance, orange accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon archer, Three Kingdoms, bow drawn profile, blue accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon strategist, Three Kingdoms, feather fan + scroll, purple accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon siege, Three Kingdoms, trebuchet silhouette, brown accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon navy, Three Kingdoms, warship sail + oar, teal accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon shield, Three Kingdoms, tower shield front view, gray accent, transparent background, 64x64 --v 6 --ar 1:1
2.5D isometric UI icon special, Three Kingdoms, mythical beast silhouette (qilin/phoenix), red accent, transparent background, 64x64 --v 6 --ar 1:1
```

### 5.3 科技/建筑/功能图标（20+）
| 图标 | Prompt 关键词 |
|------|--------------|
| 冶铁/冶金 | furnace, hammer anvil, molten metal pour |
| 养马/马政 | horse head, horseshoe, saddle |
| 弓弩制造 | crossbow mechanism, technical drawing style |
| 城墙加固 | stone wall section, mortar, crenellation |
| 水利/农田 | water wheel, irrigation channel, rice plant |
| 商贸/市场 | scale balance, coin stack, silk bolt |
| 外交/使节 | tally stick, scroll seal, handshake |
| 间谍/侦查 | eye, shadow figure, listening horn |
| 兵法/阵法 | battle formation diagram, flags, grid |
| 医疗/卫生 | mortar pestle, herb leaf, red cross |
| 祭祀/天命 | incense burner, jade bi disk, heavenly mandate |
| 寻访/招贤 | notice board, brush pen, talent scroll |

### 5.4 武将品质头像框（6 品质）
```
2.5D isometric UI portrait frame common, Three Kingdoms, simple iron band, gray steel, transparent background, 96x96 --v 6 --ar 1:1
2.5D isometric UI portrait frame uncommon, Three Kingdoms, bronze band, green jade inlay, transparent background, 96x96 --v 6 --ar 1:1
2.5D isometric UI portrait frame rare, Three Kingdoms, silver band, blue sapphire, engraved cloud pattern, transparent background, 96x96 --v 6 --ar 1:1
2.5D isometric UI portrait frame epic, Three Kingdoms, gold band, red ruby, dragon motif, transparent background, 96x96 --v 6 --ar 1:1
2.5D isometric UI portrait frame legendary, Three Kingdoms, imperial jade, five-claw dragon, glowing aura, transparent background, 96x96 --v 6 --ar 1:1
2.5D isometric UI portrait frame mythic, Three Kingdoms, rainbow iridescent, phoenix/dragon intertwine, particle glow, transparent background, 96x96 --v 6 --ar 1:1
```

### 5.5 界面按钮/面板九宫格（基础套）
```
2.5D isometric UI button normal, Three Kingdoms, stone slab texture, carved edges, faction color accent line, transparent background, 128x48 --v 6 --ar 8:3
2.5D isometric UI button hover, Three Kingdoms, same, subtle glow, brighter accent --v 6 --ar 8:3
2.5D isometric UI button pressed, Three Kingdoms, inset depth, darker --v 6 --ar 8:3
2.5D isometric UI button disabled, Three Kingdoms, cracked, desaturated --v 6 --ar 8:3
2.5D isometric UI panel dialog, Three Kingdoms, paper/silk texture, wooden frame, corner brackets, nine-slice ready, transparent background, 256x192 --v 6 --ar 4:3
2.5D isometric UI panel tooltip, Three Kingdoms, parchment, brush calligraphy area, simple border, 256x96 --v 6 --ar 8:3
```

---

## 第 6 批：场景背景/过场图（5-8 张，1920x1080）

| 场景 | Prompt 关键词 |
|------|--------------|
| 标题界面 | epic Three Kingdoms landscape, Yangtze River, misty mountains, ancient city silhouette, dawn light, faction banners flying, cinematic 2.5D isometric view, 1920x1080 |
| 选单背景 | Three Kingdoms map table, bamboo scroll unfurled, brush and ink, seal stamps, candle light, top-down isometric |
| 载入画面-蜀汉 | Shu Han campaign map, Sichuan basin, cloud mountains, plank roads, green banner, loading bar placeholder |
| 载入画面-曹魏 | Wei campaign map, Central Plains, Yellow River, grand capital Luoyang, blue banner |
| 载入画面-东吴 | Wu campaign map, Jiangnan water towns, rivers, lakes, red banner, naval fleet |
| 战役结算-胜利 | victory scene, celebrating troops, golden light, confetti, faction banner raised, commander saluting |
| 战役结算-失败 | defeat scene, ruined camp, smoke, tattered banner, setting sun, somber mood |
| 过场剧情-关羽斩颜良 | dramatic moment, Guan Yu on Red Hare, crescent blade raised, Yan Liang falling, dynamic pose, 2.5D isometric |

---

## 统一 Negative Prompt（必加）

```
low quality, worst quality, bad anatomy, bad proportions, blurry, out of focus, watermark, signature, text, logo, username, border, frame, margin, padding, perspective distortion, non-isometric, 3d render, photorealistic, photograph, realistic lighting, global illumination, ray tracing, octane render, unreal engine, unity, low resolution, pixelated, jagged edges, aliasing, noise, grain, artifacts, compression artifacts, jpeg artifacts, chromatic aberration, lens flare, bloom, glare, vignette, depth of field, motion blur, camera shake, overexposed, underexposed, harsh shadows, blown highlights, clipped shadows, color banding, posterization, quantization, dithering, moire, interpolation, upscaling artifacts, waifu2x, esrgan, background, solid color background, white background, black background, colored background, gradient background, pattern background, noise background, not transparent, opaque background, alpha channel missing
```

---

## 批量生成建议脚本（ComfyUI / SD WebUI）

### 目录结构输出
```bash
output/
├── terrain/
│   ├── grass_01.png, grass_02.png, grass_03.png
│   ├── dirt_01.png, ...
│   ├── transitions/
│   │   ├── grass_to_dirt_se.png, grass_to_dirt_e.png, ...
│   ├── roads/
│   ├── rivers/
│   └── bridges/
├── buildings/
│   ├── farm_1x1_01.png, farm_1x1_02.png, farm_1x1_03.png
│   ├── barracks_2x2_01.png, barracks_2x2_02.png
│   ├── forge_1x1_01.png, forge_1x1_02.png
│   ├── market_2x2_01.png, market_2x2_02.png
│   ├── granary_1x1_01.png, granary_1x1_02.png
│   ├── tower_1x1_01.png, tower_1x1_02.png, tower_1x1_03.png
│   ├── gate_2x2_01.png, gate_2x2_02.png
│   └── palace_3x3.png
├── characters/
│   ├── liubei/
│   │   ├── idle_4dir.png, walk_4dir.png, atk_4dir.png, hurt_4dir.png, die_4dir.png, portrait.png
│   ├── guanyu/
│   └── ...
├── effects/
│   ├── skills/
│   ├── combat/
│   └── ambient/
├── ui/
│   ├── resources/
│   ├── units/
│   ├── tech/
│   ├── frames/
│   └── buttons/
└── backgrounds/
    ├── title.png, menu.png, loading_shu.png, loading_wei.png, loading_wu.png, victory.png, defeat.png, cutscene_guanyu.png
```

### 验收清单（生成后必检）
- [ ] 所有 PNG 透明背景，无残留像素
- [ ] 瓦片 2x2 平铺无缝隙
- [ ] 角色 4 方向光影一致，脚点对齐
- [ ] 建筑底面贴合网格，无悬空
- [ ] 色板抽检 ±15 容差内
- [ ] 文件名符合 10-美术规范.md 第 4 节命名规范
- [ ] Spritesheet 帧序 S→SE→E→NE，等间距

---

*配合 10-美术规范.md 使用 | 生成后按目录结构落盘至 rotk-myriad/art-library/sprites/ 对应子目录（运行时接线须走素材体系方案） | 版本同步更新
