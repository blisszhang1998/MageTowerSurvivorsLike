using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public abstract class UnitComponent : MonoBehaviour, IUpdatableComponent
{
    public virtual ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.Base; } }

    private Unit _unit;
    protected Unit Unit
    {
        get
        {
            if(_unit == null)
            {
                _unit = gameObject.GetComponent<Unit>();
            }
            return _unit;
        }
    }
    protected virtual void Init() { }
    protected virtual void Deliver(Unit data) { }

    private void OnEnable()
    {
        UpdatableComponentManager.Register(this);
        Init();
    }

    private void OnDisable()
    {
        UpdatableComponentManager.Unregister(this);
    }

    public virtual void OnUpdate(float deltaTime) { }
    public virtual void OnFixedUpdate(float fixedDeltaTime) { }
}
