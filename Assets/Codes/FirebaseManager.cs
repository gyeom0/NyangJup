using System.Collections.Generic;
using UnityEngine;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using Firebase.Firestore;

// Firebase 연결과 로그인을 맡는 관리자. 씬이 바뀌어도 사라지지 않고 하나만 존재함
public class FirebaseManager : MonoBehaviour
{
  public static FirebaseManager Instance { get; private set; }

  const string LOG_PREFIX = "[Firebase]";

  // 서버 사물함 이름표 (보안 규칙의 /users/{userId}와 같아야 함)
  const string USERS_COLLECTION = "users";
  public const string FIELD_NAME = "name";
  public const string FIELD_BAIT = "bait";
  public const string FIELD_FOOD = "food";
  public const string FIELD_CHURU = "churu";
  public const string FIELD_TOTAL_CATS = "totalCats";
  const string FIELD_CREATED_AT = "createdAt";

  FirebaseAuth auth;
  FirebaseFirestore firestore;

  // Firebase 준비와 로그인이 모두 끝났는지 (다른 코드는 이게 true일 때 서버를 써야 함)
  public bool IsReady { get; private set; }

  // 준비가 끝나는 순간 울리는 방송 (로그인 화면이 버튼을 켜는 데 씀)
  public event System.Action OnReady;

  void MarkReady()
  {
    IsReady = true;
    OnReady?.Invoke();
  }

  // 지금 로그인한 사용자의 고유 번호. 로그인 전이면 null
  public string UserId => auth?.CurrentUser?.UserId;

  // Apple·Google 같은 계정이 연결돼 있는지 (게스트만이면 false)
  public bool IsLinkedAccount => auth?.CurrentUser != null && !auth.CurrentUser.IsAnonymous;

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
      firestore = FirebaseFirestore.DefaultInstance;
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

  // ③ 로그인 끝 → 내 사물함 열어 보기
  void OnSignedIn()
  {
    Debug.Log($"{LOG_PREFIX} 로그인 완료! UID: {UserId}");
    LoadOrCreateUserData();
  }

  // ⑦ Apple·Google 같은 계정 증명서로 로그인
  //    게스트면 지금 계정에 연결(UID·사물함 그대로), 이미 그 계정으로 가입한 사람이면 그 계정으로 로그인
  public void LinkOrSignInWithCredential(Credential credential, System.Action<bool> onComplete)
  {
    FirebaseUser currentUser = auth.CurrentUser;
    if (currentUser == null)
    {
      SignInWithCredential(credential, onComplete);
      return;
    }

    currentUser.LinkWithCredentialAsync(credential).ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        // 앱을 다시 깔았을 때처럼 그 계정이 이미 다른 UID에 연결돼 있으면 연결이 실패함 → 그 계정으로 로그인
        Debug.LogWarning($"{LOG_PREFIX} 계정 연결 실패, 기존 계정으로 로그인 시도: {task.Exception?.GetBaseException().Message}");
        SignInWithCredential(credential, onComplete);
        return;
      }
      Debug.Log($"{LOG_PREFIX} 게스트 계정에 연결 완료! UID 그대로: {UserId}");
      onComplete?.Invoke(true);
    });
  }

  // ⑧ 로그아웃 → 폰 기록 초기화 → 새 게스트로 로그인 → 로그인 화면으로
  //    (앱을 지워도 로그인 정보는 아이폰 키체인에 남기 때문에, 계정을 바꾸려면 이게 필요함)
  public void SignOut()
  {
    auth.SignOut();
    IsReady = false; // 새 사물함 준비 전까지 서버 저장 막기 (이전 계정 값이 새 계정에 들어가지 않게)
    Debug.Log($"{LOG_PREFIX} 로그아웃 완료");

    // 이전 계정의 미끼·고양이 수를 지워서 새 게스트 사물함이 기본값으로 시작하게 함
    GameManager.Instance?.ResetData();
    PlayerPrefs.DeleteKey(LoginSceneUI.KEY_HAS_CHOSEN_START);
    PlayerPrefs.Save();

    SignInAsGuest();
    GameManager.Instance?.GoToLoginScene();
  }

  void SignInWithCredential(Credential credential, System.Action<bool> onComplete)
  {
    auth.SignInWithCredentialAsync(credential).ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        Debug.LogError($"{LOG_PREFIX} 계정 로그인 실패: {task.Exception}");
        onComplete?.Invoke(false);
        return;
      }
      Debug.Log($"{LOG_PREFIX} 기존 계정으로 로그인! UID: {UserId}");

      // UID가 바뀌었으니 그 사람의 사물함을 다시 불러옴
      IsReady = false;
      LoadOrCreateUserData(onComplete);
    });
  }

  // ④ 서버의 내 사물함(users/내UID)을 열어 봄. 없으면 새로 만듦. 다 끝나면 onLoaded(성공 여부)를 부름
  void LoadOrCreateUserData(System.Action<bool> onLoaded = null)
  {
    DocumentReference userDocument = firestore.Collection(USERS_COLLECTION).Document(UserId);

    userDocument.GetSnapshotAsync().ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        Debug.LogError($"{LOG_PREFIX} 사물함 열기 실패: {task.Exception}");
        onLoaded?.Invoke(false);
        return;
      }

      DocumentSnapshot snapshot = task.Result;
      if (snapshot.Exists)
      {
        Dictionary<string, object> userData = snapshot.ToDictionary();
        Debug.Log($"{LOG_PREFIX} 사물함 불러옴");
        GameManager.Instance?.ApplyServerData(userData);
        MarkReady();
        onLoaded?.Invoke(true);
      }
      else
      {
        CreateUserData(userDocument, onLoaded);
      }
    });
  }

  // ⑥ 바뀐 값을 서버 사물함에 저장. 사물함 준비 전에는 저장하지 않음 (서버 기록을 옛날 폰 값으로 덮어쓰지 않게)
  public void SaveUserData(Dictionary<string, object> changedFields)
  {
    if (!IsReady)
      return;

    firestore.Collection(USERS_COLLECTION).Document(UserId).UpdateAsync(changedFields).ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        Debug.LogError($"{LOG_PREFIX} 서버 저장 실패: {task.Exception}");
        return;
      }
      Debug.Log($"{LOG_PREFIX} 서버 저장 완료");
    });
  }

  // ⑤ 처음 온 사람: 폰에 있던 기록을 그대로 담아 새 사물함을 만듦 (기존 미끼·고양이 수 유지)
  void CreateUserData(DocumentReference userDocument, System.Action<bool> onCreated)
  {
    GameManager game = GameManager.Instance;
    Dictionary<string, object> newUserData = new Dictionary<string, object>
    {
      { FIELD_NAME, game != null ? game.PlayerName : GameManager.DEFAULT_PLAYER_NAME },
      { FIELD_BAIT, game != null ? game.BaitCount : GameManager.START_BAIT },
      { FIELD_FOOD, GameManager.START_FOOD },
      { FIELD_CHURU, GameManager.START_CHURU },
      { FIELD_TOTAL_CATS, game != null ? game.TotalCats : 0 },
      { FIELD_CREATED_AT, FieldValue.ServerTimestamp }, // 서버 시계로 가입 시각 기록
    };

    userDocument.SetAsync(newUserData).ContinueWithOnMainThread(task =>
    {
      if (task.IsCanceled || task.IsFaulted)
      {
        Debug.LogError($"{LOG_PREFIX} 사물함 만들기 실패: {task.Exception}");
        onCreated?.Invoke(false);
        return;
      }
      Debug.Log($"{LOG_PREFIX} 새 사물함 만들기 완료!");
      MarkReady();
      onCreated?.Invoke(true);
    });
  }
}
