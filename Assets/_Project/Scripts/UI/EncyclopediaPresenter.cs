using System;

public sealed class EncyclopediaPresenter : IDisposable
{
    private EncyclopediaView _view;
    private OreMasteryService _mastery;

    public void Initialize(EncyclopediaView view, OreMasteryService mastery)
    {
        Dispose();
        _view = view;
        _mastery = mastery;
        _view.OreLevelUpClicked += HandleLevelUp;
        _view.LevelUpAllClicked += HandleLevelUpAll;
        _mastery.MasteryChanged += Refresh;
        Refresh();
    }

    public void Dispose()
    {
        if (_view is null)
        {
            return;
        }

        _view.OreLevelUpClicked -= HandleLevelUp;
        _view.LevelUpAllClicked -= HandleLevelUpAll;
        _mastery.MasteryChanged -= Refresh;
        _view = null;
    }

    private void HandleLevelUp(string oreId) => _mastery.TryLevelUp(oreId);
    private void HandleLevelUpAll() => _mastery.LevelUpAll();

    private void Refresh()
    {
        for (int i = 0; i < _view.Ores.Count; i++)
        {
            OreDataSO ore = _view.Ores[i];
            if (ore == null)
            {
                _view.SetRow(i, "-", false);
                continue;
            }

            int level = _mastery.GetMasteryLevel(ore.Id);
            int collected = _mastery.GetCollectedCount(ore.Id);
            long required = (level + 1L) * _mastery.GetXpPerLevel(ore.Id);
            string text = $"{ore.DisplayName}  Lv {level}  {collected}/{required}";
            _view.SetRow(i, text, _mastery.CanLevelUp(ore.Id));
        }

        _view.SetLevelUpAll(_mastery.HasAnyLevelUpAvailable());
    }
}
