using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CameraScene : MonoBehaviour
{
  public RawImage CameraView;
  public bool MirrorHorizontally = true;   // 거울처럼 좌우 반전
  WebCamTexture webCamTexture;
  Texture2D capturedTexture;

  public GameObject FoucusButton;
  public GameObject MinigamePanel;
  public RectTransform SliderBar;
  public RectTransform Indicator;
  public RectTransform RedZone;
  public TextMeshProUGUI ResultText;
  public GameObject RedFlash;
  public GameObject SuccessPanel;
  public RawImage NukkiImage;            // RT_Acrylic 을 표시 (인스펙터에서 Texture 연결)
  public CatNukkiEditor NukkiEditorImage;
  public DragRotate3D NukkiRotator;      // 아크릴 카드 회전 (DimOverlay에 붙은 것, Target = AcrylicCat)
  public AcrylicCat AcrylicCat;          // 3D 아크릴 카드
  public GameObject EditNukkiPanel;
  public CatDetector CatDetector;
  Texture2D finalNukki;   // 현재 확정된 누끼 (초록 테두리 포함). 도감 등록 때 사용
  float direction = 1f;
  float speed = 500f;
  bool isMinigamePlaying = false;

  void Start()
  {
    webCamTexture = new WebCamTexture();
    CameraView.texture = webCamTexture;
    webCamTexture.Play();
    StartCoroutine(FitCameraView());
  }

  // 웹캠 텍스처 중 화면에 실제로 보이는 영역 (0~1). 촬영 시 이 범위만 잘라서 씀.
  Rect visibleRect = new Rect(0f, 0f, 1f, 1f);

  // 웹캠이 실제 해상도를 알려줄 때까지 기다렸다가, 프레임에 맞게 가운데를 잘라 보여줌
  IEnumerator FitCameraView()
  {
    while (webCamTexture.width <= 16)
      yield return null;

    // 화면에 보이는 프레임 비율 vs 웹캠 비율 → 넘치는 쪽을 잘라 가운데만
    Rect frame = CameraView.rectTransform.rect;
    float frameAspect = frame.width / frame.height;
    float texAspect = (float)webCamTexture.width / webCamTexture.height;

    float vw = 1f, vh = 1f;
    if (texAspect > frameAspect) vw = frameAspect / texAspect;   // 좌우 잘림
    else                         vh = texAspect / frameAspect;   // 상하 잘림
    visibleRect = new Rect((1f - vw) * 0.5f, (1f - vh) * 0.5f, vw, vh);

    // 표시용 uvRect = 보이는 영역 + 좌우 거울 / 상하 뒤집힘
    bool flipV = webCamTexture.videoVerticallyMirrored;
    float ux = MirrorHorizontally ? visibleRect.xMax : visibleRect.xMin;
    float uw = MirrorHorizontally ? -visibleRect.width : visibleRect.width;
    float uy = flipV ? visibleRect.yMax : visibleRect.yMin;
    float uh = flipV ? -visibleRect.height : visibleRect.height;
    CameraView.uvRect = new Rect(ux, uy, uw, uh);
    // TODO: 모바일 videoRotationAngle(90/270) 처리
  }

  // CatImage(NukkiImage) 가 실제로 차지하는 크기 — 누끼를 이 비율에 맞춤
  Vector2Int CatFrameSize()
  {
    Rect r = NukkiImage.rectTransform.rect;
    return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(r.width)), Mathf.Max(1, Mathf.RoundToInt(r.height)));
  }

  // 텍스처의 일부 영역만 잘라낸 새 텍스처
  Texture2D Crop(Texture2D src, Rect normalized)
  {
    int x = Mathf.Clamp(Mathf.RoundToInt(normalized.x * src.width), 0, src.width - 1);
    int y = Mathf.Clamp(Mathf.RoundToInt(normalized.y * src.height), 0, src.height - 1);
    int w = Mathf.Clamp(Mathf.RoundToInt(normalized.width * src.width), 1, src.width - x);
    int h = Mathf.Clamp(Mathf.RoundToInt(normalized.height * src.height), 1, src.height - y);
    var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
    t.SetPixels(src.GetPixels(x, y, w, h));
    t.Apply();
    return t;
  }

  void Update()
  {
    if (!isMinigamePlaying)
      return;

    float sliderBarHalf = SliderBar.rect.width / 2;
    // indicator를 좌우로 움직임
    float indicatorX = Indicator.anchoredPosition.x + speed * direction * Time.deltaTime;
    // 끝에 닿으면 방향 반전
    if (indicatorX > sliderBarHalf || indicatorX < -sliderBarHalf)
    {
      direction *= -1;
    }
    Indicator.anchoredPosition = new Vector2(indicatorX, 0);
  }

  public void OnClickBackButton()
  {
    GameManager.Instance.GoToMainScene();
    isMinigamePlaying = false;
  }

  // 텍스처를 좌우/상하로 뒤집은 새 텍스처 반환
  Texture2D FlipTexture(Texture2D src, bool flipX, bool flipY)
  {
    int w = src.width, h = src.height;
    Color[] s = src.GetPixels();
    Color[] d = new Color[s.Length];
    for (int y = 0; y < h; y++)
    {
      int sy = flipY ? (h - 1 - y) : y;
      for (int x = 0; x < w; x++)
      {
        int sx = flipX ? (w - 1 - x) : x;
        d[y * w + x] = s[sy * w + sx];
      }
    }
    var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
    t.SetPixels(d);
    t.Apply();
    return t;
  }

  public void OnClickFocusButton()
  {
    webCamTexture.Pause();
    FoucusButton.SetActive(false);

    // 미니게임 전에 먼저 고양이인지 확인
    capturedTexture = new Texture2D(webCamTexture.width, webCamTexture.height);
    capturedTexture.SetPixels(webCamTexture.GetPixels());
    capturedTexture.Apply();

    // 화면에 보이던 영역만 잘라냄 (프레임 밖은 버림)
    capturedTexture = Crop(capturedTexture, visibleRect);

    // 미리보기와 같은 방향으로 맞추기 (좌우 거울 / 상하 뒤집힘)
    if (MirrorHorizontally || webCamTexture.videoVerticallyMirrored)
      capturedTexture = FlipTexture(capturedTexture, MirrorHorizontally, webCamTexture.videoVerticallyMirrored);

    if (!CatDetector.DetectCat(capturedTexture))
    {
      // 고양이 아님 → 메시지 띄우고 카메라로 복귀
      StartCoroutine(ShowTextAndClose("고양이가 찍히지 않았어요"));
      return;
    }

    // 고양이 맞음 → 미니게임 시작
    MinigamePanel.SetActive(true);
    isMinigamePlaying = true;
    SetRedZone();
  }

  public void OnClickBaitButton()
  {
    if (!isMinigamePlaying) return;
    if (!GameManager.Instance.UseBait())
    {
      Debug.Log("[CameraScene] 미끼 부족!");
      StartCoroutine(ShowText("미끼가 부족해서\n고양이가 다가오지 않아요!"));
      return;
    }

    float indicatorX = Indicator.anchoredPosition.x;
    float redZoneHalf = RedZone.rect.width / 2;
    float LeftEdge = RedZone.anchoredPosition.x - redZoneHalf;
    float RightEdge = RedZone.anchoredPosition.x + redZoneHalf;

    if (indicatorX > LeftEdge && indicatorX < RightEdge)
    {
      float catchRate = 0.7f;
      if (Random.value < catchRate)
      {
        // 포획 성공
        Debug.Log("[CameraScene] 고양이 잡기 성공!");
        isMinigamePlaying = false;
        MinigamePanel.SetActive(false);

        Texture2D nukki = CatDetector.RemoveBackground(capturedTexture);

        // 고양이 영역만 딱 잘라서 (원본도 같은 범위로 잘라 픽셀 정렬 유지)
        RectInt box = CatDetector.GetContentBounds(nukki);
        nukki = CatDetector.CropRect(nukki, box);
        Texture2D croppedOriginal = CatDetector.CropRect(capturedTexture, box);

        // 비율은 그대로 두고 CatImage 프레임 캔버스 가운데에 맞춤 (남는 자리는 투명)
        Vector2Int frame = CatFrameSize();
        nukki = CatDetector.FitToCanvas(nukki, frame.x, frame.y);
        croppedOriginal = CatDetector.FitToCanvas(croppedOriginal, frame.x, frame.y);

        finalNukki = nukki;                                          // RemoveBackground 결과엔 이미 테두리 있음
        GameManager.Instance.CapturedCatTexture = nukki;
        AcrylicCat.SetFront(nukki);                                  // ① 3D 아크릴 카드 앞면에 표시
        NukkiEditorImage.SetTexture(nukki, croppedOriginal);         // ② 편집기: 누끼 표시 + 원본은 펜 복원용
        SuccessPanel.SetActive(true);
        StartCoroutine(DropImage(NukkiImage.rectTransform));
      }
      else
      {
        // 타이밍 맞았지만 도망
        isMinigamePlaying = false;
        StartCoroutine(ShowTextAndClose("고양이가 도망갔어요!"));
      }
    }
    else
    {
      SetRedZone();
      StartCoroutine(FlashRed());
      Handheld.Vibrate();
    }
  }

  // 편집 패널 열기
  public void OnClickEditButton()
  {
    NukkiEditorImage.TakeSnapshot();
    EditNukkiPanel.SetActive(true);
  }

  // 닫기: 확인 팝업 → 취소 시 복원
  public void OnClickEditCloseButton()
  {
    ConfirmDialog.Instance.Show(
      "변경사항을 취소하겠습니까?",
      onConfirm: () =>
      {
        NukkiEditorImage.RevertToSnapshot();
        EditNukkiPanel.SetActive(false);
      }
    );
  }

  // 저장: 변경 내용 확정
  public void OnClickEditSaveButton()
  {
    NukkiEditorImage.SaveSnapshot();

    // 편집된 이미지를 기준으로 초록 테두리를 다시 따고, 내용에 맞게 잘라 CatImage 비율로 다시 맞춤
    Texture2D outlined = CatDetector.RebuildOutline(NukkiEditorImage.GetResult());
    RectInt box = CatDetector.GetContentBounds(outlined);
    Texture2D cropped = CatDetector.CropRect(outlined, box);
    Vector2Int frame = CatFrameSize();
    finalNukki = CatDetector.FitToCanvas(cropped, frame.x, frame.y);
    AcrylicCat.SetFront(finalNukki);                         // 3D 카드 앞면 갱신
    GameManager.Instance.CapturedCatTexture = finalNukki;

    // 편집기 내부 상태도 새로 잘린 사진으로 갱신 — 다음에 "편집" 누르면 이 사진부터 시작
    NukkiEditorImage.SetTexture(finalNukki, finalNukki);

    if (NukkiRotator != null) NukkiRotator.ResetRotation();  // 편집 결과 적용하면서 정면으로
    EditNukkiPanel.SetActive(false);
  }

  public void OnClickRetakeButton()
  {
    SuccessPanel.SetActive(false);
    webCamTexture.Play();
    FoucusButton.SetActive(true);
  }

  public void OnClickCreateCardButton()
  {
    GameManager.Instance.CapturedCatTexture = finalNukki;   // 테두리까지 반영된 최종본
    SuccessPanel.SetActive(false);
    GameManager.Instance.GoToCatProfileScene();
  }
  void SetRedZone()
  {
    float randomWidth = Random.Range(60f, 180f);
    RedZone.sizeDelta = new Vector2(randomWidth, RedZone.sizeDelta.y);
    float sliderBarHalf = SliderBar.rect.width / 2;
    float redZoneHalf = RedZone.rect.width / 2;
    float randomX = Random.Range(-sliderBarHalf + redZoneHalf, sliderBarHalf - redZoneHalf);
    RedZone.anchoredPosition = new Vector2(randomX, 0);
    Indicator.anchoredPosition = new Vector2(-sliderBarHalf, 0);
  }

  //미니게임 도중 메시지 띄우기
  IEnumerator ShowText(string message)
  {
    isMinigamePlaying = false;
    ResultText.text = message;
    ResultText.gameObject.SetActive(true);
    yield return new WaitForSeconds(1f);
    ResultText.gameObject.SetActive(false);
    isMinigamePlaying = true;
  }

  //미니게임 켜지지 않을 때 메시지 띄우기
  IEnumerator ShowTextAndClose(string message)
  {
    ResultText.text = message;
    ResultText.gameObject.SetActive(true);
    yield return new WaitForSeconds(1f);
    ResultText.gameObject.SetActive(false);

    MinigamePanel.SetActive(false);
    webCamTexture.Play();
    FoucusButton.SetActive(true);
  }

  IEnumerator DropImage(RectTransform rt)
  {
    Vector2 targetPos = rt.anchoredPosition;
    Vector2 startPos = new Vector2(targetPos.x, targetPos.y + 1200f);
    rt.anchoredPosition = startPos;

    float duration = 0.8f;
    float elapsed = 0f;

    while (elapsed < duration)
    {
      elapsed += Time.deltaTime;
      float t = Mathf.Clamp01(elapsed / duration);

      Vector2 pos;
      if (t < 0.78f)
      {
        // 떨어지기: 중력처럼 가속
        float u = t / 0.78f;
        pos = Vector2.Lerp(startPos, targetPos, u * u * u);
      }
      else
      {
        // 끝에서 한 번만 위로 튕기고 안착
        float u = (t - 0.78f) / 0.22f;
        float bounce = Mathf.Sin(u * Mathf.PI) * 100f;
        pos = new Vector2(targetPos.x, targetPos.y + bounce);
      }

      rt.anchoredPosition = pos;
      yield return null;
    }

    rt.anchoredPosition = targetPos;
  }

  IEnumerator FlashRed()
  {
    RedFlash.SetActive(true);
    yield return new WaitForSeconds(0.1f);
    RedFlash.SetActive(false);
  }

  void OnDestroy()
  {
    if (webCamTexture != null)
    {
      webCamTexture.Stop();
    }
  }
}