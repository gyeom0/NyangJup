using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Canvas 직속 오브젝트에 붙이기 (항상 최상단)
// 인스펙터: Panel, MessageText, ConfirmButton, CancelButton 연결
public class ConfirmDialog : MonoBehaviour
{
  public static ConfirmDialog Instance { get; private set; }

  [Header("연결")]
  public GameObject Panel;
  public TextMeshProUGUI MessageText;
  public Button ConfirmButton;
  public Button CancelButton;

  Action onConfirm; //Action : 함수 타입
  Action onCancel;

  void Awake()
  {
    Instance = this;
    Panel.SetActive(false);
  }

  // ── 외부에서 호출 ──────────────────────────────

  public void Show(string message, Action onConfirm = null, Action onCancel = null)
  {
    this.onConfirm = onConfirm;
    this.onCancel = onCancel;

    MessageText.text = message;
    Panel.SetActive(true);
  }

  // ── 버튼 OnClick에 연결 ─────────────────────────

  public void OnClickConfirm()
  {
    Panel.SetActive(false);
    onConfirm?.Invoke(); // ?. : null 조건 연산자 onConfirm이 null이면 무시 (에러 방지)
  }                      // .Invoke() : 

  public void OnClickCancel()
  {
    Panel.SetActive(false);
    onCancel?.Invoke();
  }
}
