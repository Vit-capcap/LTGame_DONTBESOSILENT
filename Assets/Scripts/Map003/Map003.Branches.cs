public partial class Map003
{
    // Các đường mới nằm trong vòng hành lang chính, tránh dốc ngoài và đường sau cổng.
    private static readonly int[,,] BranchRoutes =
    {
        {{12,6,12,11},{17,8,17,15},{6,13,21,13},{13,11,13,15},{19,6,19,11}},
        {{10,6,10,13},{16,6,16,13},{6,10,21,10},{12,13,12,15},{19,6,19,13}},
        {{9,6,9,10},{16,10,16,15},{18,6,18,10},{6,12,21,12},{12,10,12,15}}
    };

    private void AddBranchRoutes(bool[,,] grid)
    {
        int count = UnityEngine.Mathf.Clamp(extraRoutesPerFloor,0,BranchRoutes.GetLength(1));
        for(int level=0;level<Levels;level++)
            for(int i=0;i<count;i++)
                Floor(grid,level,BranchRoutes[level,i,0],BranchRoutes[level,i,1],
                    BranchRoutes[level,i,2],BranchRoutes[level,i,3]);
    }
}
