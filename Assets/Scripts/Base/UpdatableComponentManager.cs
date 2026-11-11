using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UpdatableComponentManager: GameBaseComponent
{
    private static UpdatableComponentManager _instance;
    private static List<IUpdatableComponent> _delayRegisterComponents = new();
    private Dictionary<ComponentUpdateOrder, HashSet<IUpdatableComponent>> _components;

    public override void Init()
    {
        _components = new();
        _instance = this;
        foreach(var component in _delayRegisterComponents)
        {
            Register(component);
        }
        _delayRegisterComponents.Clear();
    }

    public override void UnInit()
    {
        _components?.Clear();
        _delayRegisterComponents.Clear();
        _instance = null;
        _components = null;
    }

    public static void Register(IUpdatableComponent component)
    {
        if (_instance == null)
        {
            _delayRegisterComponents.Add(component);
            return;
        }

        if (component == null) return;
        if (!_instance._components.ContainsKey(component.UpdateOrder))
        {
            _instance._components[component.UpdateOrder] = new();
        }
        _instance._components[component.UpdateOrder].Add(component);
    }

    public static void Unregister(IUpdatableComponent component)
    {
        if (_instance == null) return;
        if (component == null) return;
        if (_instance._components.ContainsKey(component.UpdateOrder))
        {
            _instance._components[component.UpdateOrder].Remove(component);
        }
    }

    private void Update()
    {
        if (_components == null) return;
        float deltaTime = Time.deltaTime;
        foreach (ComponentUpdateOrder order in Enum.GetValues(typeof(ComponentUpdateOrder)))
        {
            if (_components.ContainsKey(order))
            {
                foreach (var component in _components[order])
                {
                    if (GameSetting.IsPause && component.StopUpdateWhenPause) continue;
                    component.OnUpdate(deltaTime);
                }
            }
        }
    }

    private void FixedUpdate()
    {
        if (_components == null) return;
        float fixedDeltaTime = Time.fixedDeltaTime;
        foreach (ComponentUpdateOrder order in Enum.GetValues(typeof(ComponentUpdateOrder)))
        {
            if (_components.ContainsKey(order))
            {
                foreach (var component in _components[order])
                {
                    if (GameSetting.IsPause && component.StopUpdateWhenPause) continue;
                    component.OnFixedUpdate(fixedDeltaTime);
                }
            }
        }
    }
}

public enum ComponentUpdateOrder
{
    EnemyCreate = -5,
    PlayerMove = -3,
    EnemyMove = -2,
    BuildSpace = -1,

    Base = 0,

    BulletCheck = 1,
    FloatNumber = 2,
    Display = 5,
    SoundEffect = 6,
}

public interface IUpdatableComponent
{
    public abstract ComponentUpdateOrder UpdateOrder { get; }
    public virtual bool StopUpdateWhenPause { get { return true; } }

    public virtual void OnUpdate(float deltaTime) { }

    public virtual void OnFixedUpdate(float fixedDeltaTime) { }
}
