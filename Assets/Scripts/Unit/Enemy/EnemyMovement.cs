using UnityEngine;

public class EnemyMovement : UnitComponent
{
    public override ComponentUpdateOrder UpdateOrder { get { return ComponentUpdateOrder.EnemyMove; } }

    private const float StopSeekRadius = 1.5f;   // 这个距离以内完全停止 seek
    private const float SeekRampRadius = 1.8f;   // StopSeekRadius 之后逐渐恢复满速的距离
    public override void OnFixedUpdate(float fixedDeltaTime)
    {
        if (Unit.Status != UnitStatus.Live) return;
        DoMove(fixedDeltaTime);
    }

    private void DoMove(float fixedDeltaTime)
    {
        // 检查是否离角色太远
        float viewLengthHalf = GameSetting.ViewLength / 2;
        float maxDistance = viewLengthHalf + GameSetting.EnemyRingPadding;
        var curPosition = transform.position;
        var playerPosition = GameData.PlayerPosition;
        float curDistance = Vector3.Distance(playerPosition, curPosition);
        bool isTransportToNewPlace = false;
        var moveStep = Unit.Config.MoveSpeed * fixedDeltaTime;
        if (curDistance > maxDistance)
        {
            float randomRad = UnityEngine.Random.value * Mathf.PI * 2f;
            // 移动至镜头外随机一点
            curPosition = playerPosition;
            curPosition.x += viewLengthHalf * Mathf.Cos(randomRad);
            curPosition.y += viewLengthHalf * Mathf.Sin(randomRad);
            isTransportToNewPlace = true;
        }

        if (isTransportToNewPlace)
        {
            // 往角色方向移动。
            transform.position = Vector3.MoveTowards(curPosition, playerPosition, moveStep);
        }
        else
        {
            // 朝玩家方向移动的速度
            float seekScale = Mathf.Clamp01((curDistance - StopSeekRadius) / SeekRampRadius);

            Vector3 seekDir = Vector3.Normalize(playerPosition - curPosition);
            Vector3 desiredVel = seekDir * moveStep * seekScale;
            transform.position += desiredVel;
        }
    }
}
