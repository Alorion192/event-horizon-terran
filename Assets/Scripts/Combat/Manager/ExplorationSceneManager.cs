using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Background;
using Combat.Collision;
using Combat.Domain;
using Combat.Component.Triggers;
using Combat.Component.Unit;
using Combat.Component.Unit.Classification;
using Combat.Component.View;
using Combat.Factory;
using Combat.Scene;
using Combat.Unit;
using Combat.Unit.Object;
using Economy.Products;
using Game.Exploration;
using GameStateMachine.States;
using Services.Messenger;
using GameDatabase;
using GameServices.Player;
using Services.Gui;
using Services.Resources;
using TerranBiomes.Procedural;
using UniRx;
using UnityEngine;
using UnityEngine.Assertions;
using Zenject;
using IShip = Combat.Component.Ship.IShip;

namespace Combat.Manager
{
    public class ExplorationSceneManager : ITickable, IInitializable, IDisposable
    {
        [Inject]
        private ExplorationSceneManager(
            IMessenger messenger)
        {
            _messenger = messenger;

            _messenger.AddListener<IShip>(EventType.CombatShipCreated, OnShipCreated);
            _messenger.AddListener<IShip>(EventType.CombatShipDestroyed, OnShipDestroyed);
            _messenger.AddListener(EventType.Surrender, Exit);
            _messenger.AddListener(EventType.KillAllEnemies, KillThemAll);
            _messenger.AddListener<int>(EventType.PlayerShipDocked, OnPlayerDocked);
            _messenger.AddListener<int>(EventType.PlayerShipUndocked, OnPlayerUndocked);
            _messenger.AddListener<int>(EventType.ObjectiveDestroyed, OnObjectiveDestroyed);
        }

        [Inject] private readonly IScene _scene;
        [Inject(Optional = true)] private readonly PlanetBackground _planetBackground;
        [Inject] private readonly IDatabase _database;
        [Inject] private readonly IResourceLocator _resourceLocator;
        [Inject] private readonly Gui.Combat.ShipControlsPanel _shipControlsPanel;
        [Inject] private readonly ShipFactory _shipFactory;
        [Inject] private readonly ControllerFactory _controllerFactory;
        [Inject] private readonly SpaceObjectFactory _spaceObjectFactory;
        [Inject] private readonly EffectFactory _effectFactory;
        [Inject] private readonly IGuiManager _guiManager;
        [Inject] private readonly PlayerFleet _playerFleet;
        [Inject] private readonly PlayerSkills _playerSkills;
        [Inject] private readonly ExplorationData _exploration;
        [Inject] private readonly ExitSignal.Trigger _exitTrigger;

        [Inject] private readonly Gui.Combat.ShipStatsPanel _playerStatsPanel;
        [Inject] private readonly Gui.Combat.ShipStatsPanel _enemyStatsPanel;
        [Inject] private readonly Gui.Combat.RadarPanel _radarPanel;

        private void OnShipCreated(IShip ship)
        {
            if (ship.Type.Class != UnitClass.Ship)
                return;

            switch (ship.Type.Side)
            {
                case UnitSide.Player:
                    _shipControlsPanel.Load(ship);
                    break;
                case UnitSide.Enemy:
                    _radarPanel.Add(ship);
                    break;
            }
        }

        private void OnShipDestroyed(IShip ship)
        {
            if (ship.Type.Class != UnitClass.Ship)
                return;

            if (ship.Type.Side == UnitSide.Player)
                DelayedExit();
        }

        private void OnPlayerDocked(int stationId)
        {
            Debug.Log("OnPlayerDocked - " + stationId);

            if (!_objectives.ContainsKey(stationId)) return;
            _guiManager.OpenWindow(Gui.Exploration.WindowNames.ScanningPanel, code => { if (code == WindowExitCode.Ok) OnScanCompleted(stationId); });
        }

        private void OnObjectiveDestroyed(int id)
        {
            Debug.Log("OnObjectiveDestroyed - " + id);
            OnScanCompleted(id);
        }

        private void OnPlayerUndocked(int stationId)
        {
            Debug.Log("OnPlayerUndocked - " + stationId);
        }

        private void OnScanCompleted(int stationId)
        {
            Debug.Log("OnScanCompleted- " + stationId);

            if (!_objectives.TryGetValue(stationId, out var unit))
                return;

            _objectives.Remove(stationId);
            _radarPanel.RemoveBeacon(unit);
            _exploration.Complete(stationId);

            var objective = _exploration.Objectives[stationId];
            var loot = _exploration.GetLoot(objective).ToList();
            loot.Consume();
            _guiManager.OpenWindow(Gui.Exploration.WindowNames.LootPanel, new WindowArgs(loot));

            if (_objectives.Count == 0)
                DelayedExit();
        }

        public void Tick()
        {
            _playerStatsPanel.Open(_scene.PlayerShip);

            if (_scene.EnemyShip.IsActive())
                _enemyStatsPanel.Open(_scene.EnemyShip);
            else
                _enemyStatsPanel.Close();
        }

        private void DelayedExit()
        {
            Observable.Timer(TimeSpan.FromSeconds(5)).Subscribe(_ => Exit());
        }

        private void Exit()
        {
			_scene.Clear();
			_exitTrigger.Fire();
        }

        private void KillThemAll()
        {
            foreach (var ship in _scene.Ships.Items)
                if (ship.Type.Side.IsEnemy(UnitSide.Player))
                    ship.Affect(new Impact { Effects = CollisionEffect.Destroy }, null);
        }

        public void Initialize()
        {
            CreatePlayerShip();
            _radarPanel.Initialize(_scene.Units.Items);
            BuildLevel();
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(_smallVolcanicCraterMaterial);
            UnityEngine.Object.Destroy(_largeVolcanicCraterMaterial);
        }

        private void CreatePlayerShip()
        {
            var spec = _playerFleet.ExplorationShip.CreateBuilder().ApplyPlayerSkills(_playerSkills).Build(_database.ShipSettings);
            var ship = _shipFactory.CreatePlayerShip(spec, Vector2.zero, new System.Random().Next(360));

            _shipControlsPanel.Load(ship);
        }

        private void BuildLevel()
        {
            var ecosystem = _planetBackground?.TerranEcosystem;
            if (ecosystem.HasValue)
                _craterEdgeShader = Resources.Load<Shader>("Materials/TerranCraterEdge");
            if (ecosystem == TerranEcosystemState.Winter)
                _meteoriteSnowShader = Resources.Load<Shader>("Materials/TerranMeteoriteSnow");
            if (_exploration.IsAsteroidBelt)
                _asteroidBeltRockShader = Resources.Load<Shader>("Materials/AsteroidOreVeins");

            var groundSites = _planetBackground != null && _planetBackground.SupportsGroundSites
                ? new List<TerranGroundSite>()
                : null;
            var mineralSites = _planetBackground?.SupportsMineralSites == true && _planetBackground.ObjectiveVisuals == null
                ? new List<TerranMineralSite>()
                : null;
            var plans = CreateObjectives(_exploration.Seed + 1, groundSites, mineralSites);
            CreateEnemies(_exploration.Seed + 2);
            if (_exploration.IsAsteroidBelt)
                CreateAsteroidBelt(_exploration.Seed + 3, plans);
            else
                CreateEnvironment(_exploration.Seed + 3);

            if (groundSites != null && _planetBackground.SetGroundSites(groundSites, mineralSites))
            {
                foreach (var mineral in mineralSites)
                    HideGroundedMineralRenderers(_objectives[mineral.Id]);
            }
        }

        private void CreateEnemies(int seed)
        {
            var random = new System.Random(seed);
            foreach (var enemy in _exploration.EnemyShips)
            {
                var position = Vector2.zero;
                while (position.SqrDistance(Vector2.zero) < _enemyActivationDistance * _enemyActivationDistance)
                    position = new Vector2(random.NextFloatSigned() * 0.5f * _scene.Settings.AreaWidth, random.NextFloatSigned() * 0.5f * _scene.Settings.AreaHeight);

                var spawner = new EnemySpawner(position, _enemyActivationDistance, _enemyDeactivationDistance, _scene, enemy, _shipFactory, _effectFactory, _spaceObjectFactory);
                _scene.AddUnit(spawner);
                _sceneObjects.Add(spawner);
            }
        }

        private List<ObjectivePlan> CreateObjectives(int seed, List<TerranGroundSite> groundSites,
            List<TerranMineralSite> mineralSites)
        {
            var area = new Vector2(_scene.Settings.AreaWidth, _scene.Settings.AreaHeight);
            var plans = BuildObjectivePlans(seed, area);
            var placement = _planetBackground?.CreateObjectivePlacement(area);
            bool reserveDrySitesFirst = _planetBackground?.HasMagma == true;
            if (placement != null && !PlaceObjectives(plans, placement, reserveDrySitesFirst))
            {
                // Keep every objective when the terrain has no room for the complete layout.
                placement = _planetBackground.CreateObjectivePlacement(area, dryTerrain: true);
                if (placement != null && !PlaceObjectives(plans, placement, reserveDrySitesFirst))
                    throw new InvalidOperationException("Exploration objectives do not fit on the available ground.");
                if (placement == null)
                    foreach (var plan in plans)
                        plan.Position = plan.InitialPosition;
            }

            var volcanicGround = _planetBackground?.CreateVolcanicGroundProperties();
            foreach (var plan in plans)
            {
                // Completed objectives keep their reservations so the other sites stay where they were.
                if (_exploration.IsCompleted(plan.Objective))
                    continue;

                var unit = SpawnObjective(plan, groundSites, volcanicGround);
                var type = plan.Objective.Type;
                if (mineralSites != null && type is (ObjectiveType.Minerals or ObjectiveType.MineralsRare))
                {
                    mineralSites.Add(new TerranMineralSite(plan.Objective.Id, plan.Objective.Seed, plan.Position,
                        plan.Size * 0.52f, plan.Rotation, type == ObjectiveType.MineralsRare));
                }
                else if (groundSites != null && plan.SoilStrength > 0f)
                {
                    bool meteorite = type == ObjectiveType.Meteorite;
                    var halfSize = meteorite ? Vector2.Scale(plan.HalfSize, new Vector2(1f, 0.80f)) : plan.HalfSize;
                    float shadowOffsetScale = type switch
                    {
                        ObjectiveType.Meteorite => 1.55f,
                        ObjectiveType.Container => 2f,
                        _ => 1f
                    };
                    groundSites.Add(new TerranGroundSite(plan.Position, halfSize,
                        type == ObjectiveType.Outpost ? 0f : plan.Rotation, plan.SoilStrength,
                        shadowOffsetScale: shadowOffsetScale, shadowFeatherScale: meteorite ? 1.28f : 1f));
                }

                _radarPanel.AddBeacon(unit);
                _sceneObjects.Add(unit);
                _objectives.Add(plan.Objective.Id, unit);
            }

            return plans;
        }

        private static void HideGroundedMineralRenderers(IUnit unit)
        {
            if (unit is not SpaceObject station || station.View is not MonoBehaviour view)
                return;
            var renderers = view.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer.enabled).ToArray();
            foreach (var renderer in renderers)
                renderer.enabled = false;
            station.AddResource(Disposable.Create(() =>
            {
                foreach (var renderer in renderers)
                    if (renderer != null)
                        renderer.enabled = true;
            }));
        }

        private List<ObjectivePlan> BuildObjectivePlans(int seed, Vector2 area)
        {
            const int mapSize = 10;
            var objectives = _exploration.Objectives;
            Assert.IsTrue(objectives.Count < mapSize * mapSize);

            var random = new System.Random(seed);
            var cells = EnumerableExtension.RandomUniqueNumbers(1, mapSize * mapSize, objectives.Count, random).ToArray();
            var plans = new List<ObjectivePlan>(cells.Length);
            for (int i = 0; i < cells.Length; i++)
            {
                float y = ((cells[i] / mapSize) / (float)mapSize) * area.y + 0.25f * random.NextFloatSigned() * area.y / mapSize;
                float x = ((cells[i] % mapSize) / (float)mapSize) * area.x + 0.25f * random.NextFloatSigned() * area.x / mapSize;
                var plan = new ObjectivePlan(objectives[i], new Vector2(x, y), random.Next(360));
                switch (plan.Objective.Type)
                {
                    case ObjectiveType.Container:
                        plan.Size = 4f + random.NextFloat() * 3f;
                        plan.HalfSize = new Vector2(0.64f, 0.53f) * plan.Size;
                        plan.SoilStrength = 0.86f;
                        break;
                    case ObjectiveType.Meteorite:
                        plan.Size = 5f + random.NextFloat() * 5f;
                        plan.HalfSize = Vector2.one * (0.50f * plan.Size);
                        plan.SoilStrength = 0.68f;
                        break;
                    case ObjectiveType.ShipWreck:
                        var ship = _exploration.GetShipWreck(plan.Objective.Seed);
                        plan.Sprite = _resourceLocator.GetSprite(ship.ModelImage);
                        plan.Size = 5f + ship.ModelScale;
                        plan.AngularVelocity = _exploration.HasSolidGround ? 0f : random.NextFloatSigned() * 0.1f;
                        plan.HalfSize = (plan.Sprite != null ? (Vector2)plan.Sprite.bounds.extents : new Vector2(0.55f, 0.38f)) * plan.Size;
                        plan.SoilStrength = 0.82f;
                        break;
                    case ObjectiveType.Minerals:
                    case ObjectiveType.MineralsRare:
                        plan.Size = 5f + random.NextFloat() * 10f;
                        plan.HalfSize = Vector2.one * (0.53f * plan.Size);
                        plan.SoilStrength = 0.47f;
                        break;
                    case ObjectiveType.Outpost:
                        plan.HalfSize = Vector2.one * Mathf.Clamp(_database.ExplorationSettings.OutpostShip.ModelScale * 0.62f, 2.8f, 9f);
                        plan.TurretHalfSize = Vector2.one * Mathf.Clamp(_database.ExplorationSettings.TurretShip.ModelScale * 0.60f, 1.6f, 4.5f);
                        plan.TurretCount = 1 + random.Next(4);
                        plan.SoilStrength = 0.94f;
                        break;
                    case ObjectiveType.Hive:
                        plan.Guardians = new IEnemyShipBuilder[1 + random.Next(4)];
                        for (int j = 0; j < plan.Guardians.Length; j++)
                            plan.Guardians[j] = _exploration.GetHiveGuardian(random);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(plan.Objective.Type));
                }
                plans.Add(plan);
            }
            return plans;
        }

        private static bool PlaceObjectives(List<ObjectivePlan> plans, TerranObjectivePlacement placement, bool reserveDrySitesFirst)
        {
            if (reserveDrySitesFirst)
            {
                var toRelocate = new List<ObjectivePlan>();
                foreach (var plan in plans)
                {
                    plan.Position = plan.InitialPosition;
                    if (!placement.TryReserveAt(plan.Position, plan.ClearanceRadius))
                        toRelocate.Add(plan);
                }
                plans = toRelocate;
            }

            foreach (var plan in plans)
                if (!placement.TryReserve(plan.InitialPosition, plan.ClearanceRadius, out plan.Position))
                    return false;
            return true;
        }

        private IUnit SpawnObjective(ObjectivePlan plan, List<TerranGroundSite> groundSites, MaterialPropertyBlock volcanicGround)
        {
            var objective = plan.Objective;
            if (objective.Type == ObjectiveType.Outpost || objective.Type == ObjectiveType.Hive)
                return SpawnDefendedObjective(plan, groundSites);

            var position = plan.Position;
            var rotation = plan.Rotation;
            var size = plan.Size;
            var planetColor = _exploration.PlanetColor;
            var defaultColor = Color.Lerp(planetColor, Color.white, 0.5f);
            var floatingRockColor = _exploration.IsAsteroidBelt
                ? Color.Lerp(new Color(0.82f, 0.76f, 0.68f), planetColor, 0.25f)
                : planetColor;
            var ecosystem = _planetBackground?.TerranEcosystem;
            var surfaceColors = ecosystem switch
            {
                // Use the surface palette where the background is independent of the star map tint.
                TerranEcosystemState.Winter => (
                    Container: new Color(0.84f, 0.84f, 0.77f),
                    Meteorite: new Color(0.58f, 0.61f, 0.61f),
                    Volcano: new Color(0.48f, 0.45f, 0.41f)),
                null => (Container: defaultColor, Meteorite: planetColor, Volcano: Color.Lerp(planetColor, Color.black, 0.1f)),
                _ => (
                    Container: new Color(0.78f, 0.74f, 0.62f),
                    Meteorite: new Color(0.68f, 0.62f, 0.53f),
                    Volcano: new Color(0.56f, 0.49f, 0.40f))
            };
            bool solid = _exploration.HasSolidGround;
            Color? localGround = solid && objective.Type is (ObjectiveType.Meteorite or ObjectiveType.Minerals or ObjectiveType.MineralsRare)
                ? _planetBackground?.GetTerranGroundColor(position, plan.HalfSize)
                : null;
            var station = objective.Type switch
            {
                ObjectiveType.Container => solid
                    ? _spaceObjectFactory.CreatePlanetaryContainer(position, rotation, size, surfaceColors.Container)
                    : _spaceObjectFactory.CreatePlanetaryFloatingContainer(position, size, defaultColor),
                ObjectiveType.Meteorite => solid
                    ? _spaceObjectFactory.CreatePlanetaryRock(position, size, TintRock(surfaceColors.Meteorite, localGround, 0.44f))
                    : _spaceObjectFactory.CreatePlanetaryFloatingRock(position, size, floatingRockColor),
                ObjectiveType.ShipWreck => _spaceObjectFactory.CreatePlanetaryShipWreck(plan.Sprite, position, rotation,
                    plan.AngularVelocity, size, defaultColor),
                ObjectiveType.Minerals => solid
                    ? _spaceObjectFactory.CreatePlanetaryVolcano(position, rotation, size, surfaceColors.Volcano)
                    : _spaceObjectFactory.CreatePlanetaryVortex(position, size, _exploration.GetGasCloudColor(objective.Id)),
                ObjectiveType.MineralsRare => solid
                    ? _spaceObjectFactory.CreatePlanetaryVolcano2(position, rotation, size, surfaceColors.Volcano)
                    : _spaceObjectFactory.CreatePlanetaryVortex(position, size, _exploration.GetGasCloudColor(objective.Id)),
                _ => throw new ArgumentOutOfRangeException(nameof(objective.Type))
            };
            if (station.View is MonoBehaviour view)
            {
                if (objective.Type == ObjectiveType.Meteorite && view.GetComponentInChildren<AsteroidView>() is { } rock)
                {
                    if (_exploration.IsAsteroidBelt)
                        rock.SetBeltShape(objective.Seed, _asteroidBeltRockShader);
                    else if (ecosystem.HasValue)
                    {
                        rock.SetGroundShape(objective.Seed, rotation);
                        if (_meteoriteSnowShader != null)
                        {
                            float snow = _planetBackground.GetWinterSnow(position);
                            rock.SetGroundSnow(_meteoriteSnowShader, Mathf.Lerp(0.28f, 0.70f, snow));
                        }
                    }
                }

                if (objective.Type is ObjectiveType.Minerals or ObjectiveType.MineralsRare)
                {
                    if (ecosystem.HasValue && _craterEdgeShader != null &&
                        view.GetComponentInChildren<SpriteView>() is { } crater)
                        SetCraterEdge(station, crater.GetComponent<SpriteRenderer>(), objective.Seed, surfaceColors.Volcano, localGround);

                    var glow = view.GetComponentInChildren<Utils.Flicker>();
                    if (glow != null)
                        glow.Intensity = ecosystem.HasValue ? 0.64f : 1f;
                }
            }
            _planetBackground?.ObjectiveVisuals?.Apply(station, objective, volcanicGround);
            station.AddTrigger(new PlayerDockingAction(_messenger, objective.Id));
            return station;
        }

        private static Color TintRock(Color original, Color? localGround, float amount)
        {
            if (!localGround.HasValue)
                return original;

            var ground = localGround.Value;
            float groundLight = ground.grayscale;
            // Keep the rock's contrast and pick up a little of the surrounding soil's hue and lightness.
            float rockLight = original.grayscale * Mathf.Lerp(0.94f, 1.10f, Mathf.InverseLerp(0.23f, 0.63f, groundLight));
            var gray = new Color(rockLight, rockLight, rockLight, original.a);
            var colored = ground * (rockLight / Mathf.Max(0.12f, groundLight));
            colored.a = original.a;
            return Color.Lerp(original, Color.Lerp(gray, colored, 0.56f), amount);
        }

        private void SetCraterEdge(SpaceObject station, SpriteRenderer renderer, int seed, Color original, Color? localGround)
        {
            var material = renderer.material;
            var originalShader = material.shader;
            uint hash = TerranEcosystemStateSelector.HashSeed(seed);
            material.shader = _craterEdgeShader;
            material.SetVector(CraterEdgePhase, new Vector4((hash & 0xFFFFu) / 2048f, (hash >> 16) / 2048f, 0f, 0f));
            var rim = TintRock(original, localGround, 0.62f);
            material.SetVector(CraterEdgeTint, new Vector4(rim.r / original.r, rim.g / original.g, rim.b / original.b, 1f));

            // Restore the sprite defaults before the pooled object is used again.
            station.AddResource(Disposable.Create(() =>
            {
                if (material != null)
                {
                    material.SetVector(CraterEdgeTint, Vector4.one);
                    material.shader = originalShader;
                }
            }));
        }

        private EnemySpawner SpawnDefendedObjective(ObjectivePlan plan, List<TerranGroundSite> groundSites)
        {
            var objective = plan.Objective;
            bool hive = objective.Type == ObjectiveType.Hive;
            var builder = hive ? _exploration.GetHive(objective.Seed) : _exploration.GetOutpost(objective.Seed);
            var unit = new EnemySpawner(plan.Position, _enemyActivationDistance, _enemyDeactivationDistance, _scene,
                builder, _shipFactory, _effectFactory, _spaceObjectFactory, new UnitDestroyedAction(_messenger, objective.Id));
            _scene.AddUnit(unit);

            int count = hive ? plan.Guardians.Length : plan.TurretCount;
            for (int j = 0; j < count; j++)
            {
                var position = plan.Position + RotationHelpers.Direction(plan.Rotation + j * 360 / count) * DefenderSpacing;
                var defender = hive ? plan.Guardians[j] : _exploration.GetTurret(objective.Seed + j);
                var spawner = new EnemySpawner(position, _enemyActivationDistance, _enemyDeactivationDistance, _scene,
                    defender, _shipFactory, _effectFactory, _spaceObjectFactory);
                if (hive)
                {
                    spawner.RecoveryTıme = 30;
                    spawner.Parent = unit;
                }
                else
                    groundSites?.Add(new TerranGroundSite(position, plan.TurretHalfSize, 0f, 0.79f, thinGrassVerge: true));
                _scene.AddUnit(spawner);
            }
            return unit;
        }

        private sealed class ObjectivePlan
        {
            public readonly ObjectiveInfo Objective;
            public readonly Vector2 InitialPosition;
            public readonly int Rotation;
            public Vector2 Position;
            public Vector2 HalfSize;
            public Vector2 TurretHalfSize;
            public float Size;
            public float SoilStrength;
            public float AngularVelocity;
            public Sprite Sprite;
            public int TurretCount;
            public IEnemyShipBuilder[] Guardians;

            public float ClearanceRadius => ObjectiveClearance + (TurretCount > 0
                ? Mathf.Max(HalfSize.magnitude, DefenderSpacing + TurretHalfSize.magnitude)
                : HalfSize.magnitude);

            public ObjectivePlan(ObjectiveInfo objective, Vector2 position, int rotation)
            {
                Objective = objective;
                InitialPosition = Position = position;
                Rotation = rotation;
            }
        }

        private const float ObjectiveClearance = 2f;
        private const float DefenderSpacing = 10f;


        private void CreateAsteroidBelt(int seed, List<ObjectivePlan> plans)
        {
            var random = new System.Random(seed);
            var area = new Vector2(_scene.Settings.AreaWidth, _scene.Settings.AreaHeight);
            const float launchClearance = 13f;
            const float dockingClearance = 8f;
            // Keep the layout stable on repeat sorties, including around already-scanned targets.
            var occupied = plans.Select(plan => (plan.Position, Radius: plan.ClearanceRadius + dockingClearance)).ToList();
            occupied.Add((Vector2.zero, launchClearance));
            int visualSeed = unchecked(seed + 44191);

            Scatter(Vector2.zero, launchClearance, 22);
            foreach (var plan in plans)
                Scatter(plan.Position, plan.ClearanceRadius + dockingClearance, 6);

            void Scatter(Vector2 center, float innerRadius, int attempts)
            {
                for (int i = 0; i < attempts; i++)
                {
                    float size = Mathf.Lerp(2.2f, 10.5f, Mathf.Pow(random.NextFloat(), 1.9f));
                    float clearance = size * 0.62f + 1.5f;
                    float distance = innerRadius + clearance + 25f * Mathf.Pow(random.NextFloat(), 1.6f);
                    var position = center + RotationHelpers.Direction(360f * random.NextFloat()) * distance;
                    position = new Vector2(Mathf.Repeat(position.x, area.x), Mathf.Repeat(position.y, area.y));
                    if (occupied.Any(site => AsteroidSiteOverlaps(position, site.Position, area, clearance + site.Radius)))
                        continue;

                    var asteroid = _spaceObjectFactory.CreateAsteroid(position, Vector2.zero, size, size * size * 5f,
                        hitPoints: size * size * 30f, damageMultiplier: 0f);
                    asteroid.View.Color = Color.Lerp(new Color(0.49f, 0.50f, 0.53f), new Color(0.78f, 0.71f, 0.64f), random.NextFloat());
                    if (asteroid.View is MonoBehaviour view && view.GetComponentInChildren<AsteroidView>() is { } rock)
                        rock.SetBeltShape(visualSeed, _asteroidBeltRockShader, hasOre: false);
                    visualSeed = unchecked(visualSeed + 379);
                    occupied.Add((position, clearance));
                }
            }
        }

        private static bool AsteroidSiteOverlaps(Vector2 first, Vector2 second, Vector2 area, float distance)
        {
            var delta = first - second;
            delta.x = Mathf.Repeat(delta.x + area.x * 0.5f, area.x) - area.x * 0.5f;
            delta.y = Mathf.Repeat(delta.y + area.y * 0.5f, area.y) - area.y * 0.5f;
            return delta.sqrMagnitude < distance * distance;
        }

        private void CreateEnvironment(int seed)
        {
            _smallVolcanicCraterMaterial = _planetBackground?.CreateVolcanicCraterMaterial(0.39f);
            _largeVolcanicCraterMaterial = _planetBackground?.CreateVolcanicCraterMaterial(0.54f);
            var random = new System.Random(seed);

            for (var i = 0; i < 100; ++i)
            {
                var x = random.NextFloat() * _scene.Settings.AreaWidth;
                var y = random.NextFloat() * _scene.Settings.AreaHeight;
                var position = new Vector2(x, y);
                var size = 5 + random.Next(10);
                var rotation = random.Next(360);
                var color = Color.Lerp(_exploration.PlanetColor, Color.black, 0.1f);

                var type = _exploration.GetEnvironmentObject(random);
                switch (type)
                {
                    case ExplorationData.EnvironmentObjectType.SmallCrater:
                        SetVolcanicCraterMaterial(_spaceObjectFactory.CreatePlanetaryCrater(position, rotation, size, color),
                            _smallVolcanicCraterMaterial);
                        break;
                    case ExplorationData.EnvironmentObjectType.BigCrater:
                        SetVolcanicCraterMaterial(_spaceObjectFactory.CreatePlanetaryCrater2(position, rotation, size, color),
                            _largeVolcanicCraterMaterial);
                        break;
                    case ExplorationData.EnvironmentObjectType.GasCloud:
                        _spaceObjectFactory.CreatePlanetaryGasCloud(position, size * 2, random.NextFloatSigned() * 0.1f, size * 1.5f, 
							_exploration.GetGasCloudColor(i), _database.ExplorationSettings.GasCloudDPS(_exploration.Level));
                        break;
                }
            }
        }

        private static void SetVolcanicCraterMaterial(SpaceObject crater, Material material)
        {
            if (material == null || crater.View is not MonoBehaviour view ||
                view.GetComponentInChildren<SpriteRenderer>() is not { } renderer)
                return;

            var original = renderer.sharedMaterial;
            renderer.sharedMaterial = material;
            crater.AddResource(Disposable.Create(() =>
            {
                if (renderer != null)
                    renderer.sharedMaterial = original;
            }));
        }

        private static readonly int CraterEdgePhase = Shader.PropertyToID("_EdgePhase");
        private static readonly int CraterEdgeTint = Shader.PropertyToID("_EdgeTint");
        private Shader _craterEdgeShader;
        private Shader _meteoriteSnowShader;
        private Shader _asteroidBeltRockShader;
        private Material _smallVolcanicCraterMaterial;
        private Material _largeVolcanicCraterMaterial;
        private readonly IMessenger _messenger;
        private readonly Dictionary<int, IUnit> _objectives = new Dictionary<int, IUnit>();
        private readonly List<IUnit> _sceneObjects = new List<IUnit>();

        private const float _enemyActivationDistance = 75f;
        private const float _enemyDeactivationDistance = 100f;
    }
}
