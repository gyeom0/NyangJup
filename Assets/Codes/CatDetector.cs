using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class CatDetector : MonoBehaviour
{
  // 누끼 테두리 형광 초록 — 여기 한 곳에서만 관리 (RemoveBackground / RebuildOutline 공용)
  public static readonly Color32 OutlineGreen = new Color32(20, 255, 71, 255);

  // 테두리 팽창 두께 (160 마스크 기준 픽셀). 고정값.
  const int OutlineThickness = 2;

  public Unity.InferenceEngine.ModelAsset ModelAsset;
  Unity.InferenceEngine.Worker worker;

  void Start()
  {
    var model = Unity.InferenceEngine.ModelLoader.Load(ModelAsset);
    worker = new Unity.InferenceEngine.Worker(model, Unity.InferenceEngine.BackendType.CPU);
  }

  void OnDestroy()
  {
    worker.Dispose();
  }

  public bool DetectCat(Texture2D photo)
  {
    using Unity.InferenceEngine.Tensor<float> input = Unity.InferenceEngine.TextureConverter.ToTensor(photo, 640, 640, 3);
    worker.Schedule(input);

    using Unity.InferenceEngine.Tensor<float> output = (worker.PeekOutput("output0") as Unity.InferenceEngine.Tensor<float>).ReadbackAndClone();

    // YOLOv8 출력에서 고양이(클래스 15) 확인
    for (int i = 0; i < output.shape[2]; i++)
    {
      float maxScore = 0;
      int classId = 0;

      for (int c = 4; c < 84; c++)
      {
        float score = output[0, c, i];
        if (score > maxScore)
        {
          maxScore = score;
          classId = c - 4;
        }
      }

      if (classId == 15 && maxScore > 0.5f)
        return true;
    }
    return false;
  }

  public Texture2D RemoveBackground(Texture2D photo)
  {
    using Unity.InferenceEngine.Tensor<float> input = Unity.InferenceEngine.TextureConverter.ToTensor(photo, 640, 640, 3);
    worker.Schedule(input);

    // output0: (1, 116, 8400) — 감지 결과 + 마스크 계수
    // output1: (1, 32, 160, 160) — 32장의 프로토타입 마스크
    using Unity.InferenceEngine.Tensor<float> output0 = (worker.PeekOutput("output0") as Unity.InferenceEngine.Tensor<float>).ReadbackAndClone();
    using Unity.InferenceEngine.Tensor<float> output1 = (worker.PeekOutput("output1") as Unity.InferenceEngine.Tensor<float>).ReadbackAndClone();

    // 1. 고양이(클래스 15) 중 가장 점수 높은 감지 찾기
    int bestIdx = -1;
    float bestScore = 0.5f;
    for (int i = 0; i < output0.shape[2]; i++)
    {
      float score = output0[0, 4 + 15, i];
      if (score > bestScore)
      {
        bestScore = score;
        bestIdx = i;
      }
    }

    if (bestIdx < 0)
    {
      Debug.Log("[CatDetector] 마스크 생성 실패: 고양이 감지 없음");
      return photo;
    }

    // 2. 그 감지의 마스크 계수 32개 가져오기 (인덱스 84~115)
    float[] coeffs = new float[32];
    for (int k = 0; k < 32; k++)
      coeffs[k] = output0[0, 84 + k, bestIdx];

    // 3. 32개 프로토타입 마스크에 계수 곱해서 합산 → 160×160 고양이 마스크
    int mw = 160, mh = 160;
    bool[,] catMask = new bool[mh, mw];
    for (int y = 0; y < mh; y++)
    {
      for (int x = 0; x < mw; x++)
      {
        float sum = 0f;
        for (int k = 0; k < 32; k++)
          sum += coeffs[k] * output1[0, k, y, x];
        // sigmoid 후 0.5 기준으로 고양이/배경 구분
        catMask[y, x] = (1f / (1f + Mathf.Exp(-sum))) > 0.5f;
      }
    }

    // 4. 마스크를 바깥쪽으로 팽창(dilation)해서 테두리 영역 만들기
    bool[,] outlineMask = DilateOutline(catMask);

    // 5. 색상 적용
    Color neonGreen = OutlineGreen; // 형광 초록 테두리

    Texture2D result = new Texture2D(photo.width, photo.height, TextureFormat.RGBA32, false);
    Color[] pixels = photo.GetPixels();
    for (int y = 0; y < photo.height; y++)
    {
      for (int x = 0; x < photo.width; x++)
      {
        int mx = Mathf.Clamp(Mathf.FloorToInt((float)x / photo.width * mw), 0, mw - 1);
        int my = Mathf.Clamp(Mathf.FloorToInt((float)(photo.height - 1 - y) / photo.height * mh), 0, mh - 1);

        int idx = y * photo.width + x;
        if (catMask[my, mx])
          pixels[idx].a = 1f;           // 고양이 → 원본 색상
        else if (outlineMask[my, mx])
          pixels[idx] = neonGreen;      // 고양이 바깥 테두리 → 형광 초록
        else
          pixels[idx] = Color.clear;  // 배경 → 투명
      }
    }

    result.SetPixels(pixels);
    result.Apply();
    return result;
  }

  // 편집한 누끼를 받아서 초록 테두리를 다시 그림 (모델 추론 없이 알파값만 사용).
  //  - 고양이 픽셀 = 불투명 && 기존 초록색 아님 → 원본 색 유지
  //  - 그 실루엣을 팽창한 링 → 초록
  //  - 나머지 → 투명
  public Texture2D RebuildOutline(Texture2D edited)
  {
    int w = edited.width, h = edited.height;
    Color32[] px = edited.GetPixels32();
    Color32 green = OutlineGreen;   // RemoveBackground와 같은 형광 초록

    bool IsGreen(Color32 c) =>
      c.a > 10 &&
      Mathf.Abs(c.r - green.r) < 45 &&
      Mathf.Abs(c.g - green.g) < 45 &&
      Mathf.Abs(c.b - green.b) < 45;

    // 1. 저해상도(160×160) 실루엣 판정: 불투명 && 초록 아님
    int mw = 160, mh = 160;
    bool[,] solid = new bool[mh, mw];
    for (int my = 0; my < mh; my++)
    {
      for (int mx = 0; mx < mw; mx++)
      {
        int sx = Mathf.Clamp((int)((mx + 0.5f) / mw * w), 0, w - 1);
        int sy = Mathf.Clamp((int)((my + 0.5f) / mh * h), 0, h - 1);
        Color32 c = px[sy * w + sx];
        solid[my, mx] = c.a > 128 && !IsGreen(c);
      }
    }

    // 2. 바깥으로 팽창(dilation)해서 테두리 영역 만들기
    bool[,] outline = DilateOutline(solid);

    // 3. 결과 픽셀 쓰기
    Color32[] outPx = new Color32[px.Length];
    Color32 clear = new Color32(0, 0, 0, 0);
    for (int y = 0; y < h; y++)
    {
      for (int x = 0; x < w; x++)
      {
        int idx = y * w + x;
        int mx = Mathf.Clamp((int)((float)x / w * mw), 0, mw - 1);
        int my = Mathf.Clamp((int)((float)y / h * mh), 0, mh - 1);

        Color32 src = px[idx];
        if (src.a > 128 && !IsGreen(src))
          outPx[idx] = src;                 // 고양이 → 원본 색
        else if (outline[my, mx])
          outPx[idx] = green;               // 테두리 → 초록
        else
          outPx[idx] = clear;               // 나머지 → 투명
      }
    }

    Texture2D result = new Texture2D(w, h, TextureFormat.RGBA32, false);
    result.SetPixels32(outPx);
    result.Apply();
    return result;
  }

  const float CropMarginRatio = 0.06f;   // 잘라낼 때 내용 주변에 남길 여백 비율. 고정값.

  // 투명하지 않은 픽셀이 차지하는 범위(+ 여백)를 구함. 내용이 없으면 텍스처 전체.
  public RectInt GetContentBounds(Texture2D tex)
  {
    int w = tex.width, h = tex.height;
    Color32[] p = tex.GetPixels32();
    int minX = w, minY = h, maxX = -1, maxY = -1;
    for (int y = 0; y < h; y++)
      for (int x = 0; x < w; x++)
        if (p[y * w + x].a > 8)
        {
          if (x < minX) minX = x;
          if (x > maxX) maxX = x;
          if (y < minY) minY = y;
          if (y > maxY) maxY = y;
        }

    if (maxX < 0) return new RectInt(0, 0, w, h);   // 내용 없음 → 전체 반환

    int m = Mathf.RoundToInt(Mathf.Max(maxX - minX + 1, maxY - minY + 1) * CropMarginRatio);
    minX = Mathf.Max(0, minX - m);
    minY = Mathf.Max(0, minY - m);
    maxX = Mathf.Min(w - 1, maxX + m);
    maxY = Mathf.Min(h - 1, maxY + m);
    return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
  }

  // 주어진 범위로 잘라낸 새 텍스처
  public Texture2D CropRect(Texture2D src, RectInt r)
  {
    var pixels = src.GetPixels(r.x, r.y, r.width, r.height);
    var t = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false);
    t.SetPixels(pixels);
    t.Apply();
    return t;
  }

  // src를 비율 그대로 유지한 채 (targetW x targetH) 캔버스 가운데에 맞춰 넣은 새 텍스처.
  // 남는 자리는 투명. 카메라 프레임 비율과 항상 일치시키기 위해 씀.
  public Texture2D FitToCanvas(Texture2D src, int targetW, int targetH)
  {
    float scale = Mathf.Min((float)targetW / src.width, (float)targetH / src.height);
    int dw = Mathf.Max(1, Mathf.RoundToInt(src.width * scale));
    int dh = Mathf.Max(1, Mathf.RoundToInt(src.height * scale));
    int ox = (targetW - dw) / 2;
    int oy = (targetH - dh) / 2;

    Color32[] srcPx = src.GetPixels32();
    Color32[] dst = new Color32[targetW * targetH];   // 기본값 = 전부 투명

    for (int y = 0; y < dh; y++)
    {
      int sy = Mathf.Clamp((int)((y + 0.5f) / dh * src.height), 0, src.height - 1);
      for (int x = 0; x < dw; x++)
      {
        int sx = Mathf.Clamp((int)((x + 0.5f) / dw * src.width), 0, src.width - 1);
        dst[(oy + y) * targetW + (ox + x)] = srcPx[sy * src.width + sx];
      }
    }

    var t = new Texture2D(targetW, targetH, TextureFormat.RGBA32, false);
    t.SetPixels32(dst);
    t.Apply();
    return t;
  }

  // 실루엣 마스크(true=고양이)를 OutlineThickness 만큼 바깥으로 팽창시킨 테두리 마스크 반환
  bool[,] DilateOutline(bool[,] mask)
  {
    int h = mask.GetLength(0), w = mask.GetLength(1);
    bool[,] outline = new bool[h, w];
    for (int y = 0; y < h; y++)
    {
      for (int x = 0; x < w; x++)
      {
        if (!mask[y, x]) continue;
        for (int dy = -OutlineThickness; dy <= OutlineThickness; dy++)
        {
          for (int dx = -OutlineThickness; dx <= OutlineThickness; dx++)
          {
            int ny = y + dy, nx = x + dx;
            if (nx >= 0 && nx < w && ny >= 0 && ny < h)
              outline[ny, nx] = true;
          }
        }
      }
    }
    return outline;
  }
}
