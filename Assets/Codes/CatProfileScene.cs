using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.IO;
using UnityEngine.Networking;

public class CatProfileScene : MonoBehaviour
{
  public RawImage CatImage;
  public TMP_InputField NameInputField;
  public TextMeshProUGUI DateText;
  public TextMeshProUGUI LocationText;
  public TextMeshProUGUI WarningText;
  bool locationReady = false;
  bool isShowingWarning = false;
  const string MSG_LOCATION_LOADING = "위치 불러오는 중...";
  const string MSG_NO_PERMISSION = "위치 권한이 없어요";
  const string MSG_LOCATION_FAILED = "위치 정보를 가져올 수 없어요";
  const string MSG_ADDRESS_FAILED = "주소를 가져올 수 없어요";
  const string MSG_NO_LOCATION = "위치 정보 없음";
  const int LOCATION_TIMEOUT_SECONDS = 10;

  IEnumerator Start()
  {
    CatImage.texture = GameManager.Instance.CapturedCatTexture;
    DateText.text = System.DateTime.Now.ToString("yyyy-MM-dd\nHH:mm");
    NameInputField.text = "야옹1";
    LocationText.text = MSG_LOCATION_LOADING;

    yield return StartCoroutine(GetLocation());
  }

  IEnumerator ShowWarning()
  {
    isShowingWarning = true;
    WarningText.gameObject.SetActive(true);
    yield return new WaitForSeconds(2f);
    WarningText.gameObject.SetActive(false);
    isShowingWarning = false;
  }

  public void OnClickSaveButton()
  {
    if (isShowingWarning) return;

    bool isDuplicate = GameManager.Instance.CaughtCats.Exists(c => c.name == NameInputField.text);
    if (isDuplicate)
    {
      StartCoroutine(ShowWarning());
      return;
    }

    CatData newCata = new CatData();
    newCata.name = NameInputField.text;
    newCata.date = DateText.text;
    newCata.location = locationReady ? LocationText.text : MSG_NO_LOCATION;

    string fileName = "cat_" + System.DateTime.Now.Ticks + ".png";
    string filePath = System.IO.Path.Combine(Application.persistentDataPath, fileName);
    System.IO.File.WriteAllBytes(filePath, GameManager.Instance.CapturedCatTexture.EncodeToPNG());
    newCata.photoPath = filePath;
    GameManager.Instance.AddCat(newCata);

    GameManager.Instance.GoToCollectionScene();
  }

  IEnumerator GetLocation()
  {
    if (!Input.location.isEnabledByUser)
    {
      LocationText.text = MSG_NO_PERMISSION;
      yield break;
    }

    Input.location.Start();

    int timeout = LOCATION_TIMEOUT_SECONDS;
    while (Input.location.status == LocationServiceStatus.Initializing && timeout > 0)
    {
      yield return new WaitForSeconds(1);
      timeout--;
    }

    if (Input.location.status != LocationServiceStatus.Running)
    {
      LocationText.text = MSG_LOCATION_FAILED;
      yield break;
    }

    float lat = Input.location.lastData.latitude;
    float lon = Input.location.lastData.longitude;
    yield return StartCoroutine(GetAddress(lat, lon));

    Input.location.Stop();
  }

  IEnumerator GetAddress(float lat, float lon)
  {
    string url = $"https://nominatim.openstreetmap.org/reverse?format=json&lat={lat}&lon={lon}&accept-language=ko";
    UnityWebRequest request = UnityWebRequest.Get(url);
    request.SetRequestHeader("User-Agent", "NyangJup/1.0 ");
    yield return request.SendWebRequest();

    if (request.result == UnityWebRequest.Result.Success)
    {
      var json = JsonUtility.FromJson<NominatimResponse>(request.downloadHandler.text);
      string shortAddress = MakeShortAddress(json.address);
      if (string.IsNullOrEmpty(shortAddress))
      {
        LocationText.text = MSG_ADDRESS_FAILED;
      }
      else
      {
        LocationText.text = shortAddress;
        locationReady = true;
      }

    }
    else
    {
      LocationText.text = MSG_ADDRESS_FAILED;
    }
  }
  // 한국 주소는 끝 글자로 구·동을 구분할 수 있음
  // (서버는 동네마다 이름표를 다르게 붙여서, 이름표만 보고는 구인지 동인지 알 수 없음)
  static readonly string[] GU_ENDINGS = { "구", "군" };
  static readonly string[] DONG_ENDINGS = { "동", "가", "읍", "면", "리" };

  string MakeShortAddress(NominatimAddress address)
  {
    // 각 칸에 들어올 수 있는 후보들. 앞에 있는 칸부터 먼저 봄
    string[] siCandidates = { address.city, address.province, address.state };
    string[] guCandidates = { address.borough, address.city_district, address.county, address.suburb };
    string[] dongCandidates = { address.suburb, address.quarter, address.neighbourhood, address.town, address.village };

    string si = FindFirstNotEmpty(siCandidates);
    string gu = FindFirstEndingWith(guCandidates, GU_ENDINGS);
    string dong = FindFirstEndingWith(dongCandidates, DONG_ENDINGS);

    string result = si;
    if (!string.IsNullOrEmpty(gu))
    {
      result += " " + gu;
    }
    if (!string.IsNullOrEmpty(dong))
    {
      result += " " + dong;
    }

    return result.Trim();   // 시가 비어 있으면 앞에 띄어쓰기가 남으니 양쪽 공백 제거
  }

  // 후보 중에서 비어 있지 않은 첫 번째 값
  string FindFirstNotEmpty(string[] candidates)
  {
    foreach (string candidate in candidates)
    {
      if (!string.IsNullOrEmpty(candidate))
        return candidate;
    }
    return "";
  }

  // 후보 중에서 주어진 끝 글자로 끝나는 첫 번째 값 (예: "구"로 끝나는 값 → 동구, 강남구)
  string FindFirstEndingWith(string[] candidates, string[] endings)
  {
    foreach (string candidate in candidates)
    {
      if (string.IsNullOrEmpty(candidate))
        continue;

      foreach (string ending in endings)
      {
        if (candidate.EndsWith(ending))
          return candidate;
      }
    }
    return "";
  }
}
[System.Serializable]
public class NominatimResponse
{
  public string display_name;
  public NominatimAddress address;
}
[System.Serializable]
public class NominatimAddress
{
  // 서버가 동네마다 이름표를 다르게 붙여서, 아래는 "주로" 들어오는 값일 뿐 (실제 구분은 끝 글자로 함)
  public string suburb;         // 동 (가끔 구가 들어옴. 예: 부산 동구)
  public string quarter;        // 동
  public string neighbourhood;  // 동 (가끔 "9통" 같은 통 이름)
  public string town;           // 읍·면
  public string village;        // 리
  public string borough;        // 구
  public string city_district;  // 구
  public string county;         // 군
  public string city;           // 시
  public string province;       // 도 (군 지역은 city 없이 이것만 옴)
  public string state;          // 특별자치도 등
}
