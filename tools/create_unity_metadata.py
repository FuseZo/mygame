#!/usr/bin/env python3
"""Create the small, dependency-free Unity project metadata and data assets."""
from __future__ import annotations

import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
CONFIG = ASSETS / "Resources" / "Config"


def guid(relative: str) -> str:
    return hashlib.md5(relative.encode("utf-8")).hexdigest()


def script_guid(relative: str) -> str:
    return guid(relative)


def asset_ref(relative: str) -> str:
    return f"{{fileID: 11400000, guid: {guid(relative)}, type: 2}}"


def script_ref(relative: str) -> str:
    return f"{{fileID: 11500000, guid: {guid(relative)}, type: 3}}"


def list_field(name: str, values: list[str], level: int = 0) -> list[str]:
    prefix = " " * level
    if not values:
        return [f"{prefix}{name}: []"]
    return [f"{prefix}{name}:"] + [f"{prefix}- {value}" for value in values]


def asset_header(script: str, name: str) -> list[str]:
    return [
        "%YAML 1.1",
        "%TAG !u! tag:unity3d.com,2011:",
        "--- !u!114 &11400000",
        "MonoBehaviour:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  m_GameObject: {fileID: 0}",
        "  m_Enabled: 1",
        "  m_EditorHideFlags: 0",
        f"  m_Script: {script_ref(script)}",
        f"  m_Name: {name}",
        "  m_EditorClassIdentifier:",
    ]


def write_asset(relative: str, lines: list[str]) -> None:
    path = ROOT / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_meta(path: Path) -> None:
    relative = path.relative_to(ROOT).as_posix()
    meta = path.with_name(path.name + ".meta")
    if path.suffix == ".cs":
        body = """MonoImporter:
  externalObjects: {}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {instanceID: 0}
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    elif path.suffix == ".asset":
        body = """NativeFormatImporter:
  externalObjects: {}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    elif path.suffix == ".unity":
        body = """DefaultImporter:
  externalObjects: {}
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    elif path.suffix == ".png":
        body = """TextureImporter:
  externalObjects: {}
  serializedVersion: 11
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
  isReadable: 1
  textureType: 0
  spriteMode: 0
  filterMode: 0
  alphaIsTransparency: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    else:
        return
    meta.write_text(f"fileFormatVersion: 2\nguid: {guid(relative)}\n{body}", encoding="utf-8")


def make_palette() -> None:
    relative = "Assets/Resources/Config/TerrainPalette.asset"
    lines = asset_header("Assets/Scripts/Core/TerrainPalette.cs", "TerrainPalette")
    groups = {
        "ashTiles": [f"Art/Tiles/ash_{i:02d}" for i in range(9)],
        "grassTiles": [f"Art/Tiles/grass_{i:02d}" for i in range(8)],
        "rockTiles": [f"Art/Tiles/rock_{i:02d}" for i in range(4)],
        "ashGrassTiles": [f"Art/Tiles/ash_grass_{i:02d}" for i in range(6)],
        "grassAshTiles": [f"Art/Tiles/grass_ash_{i:02d}" for i in range(4)],
        "ashRockTiles": [f"Art/Tiles/ash_rock_{i:02d}" for i in range(3)],
        "rockAshTiles": [f"Art/Tiles/rock_ash_{i:02d}" for i in range(3)],
        "grassRockTiles": [f"Art/Tiles/grass_rock_{i:02d}" for i in range(2)],
        "rockGrassTiles": [f"Art/Tiles/rock_grass_{i:02d}" for i in range(2)],
        "decals": [f"Art/Decals/decal_{i:02d}" for i in range(18)],
    }
    for name, values in groups.items():
        lines.extend(list_field(name, values, level=2))
    lines.append("  eliasDirections:")
    # Keep the supplied sets at their original indices for compatibility.
    # Append the four cardinal sets as clearly marked draft art.
    directions = [
        ("NorthWest", "Art/Elias/elias_0", False),
        ("NorthEast", "Art/Elias/elias_1", False),
        ("SouthWest", "Art/Elias/elias_2", False),
        ("SouthEast", "Art/Elias/elias_3", False),
        ("North", "Art/Elias/elias_north_placeholder", True),
        ("East", "Art/Elias/elias_east_placeholder", True),
        ("South", "Art/Elias/elias_south_placeholder", True),
        ("West", "Art/Elias/elias_west_placeholder", True),
    ]
    for direction, resource, placeholder in directions:
        lines.append(f"  - direction: {direction}")
        lines.append(f"    idleResource: {resource}_0")
        lines.extend(list_field(
            "walkResources", [f"{resource}_{row}" for row in range(1, 6)], level=4))
        lines.append(f"    placeholder: {1 if placeholder else 0}")
    write_asset(relative, lines)


def make_node(name: str, kind: int, count: int, radius: float, sprites: list[str]) -> None:
    relative = f"Assets/Resources/Config/Nodes/{name}.asset"
    lines = asset_header("Assets/Scripts/Core/NodeDefinition.cs", name)
    lines += [
        f"  nodeId: {name}",
        f"  kind: {kind}",
        f"  spawnCount: {count}",
        "  minDistance: 1.6",
        f"  collisionRadius: {radius}",
    ]
    lines.extend(list_field("spriteResources", sprites, level=2))
    write_asset(relative, lines)


def make_config() -> None:
    relative = "Assets/Resources/Config/Milestone1Config.asset"
    lines = asset_header("Assets/Scripts/Core/Milestone1Config.cs", "Milestone1Config")
    lines += [
        "  mapSize: 64",
        "  seed: 1348",
        "  noiseScale: 0.14",
        "  noiseDetailMix: 0.18",
        "  grassThreshold: 0.52",
        "  rockThreshold: 0.68",
        "  wfcAttempts: 12",
        "  tileWidth: 64",
        "  tileHeight: 32",
        "  nodeMinDistance: 1.6",
        "  spawnClearRadius: 2.5",
        "  playerSpawn: {x: 31.5, y: 31.5}",
        "  playerMoveSpeed: 90",
        "  playerCollisionRadius: 0.25",
        "  playerMapMargin: 0.35",
        "  playerAnimationFramesPerSecond: 8",
        "  cameraOrthographicSize: 360",
        "  decalChance: 0.22",
        "  verboseLogging: 1",
        f"  terrainPalette: {asset_ref('Assets/Resources/Config/TerrainPalette.asset')}",
        "  nodeDefinitions:",
    ]
    for name in ("Tree", "Rock", "Ore", "Altar"):
        lines.append(f"  - {asset_ref(f'Assets/Resources/Config/Nodes/{name}.asset')}")
    write_asset(relative, lines)


def make_scene() -> None:
    relative = "Assets/Scenes/Milestone1.unity"
    bootstrap = 1000
    bootstrap_transform = 1001
    bootstrapBehaviour = 1002
    camera_object = 2000
    camera_transform = 2001
    camera_component = 2002
    lines = [
        "%YAML 1.1",
        "%TAG !u! tag:unity3d.com,2011:",
        f"--- !u!1 &{bootstrap}",
        "GameObject:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  serializedVersion: 6",
        "  m_Component:",
        f"  - component: {{fileID: {bootstrap_transform}}}",
        f"  - component: {{fileID: {bootstrapBehaviour}}}",
        "  m_Layer: 0",
        "  m_Name: Milestone1Bootstrap",
        "  m_TagString: Untagged",
        "  m_IsActive: 1",
        f"--- !u!4 &{bootstrap_transform}",
        "Transform:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        f"  m_GameObject: {{fileID: {bootstrap}}}",
        "  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}",
        "  m_LocalPosition: {x: 0, y: 0, z: 0}",
        "  m_LocalScale: {x: 1, y: 1, z: 1}",
        "  m_Children: []",
        "  m_Father: {fileID: 0}",
        "  m_RootOrder: 0",
        "  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}",
        f"--- !u!114 &{bootstrapBehaviour}",
        "MonoBehaviour:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        f"  m_GameObject: {{fileID: {bootstrap}}}",
        "  m_Enabled: 1",
        "  m_EditorHideFlags: 0",
        f"  m_Script: {script_ref('Assets/Scripts/Game/Milestone1Game.cs')}",
        "  m_Name:",
        "  m_EditorClassIdentifier:",
        f"  config: {asset_ref('Assets/Resources/Config/Milestone1Config.asset')}",
        f"--- !u!1 &{camera_object}",
        "GameObject:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        "  serializedVersion: 6",
        "  m_Component:",
        f"  - component: {{fileID: {camera_transform}}}",
        f"  - component: {{fileID: {camera_component}}}",
        "  m_Layer: 0",
        "  m_Name: Main Camera",
        "  m_TagString: MainCamera",
        "  m_IsActive: 1",
        f"--- !u!4 &{camera_transform}",
        "Transform:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        f"  m_GameObject: {{fileID: {camera_object}}}",
        "  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}",
        "  m_LocalPosition: {x: 0, y: -1008, z: -1000}",
        "  m_LocalScale: {x: 1, y: 1, z: 1}",
        "  m_Children: []",
        "  m_Father: {fileID: 0}",
        "  m_RootOrder: 1",
        "  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}",
        f"--- !u!20 &{camera_component}",
        "Camera:",
        "  m_ObjectHideFlags: 0",
        "  m_CorrespondingSourceObject: {fileID: 0}",
        "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}",
        f"  m_GameObject: {{fileID: {camera_object}}}",
        "  m_Enabled: 1",
        "  serializedVersion: 2",
        "  m_ClearFlags: 2",
        "  m_BackGroundColor: {r: 0.055, g: 0.06, b: 0.07, a: 1}",
        "  m_projectionMatrixMode: 1",
        "  m_GateFitMode: 2",
        "  m_FOVAxisMode: 0",
        "  m_SensorSize: {x: 21, y: 24}",
        "  m_LensShift: {x: 0, y: 0}",
        "  m_FocalLength: 50",
        "  m_NormalizedScreenSize: 0",
        "  m_FieldOfView: 60",
        "  m_Orthographic: 1",
        "  m_OrthographicSize: 360",
        "  m_Depth: -1",
        "  m_CullingMask:",
        "    serializedVersion: 2",
        "    m_Bits: 4294967295",
        "  m_RenderingPath: -1",
        "  m_TargetTexture: {fileID: 0}",
        "  m_TargetDisplay: 0",
        "  m_TargetEye: 3",
        "  m_HDR: 1",
        "  m_AllowMSAA: 1",
        "  m_AllowDynamicResolution: 0",
        "  m_ForceIntoRT: 0",
        "  m_OcclusionCulling: 1",
        "  m_StereoConvergence: 10",
        "  m_StereoSeparation: 0.01",
    ]
    write_asset(relative, lines)


def make_project_settings() -> None:
    (ROOT / "ProjectSettings").mkdir(exist_ok=True)
    (ROOT / "ProjectSettings" / "ProjectVersion.txt").write_text(
        "m_EditorVersion: 6000.3.31f1\n", encoding="utf-8")
    (ROOT / "ProjectSettings" / "TagManager.asset").write_text("""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!78 &1
TagManager:
  serializedVersion: 2
  tags: []
  layers:
    - Default
    - TransparentFX
    - Ignore Raycast
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
    - ""
  m_SortingLayers:
    - name: Default
      uniqueID: 0
    - name: Terrain
      uniqueID: 1
    - name: TerrainDecals
      uniqueID: 2
    - name: World
      uniqueID: 3
""", encoding="utf-8")
    (ROOT / "Packages").mkdir(exist_ok=True)
    (ROOT / "Packages" / "manifest.json").write_text("""{
  "dependencies": {
    "com.unity.modules.imgui": "1.0.0",
    "com.unity.modules.ui": "1.0.0"
  },
  "blocked": [],
  "preferGlobalGitHubDependencies": false
}
""", encoding="utf-8")


def main() -> None:
    make_palette()
    make_node("Tree", 0, 120, 0.34, ["Art/Nodes/tree_00", "Art/Nodes/tree_01", "Art/Nodes/tree_02"])
    make_node("Rock", 1, 80, 0.30, ["Art/Nodes/rock_00", "Art/Nodes/rock_01", "Art/Nodes/rock_02"])
    make_node("Ore", 2, 40, 0.26, ["Art/Nodes/ore_amber", "Art/Nodes/ore_blue"])
    make_node("Altar", 3, 1, 0.45, ["Art/Nodes/altar_placeholder"])
    make_config()
    make_scene()
    make_project_settings()
    for path in sorted(ASSETS.rglob("*")):
        if path.is_file() and path.suffix in {".cs", ".asset", ".unity", ".png"}:
            write_meta(path)
    print("Created Unity data assets, scene, project settings, and metadata")


if __name__ == "__main__":
    main()
