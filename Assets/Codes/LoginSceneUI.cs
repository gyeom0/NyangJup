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
  const string APPLE_NOT_READY_MESSAGE = "Apple 로그인은 곧 연결할게요";   // [임시] 플러그인 넣으면 지움
  const string GOOGLE_NOT_READY_MESSAGE = "Google 로그인은 곧 연결할게요"; // [임시] 플러그인 넣으면 지움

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
    SetButtonsInteractable(true);
    statusText.text = "";
  }

  void SetButtonsInteractable(bool interactable)
  {
    appleLoginButton.interactable = interactable;
    googleLoginButton.interactable = interactable;
    guestStartButton.interactable = interactable;
  }

  public void OnClickAppleLogin()
  {
    // TODO: Apple 로그인 플러그인 연결 후 게스트 계정에 Apple 계정 연결
    statusText.text = APPLE_NOT_READY_MESSAGE;
  }

  public void OnClickGoogleLogin()
  {
    // TODO: Google 로그인 플러그인 연결 후 게스트 계정에 Google 계정 연결
    statusText.text = GOOGLE_NOT_READY_MESSAGE;
  }

  public void OnClickGuestStart()
  {
    GameManager.Instance.GoToMainScene();
  }
}
