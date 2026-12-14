using UnityEngine;

public sealed class PlayerSpawner
{
    private readonly CameraController _camera;
    private readonly CharacterInfoWindow _characterInfo;
    private readonly CharacterBuilder _characterBuilder;
    private readonly CubicService _cubics;

    public PlayerSpawner(
        CameraController camera,
        CharacterInfoWindow characterInfo,
        CharacterBuilder characterBuilder,
        CubicService cubics)
    {
        _camera = camera;
        _characterInfo = characterInfo;
        _characterBuilder = characterBuilder;
        _cubics = cubics;
    }

    public PlayerEntity Spawn(
        EntityIdentity identity,
        PlayerStatus status,
        PlayerStats stats,
        PlayerAppearance appearance,
        IWorldSpawnContext world)
    {
        if (identity == null || world == null)
            return null;

        Vector3 serverPosition = identity.Position;
        SpawnGroundDiagnostics.DumpGroundHits("player.initial", identity, serverPosition);
        identity.SetPosY(world.GetGroundHeight(identity.Position));
        SpawnGroundDiagnostics.LogResolved("player.groundResolved", identity, serverPosition);
        identity.EntityType = EntityType.Player;

        CharacterRace race = (CharacterRace)appearance.Race;
        int playerClass = identity != null ? identity.PlayerClass : 0;
        CharacterRaceAnimation raceId = CharacterRaceAnimationParser.ResolveRaceAnimation(
            race, appearance, playerClass);
        // Debug.Log("PlayerSpawner body race=" + race +
            // " sex=" + (appearance != null ? appearance.Sex : -1) +
            // " playerClass=" + playerClass +
            // " baseClass=" + (appearance != null ? appearance.BaseClass : -1) +
            // " raceId=" + raceId);

        GameObject go = _characterBuilder.BuildCharacterBaseInterlude(raceId, appearance, identity.EntityType);
        if (go == null)
            return null;

        EntitySpawnShared.Place(go, world.UsersContainer, identity.Position, identity.Heading, identity.Name);
        SpawnGroundDiagnostics.LogStage("player.afterPlace", go, identity);

        PlayerEntity player = go.GetComponent<PlayerEntity>();
        player.Status = status;
        player.Identity = identity;
        player.Stats = stats;
        player.Appearance = appearance;
        player.Race = race;
        player.RaceId = raceId;
        player.Running = appearance.Running;
        player.SetDead(false);

        NetworkTransformShare share = go.GetComponent<NetworkTransformShare>();
        if (share != null)
            share.enabled = true;
        EntitySpawnShared.DisableLegacyPositionSync(go);
        PlayerController controller = go.GetComponent<PlayerController>();
        if (controller == null)
        {
            // Debug.LogError("PlayerSpawner: PlayerController missing on " + go.name);
            UnityEngine.Object.Destroy(go);
            return null;
        }
        controller.enabled = true;
        controller.Initialize();

        // Cursor picking used to be embedded only in the handmade human prefabs.
        // Imported races need the same service; add it before injection so ItemDropPicker resolves.
        if (go.GetComponent<NpcCursorManager>() == null)
            go.AddComponent<NpcCursorManager>();

        App.InjectGameObject(go);
        go.SetActive(true);
        SpawnGroundDiagnostics.LogStage("player.afterActivate", go, identity);

        PlayerAnimationController animation = ResolveAnimationController(go, raceId, player);
        if (animation == null)
        {
            // Without a controller PlayerEntity.Initialize dereferences
            // PlayerAnimationController.Instance and the login dies. Abort the
            // spawn instead of half-building a player.
            Debug.LogError("PlayerSpawner: no Animator/PlayerAnimationController on " + go.name);
            UnityEngine.Object.Destroy(go);
            return null;
        }
        EntitySpawnShared.RegisterAnimation(world, identity.Id, animation, player);

        Gear gear = go.GetComponent<Gear>();
        if (gear != null)
            gear.Initialize(player.Identity.Id, player.RaceId);

        PlayerStats statsIntr = (PlayerStats)player.Stats;
        player.Initialize();
        player.UpdateRunSpeed(statsIntr.RunRealSpeed);
        player.UpdateWalkSpeed(statsIntr.WalkRealSpeed);
        player.UpdatePAtkSpeedPlayer((int)statsIntr.BasePAtkSpeed);
        player.UpdateMAtkSpeed((int)statsIntr.MAtkSpd);

        CameraController camera = _camera != null ? _camera : CameraController.Instance;
        if (camera != null)
        {
            camera.enabled = true;
            camera.SetTarget(go);
            camera.SetHeading(identity.OrigHeading);
        }

        if (_characterInfo != null)
            _characterInfo.UpdateValues();
        if (PlayerStateMachine.Instance != null)
            PlayerStateMachine.Instance.Player = player;

        world.RegisterPlayer(player);
        _cubics.Sync(player);
        SpawnGroundDiagnostics.LogStage("player.spawnComplete", go, identity);
        player.StartCoroutine(SpawnGroundDiagnostics.Watch(go, identity, "player"));
        return player;
    }

    public void UpdateInfo(Entity entity, UserInfoDto userInfo)
    {
        if (entity == null || userInfo == null || !(entity is PlayerEntity))
            return;

        PlayerEntity player = (PlayerEntity)entity;
        // GearFlowLog.Info("PlayerSpawner.UpdateInfo " +
            // GearFlowLog.Entity(player) + " " + GearFlowLog.Paperdoll(player));
        PlayerStats statsIntr = userInfo.PlayerInfoInterlude.Stats;
        player.UpdateRunSpeed(statsIntr.RunRealSpeed);
        player.UpdateWalkSpeed(statsIntr.WalkRealSpeed);
        player.UpdatePAtkSpeedPlayer((int)statsIntr.BasePAtkSpeed);
        player.UpdateMAtkSpeed((int)statsIntr.MAtkSpd);
        player.RefreshVisuals();
        _cubics.Sync(player);
    }

    /// <summary>
    /// The animation controller must live on the Animator GameObject (every clip
    /// event calls into it). Container prefabs assembled by L2RacePrefabBuilder can
    /// reference a rig built without it, which used to NRE on line 78.
    /// Adds the component in place so a broken rig still enters the world.
    /// </summary>
    static PlayerAnimationController ResolveAnimationController(
        GameObject go, CharacterRaceAnimation raceId, PlayerEntity player)
    {
        PlayerAnimationController animation = go.GetComponentInChildren<PlayerAnimationController>(true);
        if (animation != null)
        {
            animation.Initialize();
            return animation;
        }

        Animator animator = go.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Debug.LogError("PlayerSpawner: race " + raceId + " prefab " + go.name +
                " has no Animator — rebuild its rig with L2RacePrefabBuilder.");
            return null;
        }

        // PlayerAnimationController.Initialize touches PlayerEntity and the
        // animator only, so a runtime add is enough to keep the session alive.
        // The prefab itself is still missing the component: run
        // L2/Races/Repair All Race Containers to persist the fix.
        animation = animator.gameObject.AddComponent<PlayerAnimationController>();
        Debug.LogWarning("PlayerSpawner: race " + raceId + " rig " + go.name +
            " had no PlayerAnimationController; added at runtime. " +
            "Run L2/Races/Repair All Race Containers to fix the prefab.");
        animation.Initialize();
        return animation;
    }
}
