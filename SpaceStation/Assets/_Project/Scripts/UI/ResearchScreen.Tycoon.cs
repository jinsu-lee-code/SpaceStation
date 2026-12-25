namespace SpaceStation.UI
{
    /// <summary>
    /// 타이쿤판 연구 화면 ⑤: 왼쪽 위 끼움 자리에 해금 줄 (<see cref="UnlockRowView"/>). main에는 이 파일이 없음 (자리만 비어 있음).
    /// 4a R3 (2026-12-07): 해금 줄을 <see cref="ResearchLabEntry"/>로 감싸 연구소가 없을 때 가운데 안내 카드 + [연구소 짓기].
    /// </summary>
    public sealed partial class ResearchScreen
    {
        partial void CreateTopLeftRow(ref ITopLeftRow row)
        {
            row = new ResearchLabEntry(UnlockRowView.Create(_c.Ui, _researchPage, _c.Sim), this, _c.Ui, _researchPage, _c.Sim);
        }
    }
}
