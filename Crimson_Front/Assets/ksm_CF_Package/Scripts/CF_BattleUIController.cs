using UnityEngine;
using TMPro;

public enum BattleUIState { Main, Angle, Power, Move }

public class CF_BattleUIController : MonoBehaviour
{
    [Header("Main Panels")]
    public GameObject panelMain;
    [Header("Angle Panels")]
    public GameObject panelAngle;
    public GameObject AngleIndicator;
    [Header("Power Panels")]
    public GameObject panelPower;
    public GameObject DamageBar;
    [Header("Move Panels")]
    public GameObject panelMove;
    [Header("Turn Text")]
    public TextMeshProUGUI turnText;

    public void SetState(BattleUIState s){
        panelMain.SetActive(s==BattleUIState.Main);
        panelAngle.SetActive(s == BattleUIState.Angle);
        AngleIndicator.SetActive(s==BattleUIState.Angle);
        panelPower.SetActive(s == BattleUIState.Power);
        DamageBar.SetActive(s==BattleUIState.Power);
        panelMove.SetActive(s==BattleUIState.Move);
    }

    void Start() { SetState(BattleUIState.Main); }
    
    public void OnClickToMain()  => SetState(BattleUIState.Main);
    public void OnClickToAngle() => SetState(BattleUIState.Angle);
    public void OnClickToPower() => SetState(BattleUIState.Power);
    public void OnClickToMove()  => SetState(BattleUIState.Move);

}
