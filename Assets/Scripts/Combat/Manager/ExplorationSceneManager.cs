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
using Services.Localization;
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
        [Inject] private readonly ILocalization _localization;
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

            var window = Gui.Exploration.WindowNames.ScanningPanel;
            if (!_objectives.ContainsKey(stationId) || _guiManager.FindWindow(window)?.IsVisible == true)
                return;

            var objective = _exploration.Objectives[stationId];
            string label = objective.Type switch
            {
                ObjectiveType.SulfurFumaroles => "$SulfurSampling",
                ObjectiveType.SulfurRelay => "$SulfurRelayScan",
                ObjectiveType.SulfurLaboratory => "$SulfurLaboratoryScan",
                ObjectiveType.VolcanicBeacon => "$VolcanicBeaconScan",
                ObjectiveType.GeothermalStation => "$GeothermalStationScan",
                _ => "$ExtractionLabel"
            };
            Func<bool> blocked = objective.Type == ObjectiveType.SulfurFumaroles
                ? () => SulfurSurvey.IsErupting(objective.Seed, Time.time)
                : null;
            _guiManager.OpenWindow(window, new WindowArgs(stationId, label, blocked), code =>
            {
                if (code == WindowExitCode.Ok)
                    OnScanCompleted(stationId);
            });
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
            string discoveryMessage = objective.Type switch
            {
                ObjectiveType.SulfurRelay => "$SulfurLaboratoryLocated",
                ObjectiveType.VolcanicBeacon => "$GeothermalStationLocated",
                _ => null
            };
            if (discoveryMessage != null)
                RevealHiddenObjective(discoveryMessage);
            else
            {
                var loot = _exploration.GetLoot(objective).ToList();
                loot.Consume();
                _guiManager.OpenWindow(Gui.Exploration.WindowNames.LootPanel, new WindowArgs(loot));
            }

            if (_objectives.Count == 0)
                DelayedExit();
        }

        private void RevealHiddenObjective(string messageKey)
        {
            var plan = _hiddenObjective;
            if (plan == null)
                return;

            _hiddenObjective = null;
            var volcanicGround = _planetBackground?.CreateVolcanicGroundProperties();
            RegisterObjective(plan.Objective.Id, SpawnObjective(plan, null, volcanicGround));
            _guiManager.OpenWindow(Gui.Notifications.WindowNames.MessageWindow,
                new WindowArgs(_localization.GetString(messageKey)));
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
            UnityEngine.Object.Destroy(_sulfurCloudMaterial);
            UnityEngine.Object.Destroy(_sulfurCloudSprite);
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

            if (_exploration.IsSulfurPlanet)
                CreateSulfurClouds(unchecked(_exploration.Seed + 74099), plans);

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
                if (_exploration.IsHidden(plan.Objective))
                {
                    _hiddenObjective = plan;
                    continue;
                }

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

                RegisterObjective(plan.Objective.Id, unit);
            }

            return plans;
        }

        private void RegisterObjective(int id, IUnit unit)
        {
            _radarPanel.AddBeacon(unit);
            _sceneObjects.Add(unit);
            _objectives.Add(id, unit);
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
            int geologySites = _exploration.SulfurGeologySites;
            int surveySites = _exploration.SurveySites;
            int originalCount = objectives.Count - geologySites - surveySites;
            var cells = EnumerableExtension.RandomUniqueNumbers(1, mapSize * mapSize, originalCount, random).ToList();
            if (geologySites > 0)
                AddObjectiveCells(cells, mapSize * mapSize, geologySites, unchecked(seed + 27493));
            if (surveySites > 0)
                AddObjectiveCells(cells, mapSize * mapSize, surveySites, unchecked(seed + 49873));
            var plans = new List<ObjectivePlan>(objectives.Count);
            for (int i = 0; i < cells.Count; i++)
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
                        var wreckExtents = plan.Sprite != null ? (Vector2)plan.Sprite.bounds.extents : new Vector2(0.55f, 0.38f);
                        plan.HalfSize = wreckExtents * plan.Size;
                        if (geologySites > 0)
                        {
                            // Fit the stock hull and docking radius within the saved layout's original footprint.
                            float siteSize = 7f + random.NextFloat() * 2f;
                            plan.HalfSize = Vector2.one * (0.50f * siteSize);
                            float maxVisualScale = plan.HalfSize.magnitude / Mathf.Max(0.01f, wreckExtents.magnitude);
                            plan.Size = Mathf.Min(Mathf.Min(plan.Size, siteSize), maxVisualScale);
                        }
                        plan.SoilStrength = 0.82f;
                        break;
                    case ObjectiveType.SulfurStation:
                        plan.Sprite = Resources.Load<Sprite>("Textures/Exploration/sulfur_station");
                        if (plan.Sprite == null)
                            plan.Sprite = _resourceLocator.GetSprite(_exploration.GetShipWreck(plan.Objective.Seed).ModelImage);
                        plan.Size = 10f + random.NextFloat() * 2f;
                        plan.HalfSize = (plan.Sprite != null ? (Vector2)plan.Sprite.bounds.extents : new Vector2(0.55f, 0.38f)) * plan.Size;
                        break;
                    case ObjectiveType.SulfurFormation:
                        plan.Sprite = Resources.Load<Sprite>(_exploration.GetSulfurGeologyVariant(plan.Objective) switch
                        {
                            1 => "Textures/Exploration/sulfur_druse",
                            2 => "Textures/Exploration/sulfur_terraces",
                            _ => "Textures/Exploration/sulfur_formation"
                        });
                        plan.Size = 8f + random.NextFloat() * 3f;
                        plan.HalfSize = Vector2.one * (0.54f * plan.Size);
                        break;
                    case ObjectiveType.SulfurCrater:
                        plan.Size = 11f + random.NextFloat() * 3f;
                        plan.HalfSize = Vector2.one * (0.50f * plan.Size);
                        break;
                    case ObjectiveType.SulfurFumaroles:
                        plan.Sprite = Resources.Load<Sprite>("Textures/Exploration/sulfur_fumarole");
                        plan.Size = 13f + random.NextFloat() * 2f;
                        plan.HalfSize = Vector2.one * (0.59f * plan.Size);
                        break;
                    case ObjectiveType.SulfurRelay:
                    case ObjectiveType.VolcanicBeacon:
                        plan.Sprite = Resources.Load<Sprite>(plan.Objective.Type == ObjectiveType.SulfurRelay
                            ? "Textures/Exploration/sulfur_relay" : "Textures/Exploration/volcanic_beacon");
                        plan.Size = 9f + random.NextFloat() * 2f;
                        plan.HalfSize = Vector2.one * (0.54f * plan.Size);
                        break;
                    case ObjectiveType.SulfurLaboratory:
                    case ObjectiveType.GeothermalStation:
                        plan.Sprite = Resources.Load<Sprite>(plan.Objective.Type == ObjectiveType.SulfurLaboratory
                            ? "Textures/Exploration/sulfur_laboratory" : "Textures/Exploration/geothermal_station");
                        plan.Size = 12f + random.NextFloat() * 2.5f;
                        plan.HalfSize = Vector2.one * (0.57f * plan.Size);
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

        private static void AddObjectiveCells(List<int> cells, int cellCount, int count, int seed)
        {
            // Each generation of survey sites uses a separate draw after reserving the earlier sites.
            var free = Enumerable.Range(1, cellCount).Except(cells).ToArray();
            cells.AddRange(EnumerableExtension.RandomUniqueNumbers(0, free.Length - 1, count, new System.Random(seed))
                .Select(index => free[index]));
        }

        private bool PlaceObjectives(List<ObjectivePlan> plans, TerranObjectivePlacement placement, bool reserveDrySitesFirst)
        {
            int originalCount = plans.Count - _exploration.SulfurGeologySites - _exploration.SurveySites;
            var pending = originalCount == plans.Count ? plans : plans.GetRange(0, originalCount);
            if (reserveDrySitesFirst)
            {
                var toRelocate = new List<ObjectivePlan>();
                foreach (var plan in pending)
                {
                    plan.Position = plan.InitialPosition;
                    if (!placement.TryReserveAt(plan.Position, plan.ClearanceRadius))
                        toRelocate.Add(plan);
                }
                pending = toRelocate;
            }

            foreach (var plan in pending)
                if (!placement.TryReserve(plan.InitialPosition, plan.ClearanceRadius, out plan.Position))
                    return false;

            // Existing sites have first claim on dry ground, including when revisiting a surveyed world.
            for (int i = originalCount; i < plans.Count; i++)
            {
                var plan = plans[i];
                if (!placement.TryReserve(plan.InitialPosition, plan.ClearanceRadius, out plan.Position))
                    return false;
            }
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
                ObjectiveType.SulfurStation or ObjectiveType.SulfurRelay or ObjectiveType.SulfurLaboratory or
                    ObjectiveType.VolcanicBeacon or ObjectiveType.GeothermalStation =>
                    _spaceObjectFactory.CreatePlanetaryShipWreck(plan.Sprite, position, rotation, 0f, size, Color.white),
                ObjectiveType.SulfurFormation or ObjectiveType.SulfurFumaroles =>
                    _spaceObjectFactory.CreatePlanetaryShipWreck(plan.Sprite, position, rotation, 0f, size, new Color(0.90f, 0.88f, 0.84f)),
                ObjectiveType.SulfurCrater => CreateSulfurCrater(position, rotation, size, surfaceColors.Volcano,
                    _exploration.GetSulfurGeologyVariant(objective)),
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
                if (objective.Type is (ObjectiveType.SulfurStation or ObjectiveType.SulfurFormation or ObjectiveType.SulfurFumaroles or
                    ObjectiveType.SulfurRelay or ObjectiveType.SulfurLaboratory or ObjectiveType.VolcanicBeacon or ObjectiveType.GeothermalStation) &&
                    view.GetComponentInChildren<SpriteRenderer>() is { } salvage)
                    SetPaintedSpriteMaterial(station, salvage, objective, volcanicGround);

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

        private SpaceObject CreateSulfurCrater(Vector2 position, float rotation, float size, Color color, int variant)
        {
            var crater = _spaceObjectFactory.CreatePlanetaryCrater2(position, rotation, size, color);
            var material = _planetBackground?.CreateVolcanicCraterMaterial(0.53f);
            if (material != null)
            {
                material.SetFloat("_SulfurRim", 1f);
                material.SetFloat("_SulfurShape", variant);
                SetEnvironmentMaterial(crater, material);
                crater.AddResource(Disposable.Create(() => UnityEngine.Object.Destroy(material)));
            }
            return crater;
        }

        private static void SetPaintedSpriteMaterial(SpaceObject station, SpriteRenderer renderer, ObjectiveInfo objective,
            MaterialPropertyBlock volcanicGround)
        {
            bool groundLaboratory = objective.Type == ObjectiveType.SulfurLaboratory && volcanicGround != null;
            string shaderPath = objective.Type switch
            {
                ObjectiveType.SulfurFumaroles => "Materials/SulfurFumaroles",
                ObjectiveType.SulfurLaboratory when groundLaboratory => "Materials/SulfurLaboratoryDust",
                _ => null
            };
            Material effect = null;
            MaterialPropertyBlock originalProperties = null;
            if (shaderPath != null)
            {
                var shader = Resources.Load<Shader>(shaderPath);
                if (shader != null && shader.isSupported)
                {
                    effect = new Material(shader);
                    if (groundLaboratory)
                    {
                        originalProperties = new MaterialPropertyBlock();
                        renderer.GetPropertyBlock(originalProperties);
                        renderer.SetPropertyBlock(volcanicGround);
                    }
                    else
                    {
                        effect.SetVector("_FumaroleTiming", new Vector4(SulfurSurvey.FumaroleOffset(objective.Seed),
                            SulfurSurvey.FumaroleCycle, SulfurSurvey.FumaroleBurst, 0f));
                    }
                }
            }
            var material = effect != null ? effect : Resources.Load<Material>("Materials/Default");
            if (material == null)
                return;

            // The painted sprites include their own surface detail.
            var original = renderer.sharedMaterial;
            renderer.sharedMaterial = material;
            station.AddResource(Disposable.Create(() =>
            {
                if (renderer != null)
                {
                    renderer.sharedMaterial = original;
                    if (originalProperties != null)
                        renderer.SetPropertyBlock(originalProperties);
                }
                if (effect != null)
                    UnityEngine.Object.Destroy(effect);
            }));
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
                    if (occupied.Any(site => SitesOverlap(position, site.Position, area, clearance + site.Radius)))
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

        private static bool SitesOverlap(Vector2 first, Vector2 second, Vector2 area, float distance)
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
                        SetEnvironmentMaterial(_spaceObjectFactory.CreatePlanetaryCrater(position, rotation, size, color),
                            _smallVolcanicCraterMaterial);
                        break;
                    case ExplorationData.EnvironmentObjectType.BigCrater:
                        SetEnvironmentMaterial(_spaceObjectFactory.CreatePlanetaryCrater2(position, rotation, size, color),
                            _largeVolcanicCraterMaterial);
                        break;
                    case ExplorationData.EnvironmentObjectType.GasCloud:
                        _spaceObjectFactory.CreatePlanetaryGasCloud(position, size * 2, random.NextFloatSigned() * 0.1f, size * 1.5f, 
							_exploration.GetGasCloudColor(i), _database.ExplorationSettings.GasCloudDPS(_exploration.Level));
                        break;
                }
            }
        }

        private void CreateSulfurClouds(int seed, List<ObjectivePlan> plans)
        {
            const int cloudCount = 44;
            const float launchClearance = 32f;
            const float dockingClearance = 10f;
            var area = new Vector2(_scene.Settings.AreaWidth, _scene.Settings.AreaHeight);
            var random = new System.Random(seed);
            // Completed and hidden objectives reserve the same space on every sortie.
            var occupied = plans.Select(plan => (plan.Position, Radius: plan.ClearanceRadius + dockingClearance)).ToList();
            occupied.Add((Vector2.zero, launchClearance));
            bool hasVents = _planetBackground?.HasMagma == true;
            float dps = Mathf.Clamp(_database.ExplorationSettings.GasCloudDPS(_exploration.Level) * 0.18f, 2f, 12f);
            var shader = Resources.Load<Shader>("Materials/SulfurCloud");
            // Animate the original image with full-range UVs, independent of the packed gas-cloud sprite.
            var texture = Resources.Load<Texture2D>("Textures/Effects/CloudWhite");
            if (shader != null && shader.isSupported && texture != null)
            {
                _sulfurCloudMaterial = new Material(shader) { name = "Sulfur cloud" };
                _sulfurCloudSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), texture.width, 0, SpriteMeshType.FullRect);
            }

            int placed = 0;
            for (int attempt = 0; attempt < 1800 && placed < cloudCount; attempt++)
            {
                var position = placed == 0 && attempt < 128
                    ? RotationHelpers.Direction(360f * random.NextFloat()) * Mathf.Lerp(54f, 84f, random.NextFloat())
                    : new Vector2(random.NextFloat() - 0.5f, random.NextFloat() - 0.5f) * area;
                if (hasVents && !_planetBackground.IsSulfurVent(position))
                    continue;

                float radius = Mathf.Lerp(16f, 23f, random.NextFloat());
                float clearance = 1.1f * radius;
                if (occupied.Any(site => SitesOverlap(position, site.Position, area, clearance + site.Radius)))
                    continue;

                var tint = Color.Lerp(new Color(1f, 0.98f, 0.86f, 0.93f), new Color(1f, 0.93f, 0.72f, 0.98f),
                    random.NextFloat());
                var cloud = _spaceObjectFactory.CreatePlanetaryGasCloud(position, 360f * random.NextFloat(),
                    random.NextFloatSigned() * 0.45f, 2f * radius, tint, dps);
                SetEnvironmentMaterial(cloud, _sulfurCloudMaterial, _sulfurCloudSprite);
                occupied.Add((position, clearance));
                placed++;
            }
        }

        private static void SetEnvironmentMaterial(SpaceObject unit, Material material, Sprite sprite = null)
        {
            if (material == null || unit.View is not MonoBehaviour view ||
                view.GetComponentInChildren<SpriteRenderer>() is not { } renderer)
                return;

            var original = renderer.sharedMaterial;
            var originalSprite = renderer.sprite;
            bool replaceSprite = sprite != null;
            renderer.sharedMaterial = material;
            if (replaceSprite)
                renderer.sprite = sprite;

            unit.AddResource(Disposable.Create(() =>
            {
                if (renderer == null)
                    return;
                renderer.sharedMaterial = original;
                if (replaceSprite)
                    renderer.sprite = originalSprite;
            }));
        }

        private static readonly int CraterEdgePhase = Shader.PropertyToID("_EdgePhase");
        private static readonly int CraterEdgeTint = Shader.PropertyToID("_EdgeTint");
        private Shader _craterEdgeShader;
        private Shader _meteoriteSnowShader;
        private Shader _asteroidBeltRockShader;
        private Material _smallVolcanicCraterMaterial;
        private Material _largeVolcanicCraterMaterial;
        private Material _sulfurCloudMaterial;
        private Sprite _sulfurCloudSprite;
        private ObjectivePlan _hiddenObjective;
        private readonly IMessenger _messenger;
        private readonly Dictionary<int, IUnit> _objectives = new Dictionary<int, IUnit>();
        private readonly List<IUnit> _sceneObjects = new List<IUnit>();

        private const float _enemyActivationDistance = 75f;
        private const float _enemyDeactivationDistance = 100f;
    }
}
