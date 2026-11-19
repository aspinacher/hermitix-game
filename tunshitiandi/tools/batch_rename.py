#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
批量重命名脚本：将旧命名规范的素材重命名为新规范
使用：python batch_rename.py <assets_root_dir>
"""

import os
import re
import sys
from pathlib import Path

RENAME_RULES = [
    (r'^([a-z]+).png$', r'char_\1_portrait_256x256.png'),
    (r'^([a-z]+)-25d-sheet.png$', r'char_\1_idle_4dir_128x128.png'),
    (r'^castle-city.png$', r'building_palace_3x3_384x384.png'),
    (r'^town-scene.png$', r'building_town_scene_256x256.png'),
    (r'^scene-palace.png$', r'building_palace_interior_256x256.png'),
    (r'^map-house.png$', r'building_house_1x1_128x192.png'),
    (r'^map-market.png$', r'building_market_2x2_256x256.png'),
    (r'^map-tent.png$', r'building_tent_1x1_128x128.png'),
    (r'^map-gate.png$', r'building_gate_2x2_256x256.png'),
    (r'^map-bridge.png$', r'prop_bridge_wood_256x128.png'),
    (r'^map-pine.png$', r'prop_tree_pine_128x128.png'),
    (r'^mountain-path.png$', r'terrain_mountain_path_128x128.png'),
    (r'^tile-grass-road.png$', r'terrain_grass_road_128x128.png'),
    (r'^tile-river-bank.png$', r'terrain_river_bank_128x128.png'),
    (r'^battlefield.png$', r'terrain_battlefield_128x128.png'),
    (r'^scene-river.png$', r'terrain_river_128x128.png'),
    (r'^siege-catapult.png$', r'building_siege_catapult_2x2_256x256.png'),
    (r'^chitu-horse.png$', r'prop_chitu_horse_128x128.png'),
    (r'^item-([a-z]+).png$', r'ui_icon_\1_64x64.png'),
    (r'^skill-icon-([a-z]+).png$', r'ui_icon_skill_\1_64x64.png'),
    (r'^ui-dialogbox.png$', r'ui_panel_dialog_256x192.png'),
    (r'^ui-healthbar.png$', r'ui_healthbar_128x32.png'),
    (r'^title-screen.png$', r'bg_title_screen_1920x1080.png'),
    (r'^enemy-([a-z]+).png$', r'char_enemy_\1_portrait_128x128.png'),
    (r'^npc-([a-z]+).png$', r'char_npc_\1_portrait_128x128.png'),
]

def rename_files(root_dir):
    root = Path(root_dir)
    if not root.exists():
        print(f"目录不存在: {root_dir}")
        return
    
    renamed = 0
    skipped = 0
    
    for file_path in root.rglob("*.png"):
        if file_path.name.startswith('.'):
            continue
        
        old_name = file_path.name
        new_name = old_name
        
        for pattern, replacement in RENAME_RULES:
            new_name = re.sub(pattern, replacement, new_name)
        
        if new_name != old_name:
            new_path = file_path.parent / new_name
            if new_path.exists():
                print(f"目标已存在，跳过: {new_path}")
                skipped += 1
            else:
                print(f"{file_path.relative_to(root)} -> {new_name}")
                file_path.rename(new_path)
                renamed += 1
        else:
            skipped += 1
    
    print(f"完成: 重命名 {renamed} 个文件, 跳过 {skipped} 个")

if __name__ == "__main__":
    if len(sys.argv) < 2:
        print("用法: python batch_rename.py <assets_root_dir>")
        sys.exit(1)
    rename_files(sys.argv[1])
