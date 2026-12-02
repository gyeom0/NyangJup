using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;

// 누끼 실루엣을 3D 메시로 밀어낸(extrude) 아크릴 스탠드.
//   앞면 cap(누끼 사진) + 뒷면 cap(어두운 배경) + 옆면 wall(아크릴 색)이 하나의 메시.
//   → 옆면에 층/단면이 없이 매끈함. 두께는 Depth 하나로 조절.
//
// 전용 레이어에 두고 전용 카메라가 RenderTexture 로 렌더 → UI RawImage 로 표시.
// DragRotate3D 의 Target 을 이 오브젝트로 두면 진짜 원근으로 회전.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class AcrylicCat : MonoBehaviour
{
  [Header("카메라 시야에 맞춰 자동 크기 조절")]
  public Camera FramingCamera;                       // AcrylicCam. 비우면 아래 CardHeight 수동값 사용
  [Range(0.1f, 1f)] public float FrameFill = 0.6f;    // 카메라가 보는 창 중 카드가 채울 비율(여백)

  [Header("크기 / 두께 (월드 단위, FramingCamera 없을 때만 사용)")]
  public float CardHeight = 2.4f;       // 세로 크기. 가로는 텍스처 비율 보고 자동 계산
  public float Depth = 0.06f;
  public int MeshResolution = 128;      // 실루엣 격자 해상도 (클수록 테두리 매끈, 무거움)

  [Header("머티리얼")]
  public Material CapMaterial;   // 앞면(누끼)용 Unlit. Render Face = Both.
  // 옆면 + 뒷면 색 = CatDetector.OutlineGreen (테두리와 동일, 한 곳에서 관리)

  [Header("뒷면 ID — 코드가 자동으로 만들고 카드 크기에 맞춰 배치함")]
  public TMP_FontAsset IdFont;                          // 비우면 TMP 기본 폰트
  public bool IdBold = true;
  public Color IdColor = Color.white;
  [Range(0.1f, 1f)] public float IdRelativeSize = 0.5f; // 카드 세로 크기 대비 글자 크기 비율

  const string IdPlaceholder = "#12345";   // 실제 ID 붙기 전 자리표시자

  MeshFilter mf;
  MeshRenderer mr;
  Material capMat, bodyMat;   // capMat = 앞면(누끼), bodyMat = 뒷면 + 옆면 (같은 색)
  TextMeshPro idLabel;

  void Awake()
  {
    mf = GetComponent<MeshFilter>();
    mr = GetComponent<MeshRenderer>();

    capMat = CapMaterial != null ? new Material(CapMaterial) : null;
    bodyMat = CapMaterial != null ? new Material(CapMaterial) : null;
    if (bodyMat != null) { bodyMat.mainTexture = null; bodyMat.color = CatDetector.OutlineGreen; }

    // submesh 0 = 앞면, 1 = 뒷면, 2 = 옆면
    mr.materials = new[] { capMat, bodyMat, bodyMat };

    BuildIdLabel();
  }

  void BuildIdLabel()
  {
    var go = new GameObject("IdLabel");
    go.layer = gameObject.layer;
    go.transform.SetParent(transform, false);

    idLabel = go.AddComponent<TextMeshPro>();
    if (IdFont != null) idLabel.font = IdFont;
    idLabel.fontStyle = IdBold ? FontStyles.Bold : FontStyles.Normal;
    idLabel.color = IdColor;
    idLabel.alignment = TextAlignmentOptions.Center;
    idLabel.textWrappingMode = TextWrappingModes.NoWrap;     // 줄바꿈 안 함 — 좁아서 세로로 쪼개져 보이던 것 방지
    idLabel.overflowMode = TextOverflowModes.Overflow;
    idLabel.text = IdPlaceholder;

    // 카드(사진) 정중앙 기준으로 고정 — 박스 앵커/피벗을 확실히 가운데로
    RectTransform rt = idLabel.rectTransform;
    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
    rt.anchoredPosition3D = Vector3.zero;
  }

  // FramingCamera가 이 위치에서 실제로 보는 세로 크기(창 크기). 카드가 이걸 절대 못 넘게 함
  float GetCardHeight()
  {
    if (FramingCamera == null) return CardHeight;
    float dist = Vector3.Distance(FramingCamera.transform.position, transform.position);
    float windowHeight = 2f * dist * Mathf.Tan(FramingCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
    return windowHeight * FrameFill;
  }

  // 촬영/편집 결과 누끼 → 앞면 텍스처 + 실루엣 모양으로 메시 재생성
  public void SetFront(Texture2D tex)
  {
    if (capMat != null) capMat.mainTexture = tex;
    RebuildMesh(tex);
  }

  // 뒷면 고양이 ID (예: "#12390")
  public void SetId(string id)
  {
    if (idLabel != null) idLabel.text = id;
  }

  void RebuildMesh(Texture2D tex)
  {
    if (tex == null) return;

    int g = Mathf.Max(8, MeshResolution);
    var px = tex.GetPixels32();
    int tw = tex.width, th = tex.height;

    // 1) 알파 → inside 격자
    bool[,] inside = new bool[g, g];
    for (int gy = 0; gy < g; gy++)
      for (int gx = 0; gx < g; gx++)
      {
        int sx = Mathf.Clamp((int)((gx + 0.5f) / g * tw), 0, tw - 1);
        int sy = Mathf.Clamp((int)((gy + 0.5f) / g * th), 0, th - 1);
        inside[gy, gx] = px[sy * tw + sx].a > 128;
      }

    var verts = new List<Vector3>();
    var uvs = new List<Vector2>();
    var front = new List<int>();
    var back = new List<int>();
    var wall = new List<int>();

    // 가로는 텍스처(tw:th) 비율 그대로, 세로는 카메라 시야(또는 수동값) 기준 → 절대 안 찌그러지고 창을 못 넘음
    float aspect = (float)tw / th;
    float hh = GetCardHeight() * 0.5f;
    float hw = hh * aspect;
    float hz = Depth * 0.5f;

    // 뒷면 ID를 이번에 계산한 카드 크기에 맞춰 재배치 (카드가 커지든 작아지든 항상 비례)
    if (idLabel != null)
    {
      idLabel.transform.localPosition = new Vector3(0f, 0f, hz + 0.01f);
      idLabel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
      idLabel.fontSize = hh * 2f * IdRelativeSize;
      idLabel.rectTransform.sizeDelta = new Vector2(hw * 1.8f, hh * 0.8f);
    }

    Vector3 P(int gx, int gy, float z) => new Vector3(
      Mathf.Lerp(-hw, hw, gx / (float)g),
      Mathf.Lerp(-hh, hh, gy / (float)g),
      z);
    Vector2 UV(int gx, int gy) => new Vector2(gx / (float)g, gy / (float)g);

    void AddQuad(List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                 Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
      int i = verts.Count;
      verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
      uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
      tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
      tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    // 2) 앞뒤 면 — 행 단위 run 으로 묶어서 사각형 (버텍스 절약)
    for (int gy = 0; gy < g; gy++)
    {
      int x = 0;
      while (x < g)
      {
        if (!inside[gy, x]) { x++; continue; }
        int s = x;
        while (x < g && inside[gy, x]) x++;
        int e = x;

        AddQuad(front, P(s, gy, -hz), P(e, gy, -hz), P(e, gy + 1, -hz), P(s, gy + 1, -hz),
                UV(s, gy), UV(e, gy), UV(e, gy + 1), UV(s, gy + 1));
        AddQuad(back, P(s, gy, hz), P(s, gy + 1, hz), P(e, gy + 1, hz), P(e, gy, hz),
                UV(s, gy), UV(s, gy + 1), UV(e, gy + 1), UV(e, gy));
      }
    }

    // 3) 옆면 — inside 셀이 바깥과 맞닿는 변마다 세로 사각형
    for (int gy = 0; gy < g; gy++)
      for (int gx = 0; gx < g; gx++)
      {
        if (!inside[gy, gx]) continue;
        if (gx == 0 || !inside[gy, gx - 1])
          AddQuad(wall, P(gx, gy, -hz), P(gx, gy + 1, -hz), P(gx, gy + 1, hz), P(gx, gy, hz),
                  UV(gx, gy), UV(gx, gy + 1), UV(gx, gy + 1), UV(gx, gy));
        if (gx == g - 1 || !inside[gy, gx + 1])
          AddQuad(wall, P(gx + 1, gy + 1, -hz), P(gx + 1, gy, -hz), P(gx + 1, gy, hz), P(gx + 1, gy + 1, hz),
                  UV(gx + 1, gy + 1), UV(gx + 1, gy), UV(gx + 1, gy), UV(gx + 1, gy + 1));
        if (gy == 0 || !inside[gy - 1, gx])
          AddQuad(wall, P(gx + 1, gy, -hz), P(gx, gy, -hz), P(gx, gy, hz), P(gx + 1, gy, hz),
                  UV(gx + 1, gy), UV(gx, gy), UV(gx, gy), UV(gx + 1, gy));
        if (gy == g - 1 || !inside[gy + 1, gx])
          AddQuad(wall, P(gx, gy + 1, -hz), P(gx + 1, gy + 1, -hz), P(gx + 1, gy + 1, hz), P(gx, gy + 1, hz),
                  UV(gx, gy + 1), UV(gx + 1, gy + 1), UV(gx + 1, gy + 1), UV(gx, gy + 1));
      }

    var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
    mesh.SetVertices(verts);
    mesh.SetUVs(0, uvs);
    mesh.subMeshCount = 3;
    mesh.SetTriangles(front, 0);
    mesh.SetTriangles(back, 1);
    mesh.SetTriangles(wall, 2);
    mesh.RecalculateBounds();
    mf.sharedMesh = mesh;
  }
}
