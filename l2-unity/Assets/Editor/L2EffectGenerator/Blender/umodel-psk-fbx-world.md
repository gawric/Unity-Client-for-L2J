# UModel → PSK → Blender → Unity (мировой static mesh)

Эффекты и мир конвертируются по-разному. `blender_settings.txt` (поворот X −90 и перенос origin) относится только к эффектам. Для зданий и декора карты используется `psk_to_fbx.py` в режиме `world`.

## Команды

1. Пакет High Elf (`Lineage2Ver111`) перед UModel расшифровать: срезать 28 байт заголовка UTF-16 и XOR тела с `0xAC`.
2. UModel: `umodel_64.exe -export -psk -png -game=l2` из `C:\Users\hh-soft\Pictures\umodel_win32`.
3. Blender:

```
blender -b -P Assets/Editor/L2EffectGenerator/Blender/psk_to_fbx.py -- <mesh.pskx> <mesh.fbx> Assets/Editor/L2EffectGenerator/Blender/io_import_scene_unreal_psa_psk_280.py world
```

Режим `world`: `bScaleDown` выключен, корень не переворачивается, поворота X −90 нет, `bake_space_transform`, `axis_forward=-Z`, `axis_up=Y`, `global_scale=0.01`. В Unity у FBX `ModelImporter.globalScale = 0.019` и `useFileScale = 0`, как у остальных static mesh проекта.

## Поворот

Проверено на `sylen_temple_s.sylentemple_skin` в квадрате `20_18`. Ручной поворот объекта Unity **+90° Y** совпал с клиентом, но запекание **+90° вокруг Z Blender** в игре встало наоборот. Верный запечённый поворот — **−90° вокруг оси Z Blender** до FBX. При `axis_forward=-Z` и `axis_up=Y` храм встал на место.

Узел FBX и объект в сцене остаются с нулевым поворотом. Yaw актора берётся только из карты через `ConvertRotToUnity`.
