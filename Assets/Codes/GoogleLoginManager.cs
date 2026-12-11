using System;
using UnityEngine;
using Firebase.Auth;

// 아이폰의 Google 로그인 창을 띄우고, 받은 증명서를 Firebase에 넘기는 관리자
// 플러그인의 GoogleSignInManager와 같은 오브젝트에 붙임
// (오브젝트 이름이 꼭 "GoogleSignInManager"여야 아이폰이 결과를 돌려줄 수 있음)
[RequireComponent(typeof(GoogleSignInManager))]
public class GoogleLoginManager : MonoBehaviour
{
  public static GoogleLoginManager Instance { get; private set; }

  const string LOG_PREFIX = "[Google]";

  // 로그인이 끝나면 불러 줄 함수 (진행 중일 때만 들어 있음)
  Action<bool> pendingCallback;

  // 이 기기에서 Google 로그인을 쓸 수 있는지 (아이폰만 가능, 에디터는 불가)
  public bool IsSupported => Application.platform == RuntimePlatform.IPhonePlayer;

  void Awake()
  {
    if (Instance != null)
    {
      Destroy(this);
      return;
    }
    Instance = this;
  }

  void OnEnable()
  {
    GoogleSignInManager.OnSignInSuccess += OnGoogleSignInSuccess;
    GoogleSignInManager.OnSignInError += OnGoogleSignInError;
  }

  void OnDisable()
  {
    GoogleSignInManager.OnSignInSuccess -= OnGoogleSignInSuccess;
    GoogleSignInManager.OnSignInError -= OnGoogleSignInError;
  }

  // Google 로그인 시작. 끝나면 onComplete(성공 여부)를 부름
  public void Login(Action<bool> onComplete)
  {
    if (!IsSupported || GoogleSignInManager.Instance == null)
    {
      Debug.LogWarning($"{LOG_PREFIX} 이 기기에서는 Google 로그인을 쓸 수 없어요 (아이폰에서 테스트)");
      onComplete?.Invoke(false);
      return;
    }

    pendingCallback = onComplete;
    GoogleSignInManager.Instance.StartSignIn();
  }

  void OnGoogleSignInSuccess(string idToken)
  {
    // Google은 신분증(idToken)만 주면 됨. 두 번째 값(accessToken)은 이 플러그인이 안 줘서 null
    Credential firebaseCredential = GoogleAuthProvider.GetCredential(idToken, null);
    FirebaseManager.Instance.LinkOrSignInWithCredential(firebaseCredential, FinishLogin);
  }

  void OnGoogleSignInError(string errorMessage)
  {
    Debug.LogWarning($"{LOG_PREFIX} 로그인 실패: {errorMessage}");
    FinishLogin(false);
  }

  // 유저가 Google 창을 닫으면 아이폰이 이 이름으로 직접 부름
  // 플러그인 C#에는 이 함수가 없어서, 여기서 받아야 화면이 멈추지 않음
  void HandleSignInCancelled(string unusedMessage)
  {
    Debug.Log($"{LOG_PREFIX} 유저가 로그인을 취소했어요");
    FinishLogin(false);
  }

  void FinishLogin(bool isSuccess)
  {
    Action<bool> callback = pendingCallback;
    pendingCallback = null;
    callback?.Invoke(isSuccess);
  }
}
