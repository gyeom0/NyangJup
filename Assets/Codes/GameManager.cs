using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

public class GameManager : MonoBehaviour
{
  public static GameManager Instance { get; private set; }
  public GameState CurrentGameState { get; private set; } = GameState.Main;

  public enum GameState
  {
    Main,
    Camera,
    Collection,
    CatProfile
  }
  public List<CatData> CaughtCats = new List<CatData>();

  public Texture2D CapturedCatTexture;

  // 처음 시작할 때 주는 값
  public const string DEFAULT_PLAYER_NAME = "집사";
  public const int START_BAIT = 10;
  public const int START_FOOD = 0;
  public const int START_CHURU = 0;

  public string PlayerName { get; private set; } = DEFAULT_PLAYER_NAME;
  public int BaitCount { get; private set; } = START_BAIT;
  public int TotalCats { get; private set; } = 0;
  public int FoodCount { get; private set; } = START_FOOD;   // 사료 (골드)
  public int ChuruCount { get; private set; } = START_CHURU; // 츄르 (다이아)

  // 재화(미끼·사료·츄르)가 바뀔 때마다 울리는 방송. 화면은 이걸 듣고 숫자를 다시 그림
  public event System.Action OnCurrencyChanged;

  const string KEY_PLAYER_NAME = "PlayerName";
  const string KEY_BAIT_COUNT = "BaitCount";
  const string KEY_TOTAL_CATS = "TotalCats";

  void Awake()
  {
    if (Instance == null)
    {
      Instance = this;
      DontDestroyOnLoad(gameObject); // 씬 이동해도 파괴금지
      LoadData();
    }
    else
    {
      Destroy(gameObject); // 이미 존재하면 파괴
    }
  }

  public void ResetData()
  {
    BaitCount = START_BAIT;
    TotalCats = 0;
    SaveData();
    OnCurrencyChanged?.Invoke();
  }

  public void SaveData()
  {
    PlayerPrefs.SetString(KEY_PLAYER_NAME, PlayerName);
    PlayerPrefs.SetInt(KEY_BAIT_COUNT, BaitCount);
    PlayerPrefs.SetInt(KEY_TOTAL_CATS, TotalCats);
    PlayerPrefs.Save();

    // 서버 사물함에도 같은 값 저장 (서버 준비 전이면 FirebaseManager가 알아서 건너뜀)
    FirebaseManager.Instance?.SaveUserData(BuildServerData());

    Debug.Log("[GameManager] 저장 완료");
  }

  // 서버에 보낼 값 묶음
  Dictionary<string, object> BuildServerData()
  {
    return new Dictionary<string, object>
    {
      { FirebaseManager.FIELD_NAME, PlayerName },
      { FirebaseManager.FIELD_BAIT, BaitCount },
      { FirebaseManager.FIELD_FOOD, FoodCount },
      { FirebaseManager.FIELD_CHURU, ChuruCount },
      { FirebaseManager.FIELD_TOTAL_CATS, TotalCats },
    };
  }

  public void LoadData()
  {
    PlayerName = PlayerPrefs.GetString(KEY_PLAYER_NAME, DEFAULT_PLAYER_NAME);
    BaitCount = PlayerPrefs.GetInt(KEY_BAIT_COUNT, START_BAIT);
    TotalCats = PlayerPrefs.GetInt(KEY_TOTAL_CATS, 0);

    string path = Path.Combine(Application.persistentDataPath, "cats.json"); // 파일 경로
    if (File.Exists(path)) // 파일 있을 때만 불러오기
    {
      CatDataList list = JsonUtility.FromJson<CatDataList>(File.ReadAllText(path)); // JSON -> 객체
      CaughtCats = list.cats; // 불러온 리스트 게임에 적용
    }

    Debug.Log($"[GameManager] 불러오기 완료 - {PlayerName}, 미끼: {BaitCount}개");
  }

  // 서버 사물함에서 받아 온 값을 게임에 적용 (서버가 진짜 기록)
  public void ApplyServerData(Dictionary<string, object> userData)
  {
    PlayerName = ReadString(userData, FirebaseManager.FIELD_NAME, PlayerName);
    BaitCount = ReadInt(userData, FirebaseManager.FIELD_BAIT, BaitCount);
    FoodCount = ReadInt(userData, FirebaseManager.FIELD_FOOD, FoodCount);
    ChuruCount = ReadInt(userData, FirebaseManager.FIELD_CHURU, ChuruCount);
    TotalCats = ReadInt(userData, FirebaseManager.FIELD_TOTAL_CATS, TotalCats);

    SaveData(); // 폰에도 같은 값으로 맞춰 둠
    OnCurrencyChanged?.Invoke();
    Debug.Log($"[GameManager] 서버 값 적용 - 미끼 {BaitCount}, 사료 {FoodCount}, 츄르 {ChuruCount}");
  }

  // 사물함에 그 칸이 없으면 원래 값을 그대로 씀
  static int ReadInt(Dictionary<string, object> userData, string field, int fallback)
  {
    return userData.TryGetValue(field, out object value) ? System.Convert.ToInt32(value) : fallback;
  }

  static string ReadString(Dictionary<string, object> userData, string field, string fallback)
  {
    return userData.TryGetValue(field, out object value) ? value as string ?? fallback : fallback;
  }

  public void SaveCats()
  {
    CatDataList list = new CatDataList(); // 빈 보관함 만들기
    list.cats = CaughtCats; // 고양이 리스트 담기
    File.WriteAllText(Path.Combine(Application.persistentDataPath, "cats.json"), JsonUtility.ToJson(list));
  }

  public bool UseBait(int amount = 1)
  {
    if (BaitCount < amount)
    {
      Debug.Log("[GameManager] 미끼 부족");
      return false;
    }
    else
    {
      BaitCount -= amount;
      SaveData();
      OnCurrencyChanged?.Invoke();
      Debug.Log($"[GameManager] 미끼 사용 - {amount}개, 남은 미끼: {BaitCount}개");
      return true;
    }
  }

  public void AddBait(int amount)
  {
    BaitCount += amount;
    SaveData();
    OnCurrencyChanged?.Invoke();
    Debug.Log($"[GameManager] 미끼 획득 - {amount}개, 총 미끼: {BaitCount}개");
  }

  public void AddCat(CatData catData)
  {
    // TODO(서버): 고유 ID는 서버에서 발급·검증. 지금은 화면 확인용 임시 값.
    if (catData.id == 0)
      catData.id = UnityEngine.Random.Range(10000, 100000);

    CaughtCats.Add(catData);
    TotalCats++;
    SaveData();
    SaveCats();
    Debug.Log($"[GameManager] 고양이 획득! 도감 고양이 수: {TotalCats}");
  }

  const string LOGIN_SCENE_NAME = "LoginScene";

  // 로그아웃 뒤 로그인 화면으로 돌아갈 때 씀
  public void GoToLoginScene()
  {
    SceneManager.LoadScene(LOGIN_SCENE_NAME);
  }

  public void GoToMainScene()
  {
    CurrentGameState = GameState.Main;
    SceneManager.LoadScene("MainScene");
  }
  public void GoToCameraScene()
  {

    CurrentGameState = GameState.Camera;
    SceneManager.LoadScene("CameraScene");
  }
  public void GoToCollectionScene()
  {
    CurrentGameState = GameState.Collection;
    SceneManager.LoadScene("CollectionScene");
  }

  public void GoToCatProfileScene()
  {
    CurrentGameState = GameState.CatProfile;
    SceneManager.LoadScene("CatProfileScene");
  }

  void OnApplicationPause(bool pauseStatus) //백그라운드 시 자동저장
  {
    if (pauseStatus) SaveData();
  }

  void OnApplicationQuit() // 종료 시 자동저장
  {
    SaveData();
  }
}
