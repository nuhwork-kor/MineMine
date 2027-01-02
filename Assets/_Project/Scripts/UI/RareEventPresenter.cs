using System;

public sealed class RareEventPresenter : IDisposable
{
    private RareEventView _view;
    private RareEventController _controller;

    public void Initialize(RareEventView view, RareEventController controller)
    {
        Dispose();
        if (view == null || controller == null)
        {
            return;
        }

        _view = view;
        _controller = controller;
        _controller.CloseUpStarted += _view.Show;
        _controller.CrackStageChanged += _view.SetCrackStage;
        _controller.JackpotAwarded += HandleJackpotAwarded;
        _controller.Closed += _view.Hide;
        _view.TapAreaClicked += _controller.RegisterTap;
        _view.Hide();
    }

    private void HandleJackpotAwarded(OreDataSO data, int oreAmount, int bonusXp)
    {
        _view.ShowJackpot(oreAmount, bonusXp);
    }

    public void Dispose()
    {
        if (_view is null)
        {
            return;
        }

        _controller.CloseUpStarted -= _view.Show;
        _controller.CrackStageChanged -= _view.SetCrackStage;
        _controller.JackpotAwarded -= HandleJackpotAwarded;
        _controller.Closed -= _view.Hide;
        _view.TapAreaClicked -= _controller.RegisterTap;
        if (_view != null)
        {
            _view.Hide();
        }

        _view = null;
        _controller = null;
    }
}
