using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// CatEditImage RawImage와 같은 오브젝트에 붙이기
public class CatNukkiEditor : MonoBehaviour, IDragHandler, IBeginDragHandler
{
  [Header("연결")]
  public RawImage TargetImage;  // CatEditImage

  [Header("브러시 설정")]
  public int BrushRadius = 30;  // 화면 기준 반경(px)

  [Header("도구 버튼 강조")]
  public Image PenButtonBg;                                    // 펜 버튼의 배경 Image
  public Image EraserButtonBg;                                 // 지우개 버튼의 배경 Image
  public Color ToolSelected = new Color(1f, 0.76f, 0.29f);     // 선택됨 (앰버)
  public Color ToolNormal = Color.white;                       // 선택 안 됨

  bool isErasing = true;        // true=지우개 / false=펜(복원)

  Texture2D editTex;            // 현재 편집 중인 텍스처
  Color32[] snapshotPixels;     // EditPanel 열 때 찍은 스냅샷 (닫기용)
  Color32[] originalPixels;     // 최초 누끼 원본 (펜으로 복원용)

  // 뒤로가기 / 되돌리기용 픽셀 더미
  Stack<Color32[]> undoStack = new Stack<Color32[]>();
  Stack<Color32[]> redoStack = new Stack<Color32[]>();

  // ── 외부에서 호출 ──────────────────────────────

  // CameraScene: 누끼 완성됐을 때 호출
  //  nukki    = 배경 제거된 이미지 (화면에 보여줄 것)
  //  original = 촬영 원본 (펜으로 잘린 부분 복원할 때 픽셀 출처)
  public void SetTexture(Texture2D nukki, Texture2D original)
  {
    editTex = new Texture2D(nukki.width, nukki.height, TextureFormat.RGBA32, false);
    editTex.SetPixels32(nukki.GetPixels32());   // 화면엔 누끼를 표시
    originalPixels = original.GetPixels32();      // 펜 복원은 '진짜 원본' 기준
    editTex.Apply();
    TargetImage.texture = editTex;
  }

  // EditPanel 열릴 때 스냅샷 찍기 (닫기 시 복원용)
  public void TakeSnapshot()
  {
    if (editTex == null) return;
    snapshotPixels = editTex.GetPixels32();
    undoStack.Clear();   // 편집 시작 전 기록은 남기지 않음
    redoStack.Clear();
  }

  // 닫기 버튼: 편집 전 상태로 복원
  public void RevertToSnapshot()
  {
    if (editTex == null || snapshotPixels == null) return;
    editTex.SetPixels32(snapshotPixels);
    editTex.Apply();
  }

  // 저장 버튼: 현재 상태 확정 (스냅샷 갱신)
  public void SaveSnapshot()
  {
    if (editTex == null) return;
    snapshotPixels = editTex.GetPixels32();
  }

  // 최종 텍스처 가져오기 (도감 등록 시)
  public Texture2D GetResult() => editTex;

  // 지우개 모드
  public void SetErase() { isErasing = true; UpdateToolButtons(); }

  // 펜 모드 (원본 픽셀 복원)
  public void SetPen() { isErasing = false; UpdateToolButtons(); }

  // 지금 선택된 도구에 맞춰 버튼 색 갱신
  void OnEnable() => UpdateToolButtons();

  void UpdateToolButtons()
  {
    if (PenButtonBg != null)
      PenButtonBg.color = isErasing ? ToolNormal : ToolSelected;
    if (EraserButtonBg != null)
      EraserButtonBg.color = isErasing ? ToolSelected : ToolNormal;
  }

  // 뒤로가기 버튼
  public void Undo()
  {
    if (undoStack.Count == 0) return;

    redoStack.Push(editTex.GetPixels32());  // 지금 상태는 redo용으로 보관
    editTex.SetPixels32(undoStack.Pop());   // 더미 맨 위 꺼내서 되돌리기
    editTex.Apply();
  }

  // 되돌리기 버튼
  public void Redo()
  {
    if (redoStack.Count == 0) return;

    undoStack.Push(editTex.GetPixels32());  // 지금 상태는 다시 undo용으로 보관
    editTex.SetPixels32(redoStack.Pop());
    editTex.Apply();
  }

  // 슬라이더로 브러시 크기 조절
  public void SetBrushRadius(float value) => BrushRadius = Mathf.RoundToInt(value);

  // ── 드래그 처리 ────────────────────────────────

  public void OnBeginDrag(PointerEventData eventData)
  {
    RecordUndo();          // 한 획 그리기 직전에 현재 상태 저장
    Paint(eventData);
  }

  public void OnDrag(PointerEventData eventData) => Paint(eventData);

  // 획 하나 = undo 한 번
  void RecordUndo()
  {
    if (editTex == null) return;
    undoStack.Push(editTex.GetPixels32());  // GetPixels32()는 매번 새 배열 → 복사본
    redoStack.Clear();                       // 새로 그렸으니 '다시 실행할 미래'는 사라짐
  }

  void Paint(PointerEventData eventData)
  {
    if (editTex == null) return;

    RectTransform rt = TargetImage.rectTransform;
    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
        rt, eventData.position, eventData.pressEventCamera, out Vector2 localPoint))
      return;

    Rect rect = rt.rect;
    float u = Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x);
    float v = Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y);

    int cx = Mathf.RoundToInt(u * editTex.width);
    int cy = Mathf.RoundToInt(v * editTex.height);

    float scale = (float)editTex.width / rect.width;
    int r = Mathf.RoundToInt(BrushRadius * scale);

    for (int dy = -r; dy <= r; dy++)
    {
      for (int dx = -r; dx <= r; dx++)
      {
        if (dx * dx + dy * dy > r * r) continue;
        int px = cx + dx, py = cy + dy;
        if (px < 0 || px >= editTex.width || py < 0 || py >= editTex.height) continue;

        int idx = py * editTex.width + px;
        if (isErasing)
          editTex.SetPixel(px, py, Color.clear);
        else if (originalPixels != null)
          editTex.SetPixel(px, py, originalPixels[idx]);
      }
    }

    editTex.Apply();
  }
}
