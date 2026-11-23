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
    Debug.Log($"위도: {lat}, 경도: {lon}, 상태: {Input.location.status}");
    yield return StartCoroutine(GetAddress(lat, lon));

    Input.location.Stop();
  }

  IEnumerator GetAddress(float lat, float lon)
  {
    string url = $"https://nominatim.openstreetmap.org/reverse?format=json&lat={lat}&lon={lon}&accept-language=ko";
    UnityWebRequest request = UnityWebRequest.Get(url);
    request.SetRequestHeader("User-Agent", "NyangJup/1.0 ");
    yield return request.SendWebRequest();
    Debug.Log($"주소 서버 답장: {request.downloadHandler.text}");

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
  string MakeShortAddress(NominatimAddress address)
  {
    string gu = string.IsNullOrEmpty(address.borough) ? address.city_district : address.borough;
    string dong = string.IsNullOrEmpty(address.suburb) ? address.quarter : address.suburb;

    string result = address.city;
    if (!string.IsNullOrEmpty(gu))
    {
      result += " " + gu;
    }
    if (!string.IsNullOrEmpty(dong))
    {
      result += " " + dong;
    }

    return result;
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
  public string suburb; //동
  public string quarter; //동 (suburb 없는 지역용)
  public string borough; //구
  public string city_district; //구(borough 없는 지역용)
  public string city; //시
}
