namespace SpaceStation.UI
{
    /// <summary>타이쿤판 연구 화면 ⑤: 왼쪽 위 끼움 자리에 해금 줄 (<see cref="UnlockRowView"/>). main에는 이 파일이 없음 (자리만 비어 있음).</summary>
    public sealed partial class ResearchScreen
    {
        partial void CreateTopLeftRow(ref ITopLeftRow row)
        {
            row = UnlockRowView.Create(_c.Ui, _researchPage, _c.Sim);
        }
    }
}
