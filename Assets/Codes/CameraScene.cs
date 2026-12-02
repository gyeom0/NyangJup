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
  const int CAMERA_REQUEST_WIDTH = 1920;
  const int CAMERA_REQUEST_HEIGHT = 1080;

  public GameObject SwitchCameraButton;   // 셀카 ↔ 후면 전환 버튼 (카메라가 한 종류뿐이면 숨김)
  bool isUsingFrontCamera = false;        // 지금 셀카 카메라를 쓰는 중인지
  Coroutine fitCameraViewCoroutine;       // 미리보기 맞추기 작업 (카메라를 바꾸면 이전 작업은 멈춤)

  // 두 손가락 확대 (후면 카메라만). 화면에 보이는 영역을 좁혀서 크게 보여주는 디지털 줌
  const float MIN_ZOOM = 1f;                     // 확대 안 함
  const float MAX_ZOOM = 3f;                     // 이보다 키우면 화질이 너무 떨어짐
  const float MIN_PINCH_DISTANCE = 10f;          // 두 손가락이 이보다 가까우면 계산 안 함 (0으로 나누기 방지)
  const float EDITOR_SCROLL_ZOOM_SPEED = 0.1f;   // 에디터 테스트용: 마우스 휠 한 칸당 확대 정도
  float currentZoom = MIN_ZOOM;                  // 지금 확대 배율
  float pinchStartDistance = 0f;                 // 두 손가락을 처음 댔을 때 손가락 사이 거리
  float pinchStartZoom = MIN_ZOOM;               // 두 손가락을 처음 댔을 때 확대 배율

  void Start()
  {
    // 셀카·후면 카메라가 둘 다 있을 때만 전환 버튼 보이기 (Mac 웹캠처럼 하나뿐이면 숨김)
    bool hasBothCameras = HasCamera(true) && HasCamera(false);
    if (SwitchCameraButton != null)
      SwitchCameraButton.SetActive(hasBothCameras);

    StartCamera(false);   // 처음엔 후면 카메라로 시작
  }

  // 원하는 쪽(셀카/후면) 카메라를 찾아서 켬. 그쪽 카메라가 없으면 목록의 첫 번째 카메라를 씀
  void StartCamera(bool useFrontCamera)
  {
    if (WebCamTexture.devices.Length == 0)
      return;   // 카메라가 하나도 없는 기기

    WebCamDevice selectedDevice = WebCamTexture.devices[0];
    foreach (WebCamDevice cameraDevice in WebCamTexture.devices)
    {
      if (cameraDevice.isFrontFacing == useFrontCamera)
      {
        selectedDevice = cameraDevice;
        break;
      }
    }
    isUsingFrontCamera = selectedDevice.isFrontFacing;
    MirrorHorizontally = selectedDevice.isFrontFacing;   // 셀카 카메라는 좌우 반전, 후면 카메라는 그대로

    webCamTexture = new WebCamTexture(selectedDevice.name, CAMERA_REQUEST_WIDTH, CAMERA_REQUEST_HEIGHT);
    CameraView.texture = webCamTexture;
    webCamTexture.Play();

    // 카메라를 바꾸면 확대는 처음(1배)으로
    currentZoom = MIN_ZOOM;

    // 카메라마다 회전 각도·크기가 다르니 미리보기를 처음부터 다시 맞춤
    isCameraLayoutReady = false;
    if (fitCameraViewCoroutine != null)
      StopCoroutine(fitCameraViewCoroutine);
    fitCameraViewCoroutine = StartCoroutine(FitCameraView());
  }

  // 셀카(true) 또는 후면(false) 카메라가 있는지
  bool HasCamera(bool frontFacing)
  {
    foreach (WebCamDevice cameraDevice in WebCamTexture.devices)
    {
      if (cameraDevice.isFrontFacing == frontFacing)
        return true;
    }
    return false;
  }

  // 셀카 ↔ 후면 전환 버튼
  public void OnClickSwitchCameraButton()
  {
    // 촬영해서 미리보기가 멈춰 있을 때(미니게임, 결과 화면)는 전환하지 않음
    if (webCamTexture == null || !webCamTexture.isPlaying)
      return;

    webCamTexture.Stop();
    Destroy(webCamTexture);   // 쓰던 카메라는 끄고 메모리에서도 정리
    StartCamera(!isUsingFrontCamera);
  }

  // 웹캠 텍스처 중 화면에 실제로 보이는 영역 (0~1, 영상 기준). 촬영 시 이 범위만 잘라서 씀.
  Rect visibleRect = new Rect(0f, 0f, 1f, 1f);

  // 지금 미리보기에 적용된 회전 각도와 화면 크기. 폰을 돌려서 이 값이 바뀌면 다시 맞춤
  int appliedRotationAngle = 0;
  Vector2 appliedFrameSize;
  bool isCameraLayoutReady = false;
  const int MIN_VALID_CAMERA_WIDTH = 16;   // 웹캠이 영상을 보내기 전엔 16 이하의 가짜 크기를 알려줌

  // 카메라 미리보기가 꽉 채워야 하는 영역 (CameraView의 부모 = Canvas)
  RectTransform CameraFrame => (RectTransform)CameraView.rectTransform.parent;

  // 웹캠이 실제 해상도를 알려줄 때까지 기다렸다가 미리보기를 맞춤
  IEnumerator FitCameraView()
  {
    while (webCamTexture.width <= MIN_VALID_CAMERA_WIDTH)
      yield return null;

    ApplyCameraLayout();
    isCameraLayoutReady = true;
  }

  // 카메라 영상을 화면에 맞게 돌리고, 넘치는 쪽을 잘라 가운데만 보여줌
  void ApplyCameraLayout()
  {
    int rotationAngle = webCamTexture.videoRotationAngle;
    bool isSideways = rotationAngle % 180 != 0;   // 90도나 270도면 영상이 옆으로 누워 있음
    Vector2 frameSize = CameraFrame.rect.size;

    // ① 돌린 다음 화면에 보이게 될 영상의 가로·세로 (누워 있으면 서로 바뀜)
    float shownWidth = isSideways ? webCamTexture.height : webCamTexture.width;
    float shownHeight = isSideways ? webCamTexture.width : webCamTexture.height;
    float shownAspect = shownWidth / shownHeight;
    float frameAspect = frameSize.x / frameSize.y;

    // ② 화면 기준으로 넘치는 쪽을 잘라 가운데만 남기기 (1 = 전부 보임)
    float keepScreenX = 1f, keepScreenY = 1f;
    if (shownAspect > frameAspect) keepScreenX = frameAspect / shownAspect;   // 좌우가 넘침
    else keepScreenY = shownAspect / frameAspect;                             // 위아래가 넘침

    // ③ 화면 기준 → 영상 기준으로 바꾸기 (누워 있으면 화면의 가로 = 영상의 세로)
    float keepTextureX = isSideways ? keepScreenY : keepScreenX;
    float keepTextureY = isSideways ? keepScreenX : keepScreenY;

    // ③-1 확대한 만큼 보이는 영역을 더 좁힘 (2배 확대 = 가로·세로 절반만 보임)
    keepTextureX /= currentZoom;
    keepTextureY /= currentZoom;
    visibleRect = new Rect((1f - keepTextureX) * 0.5f, (1f - keepTextureY) * 0.5f, keepTextureX, keepTextureY);

    // ④ 미리보기 칸을 시계 방향으로 돌리고, 돌린 뒤에도 화면을 꽉 채우도록 가로·세로 크기를 바꿈
    //    (CameraView가 부모를 꽉 채우는 stretch 배치라서 sizeDelta = 원하는 크기 - 부모 크기)
    CameraView.rectTransform.localEulerAngles = new Vector3(0f, 0f, -rotationAngle);
    CameraView.rectTransform.sizeDelta = isSideways
      ? new Vector2(frameSize.y - frameSize.x, frameSize.x - frameSize.y)
      : Vector2.zero;

    // ⑤ 뒤집기. 상하 뒤집힘은 영상 기준이고, 좌우 거울은 화면 기준이라
    //    영상이 누워 있으면 화면의 좌우 = 영상의 위아래를 뒤집어야 함
    bool flipTextureX = MirrorHorizontally && !isSideways;
    bool flipTextureY = webCamTexture.videoVerticallyMirrored != (MirrorHorizontally && isSideways);   // 둘 중 하나만 참일 때 뒤집기
    float uvX = flipTextureX ? visibleRect.xMax : visibleRect.xMin;
    float uvWidth = flipTextureX ? -visibleRect.width : visibleRect.width;
    float uvY = flipTextureY ? visibleRect.yMax : visibleRect.yMin;
    float uvHeight = flipTextureY ? -visibleRect.height : visibleRect.height;
    CameraView.uvRect = new Rect(uvX, uvY, uvWidth, uvHeight);

    appliedRotationAngle = rotationAngle;
    appliedFrameSize = frameSize;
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
    // 폰을 가로·세로로 돌리면 카메라 회전 각도나 화면 크기가 바뀜 → 미리보기 다시 맞추기
    if (isCameraLayoutReady &&
        (webCamTexture.videoRotationAngle != appliedRotationAngle || CameraFrame.rect.size != appliedFrameSize))
      ApplyCameraLayout();

    if (CanZoom())
      HandleZoomInput();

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

  // 지금 확대할 수 있는지: 후면 카메라 + 미리보기가 움직이는 중(촬영 전) + 미니게임 아님
  bool CanZoom()
  {
    return isCameraLayoutReady && !isUsingFrontCamera && webCamTexture.isPlaying && !isMinigamePlaying;
  }

  // 두 손가락을 벌리면 확대, 오므리면 축소
  void HandleZoomInput()
  {
    if (Input.touchCount == 2)
    {
      Touch firstTouch = Input.GetTouch(0);
      Touch secondTouch = Input.GetTouch(1);
      float fingerDistance = Vector2.Distance(firstTouch.position, secondTouch.position);

      // 손가락이 막 닿았을 때: 그때의 거리와 배율을 기억해 둠
      if (firstTouch.phase == TouchPhase.Began || secondTouch.phase == TouchPhase.Began)
      {
        pinchStartDistance = fingerDistance;
        pinchStartZoom = currentZoom;
        return;
      }

      if (pinchStartDistance < MIN_PINCH_DISTANCE)
        return;

      // 손가락 사이가 처음보다 2배 벌어지면 처음 배율의 2배
      SetZoom(pinchStartZoom * fingerDistance / pinchStartDistance);
      return;
    }

    pinchStartDistance = 0f;   // 두 손가락이 아니면 기억한 값을 버림 (다음에 새로 시작)

#if UNITY_EDITOR
    // 에디터에는 두 손가락 터치가 없어서 마우스 휠로 테스트
    float scrollAmount = Input.mouseScrollDelta.y;
    if (scrollAmount != 0f)
      SetZoom(currentZoom + scrollAmount * EDITOR_SCROLL_ZOOM_SPEED);
#endif
  }

  // 배율을 정해진 범위 안으로 맞추고, 바뀌었으면 미리보기에 반영
  void SetZoom(float newZoom)
  {
    newZoom = Mathf.Clamp(newZoom, MIN_ZOOM, MAX_ZOOM);
    if (Mathf.Approximately(newZoom, currentZoom))
      return;

    currentZoom = newZoom;
    ApplyCameraLayout();
  }

  public void OnClickBackButton()
  {
    GameManager.Instance.GoToMainScene();
    isMinigamePlaying = false;
  }

  // 텍스처를 좌우/상하로 뒤집은 새 텍스처 반환
  Texture2D FlipTexture(Texture2D source, bool flipX, bool flipY)
  {
    int width = source.width, height = source.height;
    Color[] sourcePixels = source.GetPixels();
    Color[] resultPixels = new Color[sourcePixels.Length];
    for (int y = 0; y < height; y++)
    {
      int sourceY = flipY ? (height - 1 - y) : y;
      for (int x = 0; x < width; x++)
      {
        int sourceX = flipX ? (width - 1 - x) : x;
        resultPixels[y * width + x] = sourcePixels[sourceY * width + sourceX];
      }
    }
    Texture2D result = new Texture2D(width, height, TextureFormat.RGBA32, false);
    result.SetPixels(resultPixels);
    result.Apply();
    return result;
  }

  // 텍스처를 시계 방향으로 돌린 새 텍스처 반환 (0, 90, 180, 270도)
  // 픽셀 좌표는 왼쪽 아래가 (0, 0)이고 위로 갈수록 y가 커짐
  Texture2D RotateTextureClockwise(Texture2D source, int angle)
  {
    int normalizedAngle = ((angle % 360) + 360) % 360;
    int sourceWidth = source.width, sourceHeight = source.height;
    bool isSideways = normalizedAngle % 180 != 0;
    int resultWidth = isSideways ? sourceHeight : sourceWidth;
    int resultHeight = isSideways ? sourceWidth : sourceHeight;

    Color[] sourcePixels = source.GetPixels();
    Color[] resultPixels = new Color[sourcePixels.Length];
    for (int y = 0; y < sourceHeight; y++)
    {
      for (int x = 0; x < sourceWidth; x++)
      {
        int resultX, resultY;
        switch (normalizedAngle)
        {
          case 90:  resultX = y;                    resultY = sourceWidth - 1 - x;  break;   // 왼쪽 위 → 오른쪽 위
          case 180: resultX = sourceWidth - 1 - x;  resultY = sourceHeight - 1 - y; break;   // 위아래·좌우 모두 반대
          case 270: resultX = sourceHeight - 1 - y; resultY = x;                    break;   // 왼쪽 위 → 왼쪽 아래
          default:  resultX = x;                    resultY = y;                    break;   // 그대로
        }
        resultPixels[resultY * resultWidth + resultX] = sourcePixels[y * sourceWidth + x];
      }
    }
    Texture2D result = new Texture2D(resultWidth, resultHeight, TextureFormat.RGBA32, false);
    result.SetPixels(resultPixels);
    result.Apply();
    return result;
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

    // 미리보기와 같은 방향으로 맞추기 — 미리보기와 같은 순서로 처리해야 결과가 똑같음
    // ① 영상 자체가 위아래로 뒤집혀 들어오면 바로잡기 (영상 기준)
    if (webCamTexture.videoVerticallyMirrored)
      capturedTexture = FlipTexture(capturedTexture, false, true);
    // ② 누워 있는 영상을 화면처럼 똑바로 세우기
    if (appliedRotationAngle != 0)
      capturedTexture = RotateTextureClockwise(capturedTexture, appliedRotationAngle);
    // ③ 셀카면 거울처럼 좌우 반전 (화면 기준)
    if (MirrorHorizontally)
      capturedTexture = FlipTexture(capturedTexture, true, false);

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