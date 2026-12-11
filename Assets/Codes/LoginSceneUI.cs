using UnityEngine;
using UnityEngine.UI;
using TMPro;

// 로그인 화면: 서버 준비가 끝나면 버튼을 켜고, 고른 방법으로 시작함
public class LoginSceneUI : MonoBehaviour
{
  public Button appleLoginButton;
  public Button googleLoginButton;
  public Button guestStartButton;
  public TextMeshProUGUI statusText;

  const string CONNECTING_MESSAGE = "서버에 연결하는 중...";

  // 한 번이라도 시작 방법을 고른 적 있는지 폰에 기억해 두는 이름표 (1이면 다음부터 로그인 화면 건너뜀)
  // 로그아웃할 때 FirebaseManager가 이 이름표를 지워서 다음에 로그인 화면이 다시 나오게 함
  public const string KEY_HAS_CHOSEN_START = "HasChosenStart";
  const int CHOSEN = 1;
  const string APPLE_LOGGING_IN_MESSAGE = "Apple 로그인 중...";
  const string APPLE_FAILED_MESSAGE = "Apple 로그인을 하지 못했어요. 다시 시도해 주세요";
  const string APPLE_UNSUPPORTED_MESSAGE = "Apple 로그인은 아이폰에서만 할 수 있어요";
  const string GOOGLE_LOGGING_IN_MESSAGE = "Google 로그인 중...";
  const string GOOGLE_FAILED_MESSAGE = "Google 로그인을 하지 못했어요. 다시 시도해 주세요";
  const string GOOGLE_UNSUPPORTED_MESSAGE = "Google 로그인은 아이폰에서만 할 수 있어요";

  void Start()
  {
    SetButtonsInteractable(false);
    statusText.text = CONNECTING_MESSAGE;

    // 이미 준비돼 있으면 바로, 아니면 준비 방송을 기다림
    if (FirebaseManager.Instance != null && FirebaseManager.Instance.IsReady)
      OnServerReady();
    else if (FirebaseManager.Instance != null)
      FirebaseManager.Instance.OnReady += OnServerReady;
  }

  void OnDestroy()
  {
    if (FirebaseManager.Instance != null)
      FirebaseManager.Instance.OnReady -= OnServerReady;
  }

  void OnServerReady()
  {
    // 이미 시작해 본 사람이거나 계정이 연결돼 있으면 로그인 화면 없이 바로 메인으로
    if (HasChosenStartBefore() || FirebaseManager.Instance.IsLinkedAccount)
    {
      GoToMain();
      return;
    }

    SetButtonsInteractable(true);
    statusText.text = "";
  }

  bool HasChosenStartBefore()
  {
    return PlayerPrefs.GetInt(KEY_HAS_CHOSEN_START, 0) == CHOSEN;
  }

  // 시작 방법을 골랐다고 기억하고 메인으로 이동
  void GoToMain()
  {
    PlayerPrefs.SetInt(KEY_HAS_CHOSEN_START, CHOSEN);
    PlayerPrefs.Save();
    GameManager.Instance.GoToMainScene();
  }

  void SetButtonsInteractable(bool interactable)
  {
    appleLoginButton.interactable = interactable;
    googleLoginButton.interactable = interactable;
    guestStartButton.interactable = interactable;
  }

  public void OnClickAppleLogin()
  {
    if (AppleLoginManager.Instance == null || !AppleLoginManager.Instance.IsSupported)
    {
      statusText.text = APPLE_UNSUPPORTED_MESSAGE;
      return;
    }

    SetButtonsInteractable(false);
    statusText.text = APPLE_LOGGING_IN_MESSAGE;

    AppleLoginManager.Instance.Login(isSuccess =>
    {
      if (isSuccess)
      {
        GoToMain();
        return;
      }
      SetButtonsInteractable(true);
      statusText.text = APPLE_FAILED_MESSAGE;
    });
  }

  public void OnClickGoogleLogin()
  {
    if (GoogleLoginManager.Instance == null || !GoogleLoginManager.Instance.IsSupported)
    {
      statusText.text = GOOGLE_UNSUPPORTED_MESSAGE;
      return;
    }

    SetButtonsInteractable(false);
    statusText.text = GOOGLE_LOGGING_IN_MESSAGE;

    GoogleLoginManager.Instance.Login(isSuccess =>
    {
      if (isSuccess)
      {
        GoToMain();
        return;
      }
      SetButtonsInteractable(true);
      statusText.text = GOOGLE_FAILED_MESSAGE;
    });
  }

  public void OnClickGuestStart()
  {
    GoToMain();
  }
}
