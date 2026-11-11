using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawnManager : GameBaseComponent, IUpdatableComponent
{
    public ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.EnemyCreate; } }
    private static readonly Vector3 DefaultGeneratePosition = new Vector3(-1000, -1000, 0);

    [SerializeField]
    private UnitConfig[] _configs;
    [SerializeField]
    private Unit _template;
    [SerializeField]
    private Material _unitMaterial;

    private Dictionary<int, Unit> _liveEnemies;
    private List<int> _deadEnemyIds;
    private EnemyPool _pool;
    private float _time;
    private static EnemySpawnManager _instance;

    public static Dictionary<int, Unit>.ValueCollection LiveEnemies
    {
        get
        {
            if(_instance == null)
                return null;
            return _instance._liveEnemies.Values;
        }
    }

    public override void Init()
    {
        _liveEnemies = new();
        _deadEnemyIds = new();
        _time = 0f;
        _pool = new();
        _pool.Init(_template, transform);
        UpdatableComponentManager.Register(this);
        _instance = this;
    }

    public void OnUpdate(float deltaTime)
    {
        _time += deltaTime;
        if (_time < GameSetting.EnemyGenerateInterval) return;
        _time -= GameSetting.EnemyGenerateInterval;

        foreach (var enemy in _liveEnemies.Values)
        {
            if (enemy.IsDead)
            {
                _deadEnemyIds.Add(enemy.Id);
            }
        }
        foreach (var id in _deadEnemyIds)
        {
            if(_liveEnemies.TryGetValue(id, out var enemy))
            {
                _liveEnemies.Remove(id);
                _pool.Recycle(enemy);
            }
        }
        _deadEnemyIds.Clear();


        if (_liveEnemies.Count < GameSetting.MaxEnemyCount)
        {
            int generateCount = Math.Min(GameSetting.MaxEnemyCount - _liveEnemies.Count, GameSetting.EnemyGenerateCountPerWave);
            if(generateCount > 0)
            {
                int hasGenCount = 0;
                while(hasGenCount < generateCount)
                {
                    int batchCount = Mathf.FloorToInt(0.25f * generateCount);  
                    if(batchCount <= 0)
                    {
                        batchCount = generateCount - hasGenCount;
                    }
                    else
                    {
                        batchCount = Mathf.FloorToInt(UnityEngine.Random.Range(0.25f, 0.75f) * generateCount);
                        batchCount = Mathf.Clamp(batchCount, 0, generateCount - hasGenCount);
                        if (batchCount <= 0)
                        {
                            batchCount = generateCount - hasGenCount;
                        }
                    }
                    int generateType = UnityEngine.Random.Range(0, _configs.Length);
                    for (int i = 0; i < batchCount; i++)
                    {
                        var newUnit = _pool.Generate(_configs[generateType], _unitMaterial);
                        _liveEnemies.Add(newUnit.Id, newUnit);
                    }
                    hasGenCount += batchCount;
                }
            }
        }
    }

    internal class EnemyPool
    {
        private Unit _template;
        private Stack<Unit> _pool;
        private Transform _parent;

        internal void Init(Unit template, Transform parent)
        {
            _template = template;
            _parent = parent;
            _pool = new();
        }

        internal Unit Generate(UnitConfig config, Material material)
        {
            Unit newUnit;
            if (_pool.TryPeek(out _))
            {
                newUnit = _pool.Pop();
            }
            else
            {
                newUnit = Instantiate(_template, _parent);
            }
            newUnit.transform.position = DefaultGeneratePosition;
            newUnit.Init(config, material);
            newUnit.gameObject.SetActive(true);
            return newUnit;
        }

        internal void Recycle(Unit unit)
        {
            unit.gameObject.SetActive(false);
            _pool.Push(unit);
        }

        internal void Clear()
        {
            while (_pool.TryPop(out var unit))
            {
                Destroy(unit.gameObject);
            }
        }
    }

    public override void UnInit()
    {
        // 清除存活的敌人
        if(_liveEnemies != null)
        {
            foreach (var kv in _liveEnemies)
            {
                Destroy(kv.Value.gameObject);
            }
        }
        _liveEnemies?.Clear();
        _deadEnemyIds?.Clear();
        _pool?.Clear();
        UpdatableComponentManager.Unregister(this);
        _instance = null;
        _liveEnemies = null;
        _deadEnemyIds = null;
        _pool = null;
    }
}
