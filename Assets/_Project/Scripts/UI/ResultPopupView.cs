using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 런 종료 정산 팝업. 단일 팝업이라 별도 Presenter를 두지 않고 View가
/// GameFlowController의 RunEnded/StateChanged를 구독해 표시와 버튼 클릭 전달만 담당한다.
/// 경제·저장 계산은 GameFlowController가 계산한 RunResult를 그대로 보여 준다.
/// </summary>
public sealed class ResultPopupView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject _root;

    [Header("Texts")]
    [SerializeField] private Text _titleText;
    [SerializeField] private Text _oresBrokenText;
    [SerializeField] private Text _goldEarnedText;
    [SerializeField] private Text _xpText;

    [Header("Buttons")]
    [SerializeField] private Button _toHubButton;
    [SerializeField] private Button _runAgainButton;
    [SerializeField] private Button _autoRunButton;

    private GameFlowController _flow;
    private RunResult _lastResult;
    private bool _hasResult;

    public void Initialize(GameFlowController flow)
    {
        if (flow == null)
        {
            Debug.LogError("ResultPopupView에 GameFlowController를 연결하세요.", this);
            return;
        }

        Detach();

        _flow = flow;
        _hasResult = false;
        _flow.RunEnded += HandleRunEnded;
        _flow.StateChanged += HandleStateChanged;

        if (_toHubButton != null)
        {
            _toHubButton.onClick.AddListener(HandleToHubClicked);
        }

        if (_runAgainButton != null)
        {
            _runAgainButton.onClick.AddListener(HandleRunAgainClicked);
        }

        if (_autoRunButton != null)
        {
            _autoRunButton.onClick.AddListener(HandleAutoRunClicked);
        }

        if (_root != null)
        {
            _root.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        Detach();
    }

    private void Detach()
    {
        if (_flow != null)
        {
            _flow.RunEnded -= HandleRunEnded;
            _flow.StateChanged -= HandleStateChanged;
            _flow = null;
        }

        if (_toHubButton != null)
        {
            _toHubButton.onClick.RemoveListener(HandleToHubClicked);
        }

        if (_runAgainButton != null)
        {
            _runAgainButton.onClick.RemoveListener(HandleRunAgainClicked);
        }

        if (_autoRunButton != null)
        {
            _autoRunButton.onClick.RemoveListener(HandleAutoRunClicked);
        }
    }

    private void HandleRunEnded(RunResult result)
    {
        // 실제 표시는 StateChanged가 Result일 때만 한다 (오토 런 재시작은 Result를 거치지 않는다).
        _lastResult = result;
        _hasResult = true;
    }

    private void HandleStateChanged(GameFlowState state)
    {
        if (state == GameFlowState.Result)
        {
            Show();
            return;
        }

        if (_root != null)
        {
            _root.SetActive(false);
        }
    }

    private void Show()
    {
        if (!_hasResult || _root == null)
        {
            return;
        }

        RunResult result = _lastResult;
        if (_titleText != null)
        {
            _titleText.text = result.isBoardCleared ? "BOARD CLEAR!" : "RUN ENDED";
        }

        if (_oresBrokenText != null)
        {
            _oresBrokenText.text = "Ores Broken  " + result.oresBroken;
        }

        if (_goldEarnedText != null)
        {
            _goldEarnedText.text = "Ores Collected  +" + result.oresCollected;
        }

        if (_xpText != null)
        {
            _xpText.text = result.clearBonusXp > 0
                ? "XP  +" + result.oreXp + "  (Clear Bonus +" + result.clearBonusXp + ")"
                : "XP  +" + result.oreXp;
        }

        _root.SetActive(true);
    }

    private void HandleToHubClicked()
    {
        if (_flow != null)
        {
            _flow.RequestGoToHub();
        }
    }

    private void HandleRunAgainClicked()
    {
        if (_flow != null)
        {
            _flow.RequestRunAgain();
        }
    }

    private void HandleAutoRunClicked()
    {
        if (_flow != null)
        {
            _flow.RequestAutoRun();
        }
    }
}
