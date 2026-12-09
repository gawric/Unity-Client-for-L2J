using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using static Org.BouncyCastle.Crypto.Digests.SkeinEngine;
using static UnityEngine.Rendering.DebugUI;

public class PlayerAnimationController : BaseAnimationController
{
    private static PlayerAnimationController _instance;
    public static PlayerAnimationController Instance { get { return _instance; } }

    public override void Initialize()
    {
        base.Initialize();

        // Only the local player's rig may claim the singleton. Re-initialising a
        // pooled/destroyed rig must not steal it, and a stale reference (the old
        // avatar was destroyed on relog) must be replaced instead of kept.
        if (_instance == null || _instance == this)
        {
            _instance = this;
            return;
        }

        // Another live rig already owns it: this one is not the local avatar.
        Destroy(this);
    }

    void OnDestroy()
    {
        base.OnDestroy();
        // Re-login destroys the previous avatar. Without this guard its OnDestroy
        // ran after the new rig had claimed the singleton and nulled it, so
        // PlayerEntity.Update*AtkSpeed/RunSpeed (called from PlayerSpawner.Spawn)
        // dereferenced PlayerAnimationController.Instance and threw.
        if (_instance == this)
            _instance = null;
    }

    public void StartTrigger(string name)
    {
        ToggleAnimationTrigger(name);
    }
    public void StartCrossFade(string name , float duration)
    {
        ToggleAnimationCrossFade(name, duration);
    }
    public void SetBool(string name, bool value, bool share)
    {
        if (_animator.GetBool(name) != value)
        {
            // Debug.LogWarning($"Player Animatorr Cntoller: Set bool {name}={value}");

            SetBool(name, value);
        }
    }

    public Dictionary<string, float> GetParametrs()
    {
        Dictionary<string, float> floatValues = new Dictionary<string, float>();


        foreach (var parameter in _animator.parameters)
        {

            if (parameter.type == AnimatorControllerParameterType.Float)
            {
                floatValues[parameter.name] = _animator.GetFloat(parameter.name);
            }
        }
        return floatValues;
    }

    public void SetParametrs(Dictionary<string, float> floatValues)
    {

        foreach (var parameter in _animator.parameters)
        {

            if (parameter.type == AnimatorControllerParameterType.Float)
            {

                if (floatValues.TryGetValue(parameter.name, out float value))
                {

                    _animator.SetFloat(parameter.name, value);

                }

            }
        }
    }



}

