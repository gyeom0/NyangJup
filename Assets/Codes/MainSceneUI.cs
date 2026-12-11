using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class MainSceneUI : MonoBehaviour
{
  public TextMeshProUGUI baitCountText;

  // [임시] 개발용 미끼 추가 치트 — 출시 전에 false로 바꾸거나 지울 것
  const bool ENABLE_BAIT_CHEAT = true;
  const int CHEAT_TAP_COUNT = 5;             // 미끼 글자를 이만큼 연속으로 누르면 미끼 추가
  const float CHEAT_TAP_MAX_GAP = 0.5f;      // 탭 사이가 이 초보다 길면 처음부터 다시 셈
  const int CHEAT_BAIT_AMOUNT = 10;          // 한 번에 추가할 미끼 수
  int cheatTapCount = 0;
  float lastCheatTapTime = 0f;

  // [임시] 테스트용 로그아웃 — 화면을 빠르게 5번 누르면 로그아웃. 설정 화면 만들면 그쪽 버튼으로 옮기고 지울 것
  const bool ENABLE_SIGN_OUT_TAP = true;
  int signOutTapCount = 0;
  float lastSignOutTapTime = 0f;

  void Start()
  {
    UpdateBaitUI();
    GameManager.Instance.OnCurrencyChanged += UpdateBaitUI; // 재화 방송 듣기 시작
  }

  void OnDestroy()
  {
    // 씬을 떠날 때 방송 듣기를 멈춤 (안 하면 사라진 화면을 그리려다 에러가 남)
    if (GameManager.Instance != null)
      GameManager.Instance.OnCurrencyChanged -= UpdateBaitUI;
  }

  void Update()
  {
    if (ENABLE_BAIT_CHEAT)
      CheckBaitCheatTap();

    if (ENABLE_SIGN_OUT_TAP)
      CheckSignOutTap();

    if (Input.GetKeyDown(KeyCode.Space))
    {
      GameManager.Instance.AddBait(1);
      UpdateBaitUI();
    }

    if (Input.GetKeyDown(KeyCode.R))
    {
      GameManager.Instance.ResetData();
      UpdateBaitUI();
    }
  }

  public void OnClickCameraButton()
  {
    GameManager.Instance.GoToCameraScene();
  }

  public void OnClickCollectionButton()
  {
    GameManager.Instance.GoToCollectionScene();
  }

  // [임시] 미끼 글자를 빠르게 연속으로 누르면 미끼 추가
  void CheckBaitCheatTap()
  {
    // 폰 터치도 Unity가 마우스 클릭으로 같이 알려줘서, 에디터와 폰 둘 다 이 한 줄로 됨
    if (!Input.GetMouseButtonDown(0))
      return;

    // 누른 곳이 미끼 글자 위인지 확인 (Canvas가 Screen Space - Overlay라서 카메라는 null)
    bool isOnBaitText = RectTransformUtility.RectangleContainsScreenPoint(
      baitCountText.rectTransform, Input.mousePosition, null);
    if (!isOnBaitText)
      return;

    // 지난번 탭과 시간 간격이 너무 길면 처음부터 다시 셈
    if (Time.time - lastCheatTapTime > CHEAT_TAP_MAX_GAP)
      cheatTapCount = 0;

    cheatTapCount++;
    lastCheatTapTime = Time.time;

    if (cheatTapCount >= CHEAT_TAP_COUNT)
    {
      GameManager.Instance.AddBait(CHEAT_BAIT_AMOUNT);
      UpdateBaitUI();
      cheatTapCount = 0;
    }
  }

  // [임시] 화면(미끼 글자 말고 아무 곳)을 빠르게 연속으로 누르면 로그아웃
  void CheckSignOutTap()
  {
    if (!Input.GetMouseButtonDown(0))
      return;

    // 미끼 글자 위의 탭은 미끼 치트용이라 세지 않음 (치트 쓰다가 로그아웃되지 않게)
    bool isOnBaitText = RectTransformUtility.RectangleContainsScreenPoint(
      baitCountText.rectTransform, Input.mousePosition, null);
    if (isOnBaitText)
      return;

    // 미끼 치트와 같은 규칙: 이 횟수만큼, 탭 사이가 이 시간 안이어야 함
    if (Time.time - lastSignOutTapTime > CHEAT_TAP_MAX_GAP)
      signOutTapCount = 0;

    signOutTapCount++;
    lastSignOutTapTime = Time.time;

    if (signOutTapCount >= CHEAT_TAP_COUNT)
    {
      signOutTapCount = 0;
      FirebaseManager.Instance?.SignOut();
    }
  }

  void UpdateBaitUI()
  {
    baitCountText.text = $"미끼: {GameManager.Instance.BaitCount}개";
  }
}