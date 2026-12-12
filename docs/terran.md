# Изменения и код Event Horizon Terran

Модификация расширяет исследование планет и астероидных поясов. Здесь описано, что видно в игре и в каких файлах искать генерацию, отрисовку и размещение объектов.

## Земные планеты

В исследовании встречаются материковый, островной и зимний ландшафты. Сид задаёт вариант карты и палитру лесов, лугов, камней и воды. На суше есть пологие холмы, каменистые участки, расчистки и переходы между грунтом и травой. Берег острова переходит в отмель, а у рек есть читаемая кромка воды.

`TerranMapGenerator.GenerateForExploration` выбирает ландшафт и собирает карту. Разметка поверхности хранится в `SurfaceZones`, вода в `WaterMask`, растительность в `VegetationMask`. При входе на планету `PlanetBackground` передаёт данные в материал поверхности. Шейдер смешивает бесшовные текстуры леса и грунта с учётом этих масок, сезона и рельефа. [Генератор карты](../Assets/TerranBiomes/Procedural/TerranMapGenerator.cs), [генератор русел](../Assets/TerranBiomes/Procedural/TerranRiverMapGenerator.cs), [палитры по сиду](../Assets/TerranBiomes/Procedural/TerranStatePalette.cs), [подготовка фона](../Assets/Scripts/Combat/Background/PlanetBackground.cs), [шейдер ландшафта](../Assets/TerranBiomes/Shaders/TerranProceduralBackground.shader).

## Цели исследования и ресурсы

Если цель попадает в воду или магму, она переносится на ближайшую доступную сухую площадку с тем же ID и добычей. При повторном вылете завершённые цели участвуют в резервировании места, поэтому сбор ресурсов сам по себе не сдвигает оставшиеся объекты.

`ExplorationData` определяет типы целей и добычу. `ExplorationSceneManager` распределяет цели по сетке, а `TerranObjectivePlacement` подбирает площадки. Он проверяет площадку целиком по маске и учитывает место, занятое соседними целями. На лавовых поверхностях сначала резервируются подходящие участки исходной сетки. [Данные исследования](../Assets/Scripts/Domain/Exploration/ExplorationData.cs), [планирование вылета](../Assets/Scripts/Combat/Manager/ExplorationSceneManager.cs), [поиск сухих площадок](../Assets/TerranBiomes/Procedural/TerranObjectivePlacement.cs).

Внешний вид залежей на земных планетах подстраивается под грунт и снег. Обычные минералы видны в породе, редкие выделяются пульсирующими прожилками. Для замены модели существующей цели используется `PlanetObjectiveVisualProfile`. Профиль выбирается по типу и сиду планеты, либо применяется ко всем вулканическим поверхностям. Вариант модели зависит от сида цели. [Залежи](../Assets/TerranBiomes/Shaders/TerranMinerals.cginc), [редкие минералы](../Assets/TerranBiomes/Shaders/TerranRareMinerals.cginc), [профиль моделей](../Assets/Scripts/Combat/Background/PlanetObjectiveVisualProfile.cs), [регистрация профилей в сцене](../Assets/Scenes/ExplorationScene.unity).

## Вулканические планеты

Часть каменистых планет получает вулканическую поверхность. В карточке используется название «Вулканическая», а генератор различает лавовые разломы, океаны и остывающую корку. В океане оттенок зависит от сида. Горячие пятна медленно смещаются и затухают, пузыри схлопываются в расплаве, вдоль берега видна остывшая корка. На суше встречаются базальтовые метеориты, минеральные жерла и редкие кристаллы с пульсирующей магмой.

`VolcanicSurfaceStyle` задаёт подтип и палитру. `VolcanicSurfaceTextureBuilder` строит поверхность и маску магмы для размещения целей. Движение расплава вычисляет шейдер поверхности, профили целей связывают типы ресурсов с базальтовыми моделями. [Выбор вулканической планеты](../Assets/Scripts/Domain/Exploration/Planet.cs), [подтипы и оттенки](../Assets/TerranBiomes/Procedural/VolcanicBiome.cs), [генератор поверхности](../Assets/TerranBiomes/Procedural/VolcanicSurfaceTextureBuilder.cs), [лава и переливы](../Assets/TerranBiomes/Shaders/BarrenVolcanicSurface.shader), [кристаллы](../Assets/TerranBiomes/Shaders/VolcanicMagmaCrystal.shader).

## Серные планеты и скрытые технологии

Серные планеты образуют отдельный тип. На поверхности встречаются фумаролы, разные кратеры и серные образования, станции и обломки кораблей. Густые облака над разломами наносят коррозионный урон во время пролёта. Их размещение выбирается по сиду и учитывает старт, действующие цели, уже обследованные площадки и скрытые объекты.

На части серных планет заброшенный ретранслятор открывает скрытый научный отсек. В вулканическом варианте маяк открывает геотермальную станцию. Серный экранирующий конденсатор и геотермальный ремонтный модуль добываются при исследовании. При наличии свободных ячеек можно установить несколько экземпляров.

[Генерация серной и вулканической поверхности](../Assets/TerranBiomes/Procedural/VolcanicSurfaceTextureBuilder.cs), [коррозионные облака](../Assets/Scripts/Combat/Manager/ExplorationSceneManager.cs), [шейдер облаков](../Assets/Resources/Materials/SulfurCloud.shader), [серные исследования](../Assets/Scripts/Domain/Exploration/SulfurSurvey.cs), [вулканические исследования](../Assets/Scripts/Domain/Exploration/VolcanicSurvey.cs).

## Астероидные пояса

Из системы можно вылететь в пояс, где встречаются рудные астероиды, контейнеры и обломки кораблей. Руду выделяют прожилки. Дальние глыбы льда и слои пыли с просветами дают глубину и помогают отличить декорации от ближайших препятствий.

`ExplorationData` выбирает набор целей для `PlanetType.Asteroids`. `AsteroidView` и `BeltRockMesh` задают силуэты астероидов, а `AsteroidBeltBackdrop` создаёт фоновые слои с параллаксом и палитрой из сида. [Выбор пояса в системе](../Assets/Scripts/Legacy/Map/System/StarSystem.cs), [форма астероидов](../Assets/Modules/BattleSimulator/Scripts/Combat/Component/View/BeltRockMesh.cs), [рудные прожилки](../Assets/Resources/Materials/AsteroidOreVeins.shader), [фон и пыль](../Assets/Modules/BattleSimulator/Scripts/Combat/Component/View/AsteroidBeltBackdrop.cs).

## Планеты в системе и в бою

Вулканические планеты используют рисованный диск с отдельной маской свечения. Цвет магмы берётся из той же палитры, что и на поверхности. Для боя `CombatState` выбирает планету из системы столкновения, а `CombatManager` размещает её в мировых координатах арены через штатную фабрику фоновых объектов. При движении камеры положение планеты в кадре меняется вместе с остальной сценой.

[Выбор планеты для боя](../Assets/Scripts/GameStateMachine/States/CombatState.cs), [размещение в мире](../Assets/Scripts/Combat/Manager/CombatManager.cs), [вид боевой планеты](../Assets/Scripts/Combat/Background/CombatBackground.cs), [палитра и маски свечения](../Assets/Scripts/GameContent/PlanetSettings.cs).

## Android

В Android-конфигурации Terran используется экономика ПК-версии. Флаги `ADS_DISABLED` и `IAP_DISABLED` отключают рекламу и покупки, `NO_GPGS` отключает интеграцию Google Play Games. [Настройки проекта Unity](../ProjectSettings/ProjectSettings.asset).

### Сборка Android из тега

В отдельной копии тега `v1.12.1-terran.12` инициализируйте [публичные подмодули](../README.md#open-the-source-in-unity). В Unity Hub установите Unity 6000.0.75f1 с Android Build Support, Android SDK, NDK и OpenJDK.

Из корня проекта примените [конфигурацию, использованную для APK](builds/release-1.12.1-terran.12.patch). Она задаёт пакет `org.terranmod.eventhorizon`, код версии `112112`, ARM64 и ARMv7 и добавляет точку входа сборки.

```powershell
git apply docs/builds/release-1.12.1-terran.12.patch
& 'C:/Program Files/Unity/Hub/Editor/6000.0.75f1/Editor/Unity.exe' -batchmode -nographics -quit -projectPath (Get-Location).Path -buildTarget Android -executeMethod TerranAndroidBuild.Build -terranApk 'apk/Event_Horizon_Terran_1.12.1-terran.12.apk'
```

Для локальной сборки Unity использует ключ подписи из локальной Android-среды.
