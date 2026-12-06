public class EnemyStageNodeExecutor : StageNodeExecutorBase
{
    public override void Execute(StageNode node)
    {
        var enemyNode = (EnemyStageNode)node;
        var contents = ContentsManager.Instance.Get<DungeonContents>();
        contents.DungeonProgress.StageType = EDungeonState.Battle;
        contents.DungeonProgress.TerrainIndex = UnityEngine.Random.Range(0, contents.DungeonProgress.DungeonData.TerrainPrefabs.Count);
        base.Execute(node);
        var progress = contents.DungeonProgress;
        contents.SetEnemies(progress.EndContent is TowerSO tower
            ? tower.GetFloor(progress.Floor).GetEnemies(enemyNode)
            : enemyNode.Enemies);
    }
}
