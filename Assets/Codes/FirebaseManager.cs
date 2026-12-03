using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;

// Firebase 연결과 로그인을 맡는 관리자. 씬이 바뀌어도 사라지지 않고 하나만 존재함
public class FirebaseManager : MonoBehaviour
{
  public static FirebaseManager Instance { get; private set; }

  const string LOG_PREFIX = "[Firebase]";

  FirebaseAuth auth;

  // Firebase 준비와 로그인이 모두 끝났는지 (다른 코드는 이게 true일 때 서버를 써야 함)
  public bool IsReady { get; private set; }

  // 지금 로그인한 사용자의 고유 번호. 로그인 전이면 null
  public string UserId => auth?.CurrentUser?.UserId;

  void Awake()
  {
    // 이미 하나 있으면 새로 생긴 건 지움 (씬을 다시 열 때 중복 방지)
    if (Instance != null)
    {
      Destroy(gameObject);
      return;
    }
    Instance = this;
    DontDestroyOnLoad(gameObject);
  }

  void Start()
  {
    // ① 이 기기에서 Firebase를 쓸 수 있는지 먼저 확인
    FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
    {
      if (task.Result != DependencyStatus.Available)
      {
        Debug.LogError($"{LOG_PREFIX} 준비 실패: {task.Result}");
        return;
      }

      auth = FirebaseAuth.DefaultInstance;
      SignInAsGuest();
    });
  }

  // ② 게스트(익명)로 로그인. 이미 로그인돼 있으면 그대로 씀
  void SignInAsGuest()
  {
    if (auth.CurrentUser != null)
    {
      OnSignedIn();
      return;
    }

    auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        Debug.LogError($"{LOG_PREFIX} 게스트 로그인 실패: {task.Exception}");
        return;
      }
      OnSignedIn();
    });
  }

  // ③ 로그인 끝
  void OnSignedIn()
  {
    IsReady = true;
    Debug.Log($"{LOG_PREFIX} 로그인 완료! UID: {UserId}");
  }
}
