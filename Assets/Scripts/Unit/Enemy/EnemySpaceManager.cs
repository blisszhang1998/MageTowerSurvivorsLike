using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpaceManager : GameBaseComponent, IUpdatableComponent
{
    public ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.BuildSpace; } }

    [SerializeField]
    private float CellSize = 1.35f;    // 格子边长（世界单位），应 >= 2×最大碰撞半径
    [SerializeField]
    private float GridMargin = 1f;    // 网格在传送环之外的额外余量
    [SerializeField]
    private Vector2 ExtraCollisionGap = 0.05f * Vector2.one; // 额外碰撞间隔
    [SerializeField]
    private float Stiffness = 0.25f;
    [SerializeField]
    private float MaxCorrectionSpeed = 8f; // 最大每秒修正幅度
    [SerializeField]
    private float CollisionSlop = 0.02f; // 允许重叠距离。

    private static EnemySpaceManager _instance;


    // ---- 稠密网格 ----
    int[] _cellHead;                 // 格子一维下标 -> 链头 item 索引，-1 表示空格
    int[] _unitNext;                     // item 索引 -> 同一格里的下一个 item，-1 表示链尾
    int _gridSize;                   // 每轴格子数（奇数）
    int _gridHalfLength;                   // (gridSize - 1) / 2
    float _gridCenterX;              // 本 tick 网格中心 x = 玩家 x
    float _gridCenterY;              // 本 tick 网格中心 y = 玩家 y

    EnemyCellData[] _enemies;       // 记录敌人数据
    int _enemyCount;                // 本 tick 参与碰撞的存活敌人数， 大于等于该值的下标视作无效。
    Vector2 _maxRadius;                // 本 tick 所有敌人的最大半径

    private void BuildGrid(bool needGatherEnemy = true)
    {
        // 收集存活敌人
        if(needGatherEnemy) GatherLiveEnemies();              

        // 确认网格尺寸
        EnsureGrid();

        // 更新gridCenter
        Vector3 player = GameData.PlayerPosition;
        _gridCenterX = player.x;
        _gridCenterY = player.y;

        // 初始化链头，并执行链接
        ReconnectEnemyChain();
    }

    private void GatherLiveEnemies()
    {
        var enemies = EnemySpawnManager.LiveEnemies;
        if (enemies == null)
        {
            _enemyCount = 0;
            _maxRadius = Vector2.zero;
            return;
        }
        var count = enemies.Count;
        // 数组扩容
        if (_enemies == null || _enemies.Length < count)
        {
            int length = count * 2;
            _enemies = new EnemyCellData[length];
            _unitNext = new int[length];
        }

        _enemyCount = 0;
        _maxRadius = Vector2.zero;
        foreach (var unit in enemies)
        {
            if (unit != null && unit.Status == UnitStatus.Live)
            {
                var enemyData = EnemyCellData.New(unit);
                _enemies[_enemyCount] = enemyData;
                _enemyCount++;

                if(enemyData.radius.x > _maxRadius.x)
                {
                    _maxRadius.x = enemyData.radius.x;
                }
                if (enemyData.radius.y > _maxRadius.y)
                {
                    _maxRadius.y = enemyData.radius.y;
                }
            }
        }
    }

    private void EnsureGrid()
    {
        // 最大网格半径 = 怪物半径 + 额外余量
        float halfExtent = GameSetting.ViewLength * 0.5f
                 + GameSetting.EnemyRingPadding
                 + GridMargin;
        int halfCount = Mathf.CeilToInt(halfExtent / CellSize);
        int size = halfCount * 2 + 1;

        // size变化后重新申请空间
        if (_gridSize == size && _cellHead != null) return;
        _gridSize = size;
        _gridHalfLength = size / 2;
        _cellHead = new int[size * size];
    }

    // 计算每个敌人受到的推力
    private void CalculateEnemiesPush()
    {
        for (int i = 0; i < _enemyCount; i++)
        {
            ref var enemy = ref _enemies[i];
            Vector3 enemyPos = enemy.position;
            
            Vector2 enemyRadius = enemy.radius;
            
            Vector2 searchRange = enemyRadius + _maxRadius + ExtraCollisionGap;

            // 计算覆盖到的格坐标范围
            var leftBottom = new Vector2(enemyPos.x - searchRange.x, enemyPos.y - searchRange.y);
            var rightTop = new Vector2(enemyPos.x + searchRange.x, enemyPos.y + searchRange.y);
            var minCell = WorldPosToXY(leftBottom);
            var maxCell = WorldPosToXY(rightTop);

            // 遍历覆盖到的所有格子
            for (int cy = minCell.y; cy <= maxCell.y; cy++)
                for (int cx = minCell.x; cx <= maxCell.x; cx++)
                {
                    int cellIndex = XYToIndex(cx, cy);
                    // 遍历该格子下所有的敌人
                    for (int j = _cellHead[cellIndex]; j >= 0; j = _unitNext[j])
                    {
                        // 只保留 j > i 的方向，保证每一对 (i, j) 只处理一次。
                        if (j <= i) continue;

                        ref var neighbor = ref _enemies[j];

                        // 中心敌人 -> 周边敌人
                        float dx = neighbor.position.x - enemyPos.x;
                        float dy = neighbor.position.y - enemyPos.y;

                        // 计算两者的最小允许距离
                        Vector2 minDistance = enemyRadius + neighbor.radius + ExtraCollisionGap;

                        // 计算重叠距离
                        float overlayX = minDistance.x - Mathf.Abs(dx);
                        float overlayY = minDistance.y - Mathf.Abs(dy);

                        // 任意一个轴没有重叠，矩形就没有碰撞
                        if (overlayX <= 0f || overlayY <= 0f) continue;

                        // 沿中心连线方向推开：这个方向是各向同性的
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        float normalX, normalY;
                        if (distance > 1e-4f)
                        {
                            normalX = dx / distance;
                            normalY = dy / distance;
                        }
                        else
                        {
                            // 当两者距离郊近时，往一个固定方向推，避免除0和剧烈抖动
                            FallbackNormal(i, j, out normalX, out normalY);
                        }

                        // 穿透量：取两个轴中较小的重叠，避免过度修正
                        float penetration = Mathf.Min(overlayX, overlayY) - CollisionSlop;
                        if (penetration <= 0f) continue;

                        float corr = penetration * Stiffness * 0.5f;

                        // i 沿 -n 退，j 沿 +n 退
                        enemy.push.x -= normalX * corr;
                        enemy.push.y -= normalY * corr;
                        neighbor.push.x += normalX * corr;
                        neighbor.push.y += normalY * corr;
                    }
                }
        }
    }

    private static void FallbackNormal(int i, int j, out float nx, out float ny)
    {
        // i/j：两个敌人的 item 索引，作为哈希输入。
        // h：把 (i, j) 混合成一个 32 位无符号数。
        uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663);

        // angle：映射到 [0, 2π) 的角度，6283 ≈ 2π×1000。
        float angle = (h % 6283u) * 0.001f;

        // nx/ny：该角度对应的单位向量。
        nx = Mathf.Cos(angle);
        ny = Mathf.Sin(angle);
    }

    private bool ApplyPushesAndPlayerConstraint(float fixedDeltaTime)
    {
        // 本 tick 敌人之间的最大修正距离（世界单位）。
        float maxStep = MaxCorrectionSpeed * fixedDeltaTime;
        float maxStepSqr = maxStep * maxStep;
        
        Vector3 player = GameData.PlayerPosition;
        float playerX = player.x;
        float playerY = player.y;

        bool anyMoved = false;

        for (int i = 0; i < _enemyCount; i++)
        {
            ref var enemy = ref _enemies[i];

            Vector3 oldPos = enemy.position;
            Vector2 push = enemy.push;

            // 对敌人之间的总修正做限幅，防止密集堆叠时爆炸位移。
            float pushSqr = push.x * push.x + push.y * push.y;
            if (pushSqr > maxStepSqr)
            {
                float scale = maxStep / Mathf.Sqrt(pushSqr);
                push.x *= scale;
                push.y *= scale;
            }

            // 先应用敌人之间的修正。
            float px = oldPos.x + push.x;
            float py = oldPos.y + push.y;

            // 玩家圆约束：把落进玩家圆的敌人沿径向推到圆外。
            Vector2 playerHalf = GameData.Player.Config.CollisionSize * 0.5f;

            // 敌人与玩家的最小允许中心距（分轴）
            float minDistX = playerHalf.x + enemy.radius.x;
            float minDistY = playerHalf.y + enemy.radius.y;

            float dx = px - playerX;
            float dy = py - playerY;

            float overlapX = minDistX - Mathf.Abs(dx);
            float overlapY = minDistY - Mathf.Abs(dy);

            // 玩家是静止的，只推敌人
            if (overlapX > 0f && overlapY > 0f)
            {
                float relX = overlapX / minDistX;
                float relY = overlapY / minDistY;

                // 只往最小重叠方向推
                if (relX <= relY)
                {
                    float dir = dx >= 0f ? 1f : -1f;
                    px = playerX + dir * minDistX;
                }
                else
                {
                    float dir = dy >= 0f ? 1f : -1f;
                    py = playerY + dir * minDistY;
                }
            }

            // 3. 只有位置真正变化时才写回，保留原 z。
            if (px != oldPos.x || py != oldPos.y)
            {
                Vector3 newPos = new Vector3(px, py, oldPos.z);
                enemy.position = newPos;
                enemy.transform.position = newPos;
                anyMoved = true;
            }
        }

        return anyMoved;
    }

    private void QueryCells(Vector3 center, float radius, ref List<EnemyCellData> list)
    {
        // 网格尚未建立，或当前没有存活敌人。
        if (_cellHead == null || _enemyCount == 0) return;

        // Clamp 到 [-_gridHalf, _gridHalf]，越界部分直接忽略。
        var leftBottom = new Vector2(center.x - radius, center.y - radius);
        var rightTop = new Vector2(center.x + radius, center.y + radius);
        var minCell = WorldPosToXY(leftBottom);
        var maxCell = WorldPosToXY(rightTop);
        
        for (int cy = minCell.y; cy <= maxCell.y; cy++)
        {
            int rowBase = (cy + _gridHalfLength) * _gridSize;

            for (int cx = minCell.x; cx <= maxCell.x; cx++)
            {
                int cellIndex = rowBase + (cx + _gridHalfLength);

                for (int i = _cellHead[cellIndex]; i >= 0; i = _unitNext[i])
                {
                    var enemy = _enemies[i];
                    Unit unit = enemy.unit;

                    if (unit == null || unit.Status != UnitStatus.Live) continue;

                    list.Add(enemy);
                }
            }
        }
    }

    public void ReconnectEnemyChain()
    {
        // 清空所有格子的链头
        Array.Fill(_cellHead, -1);

        // 把所有敌人头插到各自格子
        for (int i = 0; i < _enemyCount; i++)
        {
            var enemy = _enemies[i];
            var cellXY = WorldPosToXY(enemy.position);
            int cellIndex = XYToIndex(cellXY.x, cellXY.y);

            _unitNext[i] = _cellHead[cellIndex];   // 新节点指向原链头
            _cellHead[cellIndex] = i;          // 链头改为新节点
        }
    }

    public override void Init()
    {
        _instance = this;
        _enemyCount = 0; 
        _maxRadius = Vector2.zero;
        UpdatableComponentManager.Register(this);
    }

    public void OnFixedUpdate(float fixedDeltaTime)
    {
        BuildGrid();                      // 即使 _count == 0 也清空网格，保证子弹查询为空
        if (_enemyCount == 0) return;

        CalculateEnemiesPush();                   // 只累积 push，不改位置
        bool moved = ApplyPushesAndPlayerConstraint(fixedDeltaTime);
        if (moved) BuildGrid(false);           // 位置变了，重建网格供 BulletCheck(+1) 查询
    }

    public static void GetCellSetByRidus(ref List<EnemyCellData> list, Vector3 center, float radius)
    {
        list.Clear();

        EnemySpaceManager inst = _instance;
        if (inst == null) return;

        inst.QueryCells(center, radius, ref list);
    }

    public override void UnInit()
    {
        _instance = null;
        UpdatableComponentManager.Unregister(this);
    }

    private Vector2Int WorldPosToXY(Vector3 position)
    {
        int x = Mathf.FloorToInt((position.x - _gridCenterX) / CellSize);
        int y = Mathf.FloorToInt((position.y - _gridCenterY) / CellSize);
        x = Mathf.Clamp(x, -_gridHalfLength, _gridHalfLength);
        y = Mathf.Clamp(y, -_gridHalfLength, _gridHalfLength);
        return new Vector2Int(x, y);
    }

    // 格坐标范围是 [-_gridHalf, _gridHalf]
    // 一维下标 = (cy + _gridHalf) * _gridSize + (cx + _gridHalf)
    private int XYToIndex(int cx, int cy)
    {
        return (cy + _gridHalfLength) * _gridSize + (cx + _gridHalfLength);
    }
}

public struct EnemyCellData
{
    public int id;
    public Unit unit;
    public Vector3 position;
    public Transform transform;
    public Vector2 radius;
    public Vector2 push;

    public static EnemyCellData New(Unit unit)
    {
        EnemyCellData data = new()
        {
            id = unit.Id,
            unit = unit,
        };

        data.transform = unit.transform;
        data.position = data.transform.position;
        data.radius = Vector2.zero;

        if(unit.Config != null)
        {
            data.radius = unit.Config.CollisionSize * 0.5f;
        }
        data.push = Vector2.zero;
        return data;
    }
}
