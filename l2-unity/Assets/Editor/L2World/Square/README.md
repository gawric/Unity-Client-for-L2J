# L2 World Square: UNR → JSON → Unity

Сервис собирает один квадрат Lineage II High Elf из файлов, которые записал `savemap.square.Square` в L2Unpacker. Идентификатор карты совпадает с именем UNR без `.unr` и без суффикса `_Classic`: `Lobby01_Classic.unr` → `Lobby01`, `19_20_Classic.unr` → `19_20`.

Главный класс — `L2SquareBuilder`. Он не читает UNR напрямую: входом является `Assets/Resources/Data/Maps/<id>/square.json`, выходом — `Assets/Resources/Scenes/<id>.unity`.

## Контракт для AI и безопасный рабочий цикл

Канонические C#-, shader-файлы и эта инструкция находятся в `<workspace>/unity`; `tools/Export-Map.ps1` синхронизирует их в реальный Unity-проект и аналогично обновляет L2Unpacker из `<workspace>/reference/L2unpacker`. Не редактируйте только синхронизируемую копию: следующий запуск может перезаписать её канонической версией. Правильный цикл: **изменить канонический обработчик → экспортировать карту через `Export-Map.ps1` → проверить лог и созданные assets → визуально сравнить с оригинальным клиентом**.

Генератор не должен «чинить» отсутствующие данные догадками. FBX, PNG, material table, USX-вершины и маски должны соответствовать входному JSON; несовпадение обычно является ошибкой сборки. Исключения допустимы только как явно обозначенные compatibility fallback с записью в лог/отчёт. Нормальные материалы, деревья, вода, alpha-декали и BSP-lighting выбираются по данным UNR и material table, а не по названию карты или предположению «пещера/улица».

`L2SquareBuilder` — генератор всей сцены, а не редактор отдельных ручных объектов. При повторной сборке он удаляет корни, не перечисленные в `build.json.preserve`; сгенерированные `.unity`, `.asset` и `.mat` нельзя считать ручным источником истины. Экспорт и параметры эффектов описаны в README L2Unpacker; их новое подключение к Unity здесь намеренно не рассматривается.

## Быстрый полный перенос

Из Windows PowerShell 5.1 или новее. Путь `<workspace>` — каталог, в котором лежат `tools/Export-Map.ps1`, `reference/L2unpacker` и `unity`.

```powershell
$workspace = "C:\Users\hh-soft\Documents\kimi\tasks\2026-11-15\02-33-50-bd8449c0"
$jdk = "C:\Program Files\BellSoft\LibericaJDK-17"

# Обычная полная сборка карты.
powershell -ExecutionPolicy Bypass -File "$workspace\tools\Export-Map.ps1" `
  -MapId 19_21 -SkipEffects -JavaHome $jdk

# Только JSON и ресурсы без запуска Unity; эффекты при этом экспортируются.
powershell -ExecutionPolicy Bypass -File "$workspace\tools\Export-Map.ps1" `
  -MapId 20_18 -SkipUnityBuild -JavaHome $jdk

# Подтверждённые исключения существующих карт.
powershell -ExecutionPolicy Bypass -File "$workspace\tools\Export-Map.ps1" `
  -MapId Lobby01 -SkipEffects -AllowStaticMaterialFallback -JavaHome $jdk

powershell -ExecutionPolicy Bypass -File "$workspace\tools\Export-Map.ps1" `
  -MapId 19_20 -SkipEffects -JavaHome $jdk
```

По умолчанию UNR берётся из `<ClientRoot>/Maps/<MapId>_Classic.unr`. Другой файл задаётся явно:

```powershell
powershell -ExecutionPolicy Bypass -File "$workspace\tools\Export-Map.ps1" `
  -MapId Lobby01 -MapFile "D:\maps\Lobby01_Classic.unr" -SkipEffects -AllowStaticMaterialFallback -JavaHome $jdk
```

Скрипт обновляет копии сервисных исходников в реальных L2Unpacker и Unity, сохраняя первоначальные версии в `<workspace>/analysis/<MapId>-backup`. Данные клиента он не изменяет.

Полезные параметры:

| Параметр | Назначение |
|---|---|
| `-SkipEffects` | Не разбирать Emitter и не добавлять часть `effects` в manifest. Нужен для `19_20`, если версии defaults в `system` не совпадают с картой. |
| `-SkipUnityBuild` | Экспортировать JSON, FBX, материалы и PNG, но не запускать Unity. |
| `-AllowStaticMaterialFallback` | Явно разрешить статический Diffuse fallback для составных BSP/Terrain-материалов, у которых UModel не создаёт одноимённый PNG. Каждый случай записывается в отчёт; это не точный перенос анимации и дополнительных входов. Без флага такой материал остаётся ошибкой. |
| `-MapFile <path>` | Явный путь к UNR вместо стандартного имени в `Maps`. |
| `-JavaHome <jdk>` | JDK 17 или новее. По умолчанию используется Liberica JDK 17 по пути из команды выше. |
| `-UnityProject <path>` | Корень Unity-проекта, в котором есть `Assets`. |
| `-L2Unpacker <path>` | Корень L2Unpacker с `engine/build/libs/L2Engine.jar`. |
| `-ClientRoot <path>` | Корень клиента с `Maps`, `Textures`, `SysTextures`, `StaticMeshes` и `system`. |
| `-DefaultTexturePackage <name>` | Только подтверждённый fallback для BSP-треугольника без пакета. Для `20_18` это `sylen_temple_t`; для других карт чужой пакет не подставляется. |

Логи: `<workspace>/analysis/<MapId>-export.log` и `<MapId>-unity.log`. Промежуточные USX/UTX, PSKX и FBX каждой карты имеют собственный `CacheId=<MapId>` и не перезаписывают кэш `20_18`.

## Только Unity-сборка

Если JSON и ресурсы уже перенесены, а канонические C#-файлы уже синхронизированы:

```powershell
$unityProject = "C:\unity\l2 client\l2-git-interlude\Unity-Client-for-L2J\l2-unity"
$unityExe = "C:\Program Files\Unity\Hub\Editor\6000.0.68f1\Editor\Unity.exe"

& $unityExe -batchmode -projectPath $unityProject `
  -executeMethod L2SquareBuilder.BuildFromArgs -l2Map 19_21 `
  -logFile "$workspace\analysis\19_21-unity.log" -quit
```

Этот режим не читает UNR заново, не экспортирует ресурсы и не копирует файлы из `<workspace>/unity`. После изменения канонических исходников сначала используйте `Export-Map.ps1`.

`Build20_18()` и пункт меню `Tools/L2 World/Build square 20_18` сохранены для совместимости. Для новых карт отдельный C# entry point создавать не нужно.

## Что делает PowerShell-конвейер

1. Компилирует `savemap.square.Square` и зависимости JDK 17+.
2. Экспортирует UNR в `Assets/Resources/Data/Maps/<MapId>`.
3. Проверяет `square.json` и соответствие его `id` параметру `MapId`.
4. Для каждого `tree && sunAffect && instanceRef>0` проверяет ненулевую маску и ровно восемь слотов; деревья без instance учитывает отдельно. Нулевое количество деревьев допустимо.
5. Через UModel и Blender переносит каждый уникальный StaticMesh в `Assets/Resources/Data/StaticMeshes/<package>/<assetMesh>.fbx`.
6. Читает исходные материалы USX, разрешает `Diffuse`, экспортирует PNG, выполняет UModel `-dump` и пишет `static-mesh-materials.json` формата 3 с `fbxSourceSlots[]`, water/alpha-режимами и флагами поверхности.
7. Экспортирует все PNG, referenced в BSP и Terrain, включая `AlphaMap`. UTX ищется в `Textures`, затем в `SysTextures`.
8. Копирует C# и шейдеры в Unity-проект и вызывает `L2SquareBuilder.BuildFromArgs`.
9. Требует в Unity-логе `Square <MapId> built`, фактическое число проверенных деревьев, `Sun masks applied=... failed=0` при наличии масок и подтверждение всех восьми исходных TerrainShadows-слотов при наличии этой части.

Отсутствующий FBX, PNG, material table или несовпавшее число слотов FBX и `fbxSourceSlots[]` является ошибкой, а не поводом подставить розовый/стандартный материал. Для старого формата 1 без `fbxSourceSlots[]` по-прежнему требуется полное совпадение с исходным `slots[]`.

Если часть `staticMeshSunMasks` присутствует, общий PowerShell-конвейер дополнительно требует в Unity-логе `Sun masks applied=... failed=0`. Строка `Square <MapId> built` сама по себе больше не считается достаточным подтверждением переноса масок.

### Полные имена и ресурсы StaticMesh

В `static-meshes.json` у актёра три имени с разными ролями:

- `sourceMesh` — исходное полное имя `пакет.группа.меш`; связывает актёра с исходными вершинами и local colors;
- `mesh` — короткое имя; сохраняется как имя экземпляра в сцене, чтобы сопоставление актёров масок не менялось;
- `assetMesh` — уникальное имя ресурса FBX и ключа в `static-mesh-materials.json`.

Обычно `assetMesh=mesh`. Если UModel столкнулся бы с одинаковыми короткими именами в разных группах USX, `StaticMeshAliases.java` назначает всем конфликтующим объектам имена `Group__Mesh`, например `H_Wares__O_HomeLamp01`, и записывает соответствие в `static-mesh-assets.json`. Это не переименование исходного клиента: обработчик изменяет только временную декодированную USX в `analysis/full-<MapId>-staticmesh-packages`, дописывая таблицы имён и экспортов без перемещения тел объектов. Общий сценарий передаёт `-JavaHome` обоим StaticMesh-экспортёрам.

Для vertex colors используется `sourceMesh`; база масок отдельно хранит исходное полное имя меша. Alias применяется только к ресурсу и материалам. Один исходный vertex index может быть выбран повторно для совпадающих позиций, разделённых в FBX по нормали/UV; жадной однозначности индексов больше нет. Позиционная сетка `0.0005` м, максимальная ошибка позиции `0.002` м и выбор кандидата по нормали/UV не изменены.

## Входной контракт Unity

`square.json` содержит `format`, `id`, `uuPerMeter` и упорядоченный `parts[]`. Каждая строка имеет `kind`, `file`, а для масок ещё `vertices`.

| `kind` | Обработчик | Результат в сцене |
|---|---|---|
| `bspWalls` | `L2SquareMesh.PlaceTriangles` | `CastleBsp`, сохранённые Beast-lightmaps и UV2 |
| `floors` | `L2SquareMesh.PlaceTriangles` | `CastleFloors`, сохранённые Beast-lightmaps и UV2 |
| `zoneEnvironments` | `L2SquareZones.Place` | `ZoneEnvironments` с исходными `ZoneInfo` и BSP-деревом для выбора зоны камеры |
| `staticMeshes` | `L2SquareActors` | Экземпляры FBX с исходными слотами материалов и lighting data |
| `staticMeshSunMasks` | `L2SquareSunMasks` | `TEXCOORD3` в отдельной копии меша с восемью битами солнца на вершину |
| `terrain` | `L2SquareTerrain` | `Ground`, геометрия G16 и отверстия по `QuadVisibilityBitmap` |
| `terrainLayers` | `L2SquareTerrainLayers` | `Ground.mat`, diffuse-слои и AlphaMap |
| `terrainShadows` | `L2SquareTerrainShadows` | `TerrainShadows.asset`, восемь исходных слотов теней на земле |
| `lights` | `L2SquareLights` | `UNR Lights` с исходными параметрами; Unity Light отключён, чтобы не посчитать свет дважды |
| `effects` | `L2SquareEffects` | Существующий адаптер; новое подключение эффектов в этом руководстве не описывается |

Неизвестный `kind` вызывает предупреждение. Отсутствующий файл известной части — ошибку. Порядок `parts[]` является частью контракта: например, StaticMesh размещаются до `staticMeshSunMasks`, а Terrain создаётся до слоёв и теней. Не сортируйте части по имени.

Необязательный `build.json` рядом с manifest задаёт `preserve` и настройки частей: `objectName`, `layer`, `texturePackage`, `materialDir`, `twoSided`, `selfAmbientByte`, `packages`, `min`, `max`. Для `staticMeshes`, `packages` ограничивает исходные USX-пакеты, а `min/max` фильтруют исходный Unreal `Location` в UU, а не Unity-метры.

```json
{
  "preserve": ["ManualRoot"],
  "parts": [
    {
      "kind": "staticMeshes",
      "objectName": "StaticMeshes",
      "layer": "StaticMesh",
      "packages": ["GL_CV_S"]
    }
  ]
}
```

Если `build.json` отсутствует, используются стандартные имена и слои, а `preserve` пуст. Не добавляйте в него настройки, которые обработчик конкретного `kind` не читает.

**Внимание:** при повторной сборке `L2SquareBuilder` удаляет корни сцены, не перечисленные в `build.json.preserve`. Не храните ручные изменения в генерируемой сцене без этого списка.

`L2SquareTerrain` создаёт `Ground` сам, если сцена новая. Старая резервная сцена для нового `MapId` не нужна.

При первой batch-сборке новая сцена создаётся в режиме `Single`: Unity не разрешает additive-режим поверх несохранённой Untitled-сцены, с которой запускается `-executeMethod`. В интерактивном редакторе используется `Additive`, поэтому открытые пользовательские сцены не заменяются. Созданная сцена сразу сохраняется по целевому пути, а отсутствующий каталог `Assets/Resources/Scenes` создаётся заранее; после повторного сохранения результата batch-процесс просто завершается, не закрывая единственную сцену. Ошибка сохранения прерывает сборку и не позволяет выдать её за успешную.

## Координаты, повороты и FBX

Масштаб: `1 м = 52.5 UU`.

```text
Unity position = (Unreal.Y, Unreal.Z, Unreal.X) / 52.5

pitch = -360 * uePitch / 65536
yaw   = +360 * ueYaw   / 65536
roll  = -360 * ueRoll  / 65536

scale = (drawScale * scaleY, drawScale * scaleZ, drawScale * scaleX)
```

BSP exporter уже записывает вершины в Unity-метрах. Акторы конвертирует `L2SquareActors`.

Мировой StaticMesh нельзя заменять прямым импортом PSKX: повороты и маски сломаются. Используется существующий `psk_to_fbx.py` в режиме `world`: Blender Z −90°, экспорт `axis_forward=-Z`, `axis_up=Y`; Unity ModelImporter `globalScale=0.019`, `useFileScale=0`, `bakeAxisConversion=0`. В сцену дополнительный поворот FBX не добавляется. Этот же базис используется для сопоставления исходных USX-вершин с Unity Mesh.

## Материалы и освещение

| Поверхность | Шейдер/данные | Когда применяется |
|---|---|---|
| World BSP стены и полы | `L2/World/BspLightmapModulate2X` + `L2BspLightmapVariants` | Для `levelModel` с `lighting=savedBeastBsp`; diffuse × сохранённый Beast-lightmap × 2, unlit без умножения на lightmap. Все восемь исходных трёхчасовых atlas variants переносятся; слот выбирается по `WorldClock` как `floor(hour / 3 + 0.5) % 8`. URP/Lit не используется как fallback. |
| Обычный StaticMesh | `L2/World/StaticMeshModulate2X` | Для не-деревьев. Наружное солнце применяется только при `bSunAffect`; для внутреннего актора используются сгенерированные local vertex colors. |
| Alpha-декаль StaticMesh | Тот же `L2/World/StaticMeshModulate2X`, `SrcAlpha/OneMinusSrcAlpha`, `ZWrite Off` | Для прямого материала `Texture` с исходными `bAlphaTexture=true`, `bMasked=false`: RGB сохраняет обычный Modulate2X и lighting актора, alpha берётся из текстуры. `bTwoSided` управляет Cull. Это не alpha-cutout и не непрозрачный quad; например, все 86 `GL_C_Bottom10_Break` на `19_21` остаются на исходных transform, но их `GL_CV_floor10_Break` отображается как прозрачная декаль разрушенного пола. При `bMasked=true` вместо blending включается `_AlphaClip` с cutoff 0.5. |
| Вода StaticMesh | `L2/World/WaterModulate2X` | Для подтверждённой цепочки `Shader → TexPanner → Texture`: UV движутся по исходным Yaw/PanRate, alpha берётся из ConstantColor, а Color0 и маски солнца — из актора. Это режим уже существующего шейдера воды из `16_24`, не статический Diffuse fallback. Перед назначением материала строка `L2_WATER_UV` сравнивает USX UV с FBX: при доказанном `Vfbx=1-Vusx` инвертируется только `panV`. При отсутствии сопоставления остаётся предупреждение, а не выдуманный результат. Многоступенчатые Combiner и Specular-ветка Orbis этим режимом пока не воспроизводятся. |
| Ствол/не-лист дерева | `L2/World/TreeModulate2X` | Для `renderKind=tree`, если исходное имя материала не содержит `leaf`. |
| Листва | `L2/World/TreeLeafModulate2X` | Для дерева, если исходное имя материала содержит `leaf`. |
| Terrain | `L2/World/TerrainBaseModulate2X` | До одиннадцати слоёв: слой 0 непрозрачная основа, слои 1–10 смешиваются своими AlphaMap. Неподдерживаемый индекс вызывает ошибку, а не пропускается. |

Если в редакторе или batch-сцене `WorldClock` ещё отсутствует, `L2BspLightmapVariants` использует 17:00 — тот же начальный час, который задаёт `WorldClock.EnsurePersistent()`. После появления часов выбор автоматически следует за ними.

Правило «снаружи/внутри» не угадывается по названию карты или координатам. Оно берётся из UNR: BSP использует saved lightmap, StaticMesh — `bSunAffect`, local-light records и vertex colors. Подземное помещение не должно автоматически получать изменение цвета от наружного Sun.

Для StaticMesh экспортёр читает `Region.Zone`, `AmbientVector` и `AmbientGlow`: `selfAmbientColor = floor(clamp01(AmbientVector + AmbientGlow / 255) * 255)`. При пересчёте local-light colors каждый RGB-канал добавляется отдельно после `>> 1`; солнечный актор получает нулевой self-ambient. Старые JSON без этих полей по-прежнему используют скаляр `build.json.selfAmbientByte`, а `AmbientGlow=255` не запекается как константа.

`zone-environments.json` хранит слоты `LevelInfo`/`ZoneInfo`/`SkyZoneInfo`, плоскости и front/back-связи исходного world BSP. `L2ZoneEnvironment` ищет зону камеры по координатам `(unity.z, unity.x, unity.y) * uu`. Только зона с `bDistanceFog=true`, `bTerrainZone=false`, собственным сериализованным `DistanceFogColor` и `End > Start` заменяет глобальный TimeEnv-туман. Используются `_L2FogColor`, `_L2FogEnd=End/uu` и `_L2FogScale=uu/(End-Start)`; при выходе из такой зоны восстанавливается наружный TimeEnv-туман. Отдельный прозрачный mesh или материал смога не создаётся.

`sunAffectSerialized=false` означает пропущенное в UNR свойство, а не доказанный `false`; источник дополнительно записан в `sunAffectSource`. Для явного `bSunAffect=true` без `StaticMeshInstance` шейдер использует no-instance ветку `(ambient >> 1) + trunc(sun * 32)`, без пустой солнечной маски. Если instance и local-light данных нет, а native default неизвестен, сборщик пишет предупреждение и включает `_L2UnlitFallback`: `Color0=0.5` сохраняет albedo под Modulate2X, без выдуманного sun/self-light. Это compatibility fallback, а не доказанный parity с оригиналом. Для остальных акторов отсутствие необходимых local colors остаётся ошибкой.

Отдельный случай — согласованный instance без единой local-light записи и с omitted `bSunAffect`: у `19_21` это только `StaticMeshActor725` (`GL_C_Bottom10_Break`, 4 вершины, нулевые Color0). Ни UNR, ни tagged defaults `StaticMeshActor` не задают значение этого свойства. Актор получает тот же явно обозначенный `_L2UnlitFallback`, а не предполагаемый sun/no-sun branch. Это разрешено только при пустом `localLights`; если записи есть, но remap или пересчёт не удался, сборка по-прежнему завершается ошибкой.

Перед использованием instance сборщик проверяет нативный контракт `sub_20960150`: `instance.colorCount` должен совпасть с `UStaticMesh.vertexCount`, а длина local-light маски — с `ceil(vertexCount/8)`. Несовпадение означает устаревший кэш, а не другой порядок вершин: цвета и маски не сдвигаются и не растягиваются. Совместимый указатель очищается, солнечная маска отклоняется и учитывается как `rejected`. При явном `bSunAffect=true` дальше оригинальный main pass проверяет не очищенный validated pointer, а исходный `actor+0x268`: для обычного не-billboard StaticMesh выбирается `GetStaticMeshAmbientColor >> 1`. Эта ветка перенесена как `_L2RejectedSunInstance`; `_L2UnlitFallback=0.5` для неё больше не используется. Для omitted/не-sun и непроверенных render modes сохраняется явный compatibility fallback. На `19_21` несовпадение есть у 18 акторов, в том числе `StaticMeshActor1` с потоками 488 ↔ 473; на `18_14` — у восьми, включая `StaticMeshActor16/Orc_Agit_obj01` с 338 ↔ 1082. У остальных акторов согласованные потоки пересчитываются обычным путём.

Материалы FBX привязываются по **индексу исходного слота**, а не по имени `material_N`. `static-mesh-materials.json` формата 3 хранит исходный `package`, `mesh`, неизменённый `slots[]`, тип материала и разрешённый `Diffuse`. Для прямого `Texture` дополнительно сохраняются доказанные UModel dump флаги поверхности: `renderKind=staticMeshAlpha` при `bAlphaTexture && !bMasked`, исходный `twoSided`, `zWrite=false`, а также `alphaClip` и `alphaCutoff` для masked-режима. Поле `fbxSourceSlots[]` задаёт отображение «компактный слот FBX → исходный слот USX» по реально использованным `MatIndex` в PSKX `FACE`: Blender не экспортирует материалы без граней, поэтому число слотов FBX и USX может различаться. Число слотов FBX должно совпасть с `fbxSourceSlots[]`; индексы проверяются на диапазон и дубликаты. Blender-конвертер создаёт отдельный material на каждый исходный слот даже при одинаковых именах; повторное использование материала по имени недопустимо, потому что оно схлопывает submesh. Хэш конвертера в `<OutputRoot>/.l2-converter-<MapId>.sha256` автоматически вызывает однократную пересборку старых FBX отдельно для каждой карты и каждого каталога вывода: тестовый OutputRoot не подтверждает актуальность основных FBX; общий fingerprint всего `StaticMeshes` не используется.

Пакет материала определяется по фактической загрузке UModel `Loading … from package …`, включая случаи, когда UTX уже есть и missing-package warning отсутствует. Так учитывается объединение legacy-ссылок в High Elf: например, `Speaking_Town_T.O_chain_L01` фактически экспортируется из `V_Obj_T.utx`. Полная ссылка из `.props.txt` используется только если записи загрузки нет.

### Corona-ореолы Engine.Light

`bCorona=true` описывает не дополнительный источник освещения, а видимый текстурный quad поверх уже запечённого света. `SquareLights.java` читает свойства через общий `UnrPropertyReader` и сохраняет в каждой строке `lights.json`:

- `corona`, `coronaSkin` и отдельный `coronaColor`;
- `drawScale`, `drawScale3D`, `minCoronaSize`, `maxCoronaSize`;
- `coronaRotation`, `coronaRotationOffset`, `scaleGlow`, `useOwnFinalBlend`.

`Skins[0]` разрешается из object-reference массива в полное имя `пакет.текстура`. Например, `Light100` на `20_18` содержит `coronaSkin="Oren_DEV_T.DE_effect03"`, а PNG загружается из `Assets/Resources/Data/Textures/Oren_DEV_T/DE_effect03.png`. Отсутствие такой текстуры или шейдера является ошибкой сборки, а не поводом пропустить ореол.

`L2SquareLights` оставляет все `UnityEngine.Light` отключёнными и для каждого Corona с непустым skin создаёт дочерний объект `Corona` с общим quad, материалом и runtime-компонентом `L2MapCorona`. Материалы кэшируются по исходному skin в `Materials/Coronas`, quad сохраняется как `Meshes/CoronaQuad.asset`. В логе должны одновременно присутствовать `lights=<фактическое число>`, `enabled=0`, `coronas=<фактическое число>` и `dynamicContribution=0`.

Цвет не равен обычному `color` источника. Corona использует **unscaled** Unreal HSV: сначала вычисляется кусочная Hue-база, затем `rgb = hue + (LightSaturation / 255) * (1 - hue)`. `LightBrightness`, gain обычного `HighElfLightColor.plane()` и Modulate2X к ореолу не применяются. Для `Light100` (`LightHue=149`, `LightSaturation=170`) получается `(0.6666667, 0.7490196, 0.9176471)`, что совпадает с vertex color исходного High Elf-захвата.

Для квадратного ореола `L2MapCorona` поворачивает quad к текущей камере и каждый кадр вычисляет половины его сторон в UU:

```text
distanceFactor = clamp(distanceUE / 1000, 0.01, 10)
radiusX = clamp(drawScale * drawScale3D.X * distanceFactor * 512, minCoronaSize, maxCoronaSize)
radiusY = clamp(drawScale * drawScale3D.Y * distanceFactor * 512, minCoronaSize, maxCoronaSize)
Unity localScale = (radiusX / 52.5, radiusY / 52.5, 1)
```

Вершины quad имеют локальные координаты `(-1,-1)…(1,1)`, поэтому `radiusX/Y` — именно половины сторон, а не полная ширина. Шейдер `L2/World/Corona` выполняет `texture.rgb * coronaColor.rgb * fade`, использует `Blend One One`, `ZWrite Off`, `ZTest Always`, `Cull Off`, отключает туман и тени. Дальность ограничивается экспортированным `radius = 25 * (LightRadius + 1)`; при исходном `LightRadius=0` ограничения нет. Яркость меняется плавно через `ScaleGlow` и `Delta=min(1, 3*dt)`; цвет и fade передаются через `MaterialPropertyBlock`, без создания материала каждый кадр.

`L2MapCorona` переносит исходный `FCoronaRender::IsOccluded`: луч от камеры к `Light.Location` проверяет мировые коллайдеры и Pawn-слои, игнорирует triggers и повторно использует результат случайные 0.33–0.66 с. Маску явно назначает генератор; для сцен старого формата тот же набор слоёв вычисляется при включении компонента. Перекрытый ореол плавно гаснет по общему `ScaleGlow`-циклу, а не отключается мгновенно. `ZTest Always` сохранён, потому что глубину большого billboard нельзя подменять проверкой центра. Полный render-`MeshCollider` может отличаться от исходного StaticMesh collision: если конкретный светильник закрывает собственный ореол, такой случай требует отдельной проверки геометрии, без произвольного epsilon. `UseOwnFinalBlend` экспортируется для полноты данных, но специальные пользовательские FinalBlend ещё не подключаются; на всех 31 Corona карты `20_18` этот флаг отсутствует и используется стандартный additive `FB_Translucent`.

## Деревья и маски солнца

Маска — восемь битов на исходную USX-вершину из `ActorStaticLight`, а не массив из 16 записей. `L2SquareSunMasks` сопоставляет исходные вершины с FBX по позиции, нормали и UV и записывает восемь бит в `TEXCOORD3` отдельной копии меша конкретного actor. Дополнительный vertex stream не используется: контрольный RenderDoc показал, что после prefab/runtime-замен он может не попасть в фактический DrawCall даже при правильной ссылке в сохранённой сцене.

Если хотя бы один `tree && sunAffect && instanceRef > 0` не получил маску, сборка завершается ошибкой. Дерево без `StaticMeshInstance` использует уже реализованную no-instance ветку солнечного освещения: оригинального `ActorStaticLight` у него нет, поэтому пустую или заимствованную маску не создаём. Такие акторы отдельно учитываются в логе `noInstance`. Проверка динамическая: `Lobby01` может иметь 0 деревьев с масками, `19_20` — другое число; константы вроде 148 в общем конвейере запрещены.

### Тени деревьев на земле

Это отдельные данные, не `staticMeshSunMasks`. Последние управляют солнечной яркостью вершин самого дерева, а часть `terrainShadows` переносит тени, которые деревья и другие объекты отбрасывают **на ландшафт**. Обычные Unity-тени для этой цели не включаются.

`L2SquareTerrainShadows` читает исходный `terrain-shadows.bin` (`L2IG`, восемь слотов), создаёт `TerrainShadows.asset` (`Texture2DArray`, point/clamp, без mipmaps) и привязывает его к `Ground.mat`. Origin и шаг в UU берутся из `HeightmapToWorld` конкретной карты, а не из зашитых координат `16_24` или `17_25`. `L2TerrainCommon.hlsl` выбирает два временных слота по тем же глобальным часам `_L2StaticMeshMaskSlot0/1/Blend`, что и маски StaticMesh, и смешивает исходные intensity-байты. `L2TerrainLayerStack` копирует тот же массив в overlay-материалы, поэтому тень одинаково попадает на основу, траву и остальные покрытия.

В Unity-логе подтверждением является `Terrain shadows slots=8 grid=257 ...`, с фактическими `valid`, `zero`, `changing` и `originUE`. Успешная запись `Tree sun masks validated=...` сама по себе перенос теней на землю не подтверждает.

## Terrain PNG

`TerrainLayers.java` разрешает `Shader`/modifier-ссылки через `BspSurface.textureMapping` и записывает пути `Assets/Resources/Data/Textures/<package>/<name>.png` уже к diffuse-битмапам; он не создаёт PNG. `Export-SquareTextures.ps1` собирает оба набора ссылок:

- `layers[].texture` — diffuse;
- `layers[].mask` — AlphaMap для слоёв 1–10; слой 0 маски не использует.

Маски импортируются без mipmaps и сжатия. Нельзя считать warning Java об отсутствующем PNG окончательным успехом: PowerShell повторно проверяет каждый referenced файл до запуска Unity. Отчёт `<workspace>/analysis/<MapId>-square-texture-validation.json` содержит все ссылки и `staticMaterialFallbackCount` с деталями `materialFallbacks`.

## Проверка после изменения генератора

1. Убедитесь, что `analysis/<MapId>-export.log` дошёл до `square=<MapId>` и не содержит Java-исключения. Ошибка компиляции вроде `cannot access Part` или `package savemap.unr does not exist` обычно означает ручную неполную компиляцию; используйте общий сценарий с полным `-sourcepath`.
2. Проверьте `analysis/<MapId>-unity.log`: обязательны `Square <MapId> built`, ожидаемое динамическое число деревьев, `failed=0` у солнечных масок и строка TerrainShadows, если часть есть. Отдельно ищите `error CS`, `Shader error in` и `Scripts have compiler errors`.
3. Сверьте counts не с константой другой карты, а с новым UNR/JSON: actors, submeshes, восемь sun slots, восемь BSP variants, TerrainShadows grid/valid/changing. Числа 148 деревьев `20_18` или 86 alpha-декалей `19_21` — регрессионные примеры, не универсальные требования.
4. При изменении материалов проверяйте сохранённый `.mat` и ссылки GUID в `.unity`, а не только отсутствие розового шейдера в редакторе. Для alpha-декали должны совпасть исходные surface flags, blend/queue/ZWrite и неизменный actor transform.
5. Откройте сцену и визуально сравните её с клиентом при одинаковом времени суток. Успешный exit code подтверждает сборку, но не доказывает цветовой или геометрический parity.

## Ограничения

- `--skip-effects` пропускает только часть `effects`; проверки версий `Core.u`/`Engine.u` глобально не ослабляются. Для `19_20_Classic.unr` обнаружена версия карты 132/40 при defaults 133/40, поэтому проверка геометрии выполняется без эффектов.
- `Lobby01` содержит `Tower_Of_God_T/tTog_FabricA_Mask_Com`: `CO_Multiply`, TexPanner, TexOscillator и MaterialSequence. При `-AllowStaticMaterialFallback` используется только статический UModel Diffuse `tTog_FX_Aa`; вторая входная ветка, UV-преобразования и анимация не запекаются. Это явно отмеченный fallback, а не эквивалент оригинального материала.
- Ковёр травы этим статическим экспортом пока не воспроизводится. Runtime-переключение восьми BSP lightmap variants реализовано через `L2BspLightmapVariants`; визуальное parity каждого временного слота и ZoneInfo-тумана всё ещё требует сравнения с оригинальным клиентом.
- Успешный batch-лог подтверждает полноту ресурсов и построение сцены, но не заменяет визуальное сравнение с оригинальным клиентом.

## Добавление новой части

1. В L2Unpacker создать `Part`, добавить его в `Catalog.parts()` и записать `Manifest`.
2. Экспортировать все ресурсы этой части; JSON не должен ссылаться на несуществующие PNG/FBX.
3. В Unity создать обработчик и добавить `case` в `L2SquareBuilder.Dispatch`.
4. Если порядок важен, сохранить его в `Catalog.parts()`: например, StaticMesh размещаются до переноса их масок.
5. Проверить полный экспорт, batch-сборку и визуально сравнить результат с клиентом.
