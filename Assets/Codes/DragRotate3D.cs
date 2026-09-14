using UnityEngine;
using UnityEngine.EventSystems;

// 드래그로 Target을 상하·좌우 회전시킴 (자동 회전 없음).
//
// 이 스크립트는 "드래그 입력을 받는 판"에 붙이고, Target에 실제로 돌릴 오브젝트를 넣는다.
// 입력 판을 전체화면 투명 이미지(예: Overlay)로 두면:
//   - 화면 아무 데나 드래그해도 회전
//   - 카드가 옆면(90°)으로 돌아가도 계속 조작 가능 (입력 판이 안 얇아지니까)
// Target을 비우면 자기 자신을 돌린다.
public class DragRotate3D : MonoBehaviour, IDragHandler, IEndDragHandler
{
  [Header("연결")]
  public Transform Target;               // 실제로 회전할 오브젝트 (비우면 이 오브젝트)

  [Header("회전")]
  public float Sensitivity = 0.25f;      // 드래그 1px 당 목표 각도 변화
  public float Smoothing = 12f;          // 클수록 목표를 빨리 따라감 (부드러움)
  public float InertiaDamping = 0.9f;    // 놓은 뒤 미끄러짐 (0~1, 0이면 관성 없음)

  [Header("시작 각도")]
  public float StartYaw = -18f;
  public float StartPitch = 10f;

  float targetYaw, targetPitch;   // 드래그가 즉시 바꾸는 목표
  float curYaw, curPitch;         // 목표를 부드럽게 쫓아 실제 적용되는 값
  float velYaw, velPitch;
  bool dragging;

  Transform T => Target != null ? Target : transform;

  public float Yaw => curYaw;

  void OnEnable() => ResetRotation();

  // 카드를 다시 열 때 등, 시작 각도로 되돌리기
  public void ResetRotation()
  {
    targetYaw = curYaw = StartYaw;
    targetPitch = curPitch = StartPitch;
    velYaw = velPitch = 0f;
    T.localRotation = Quaternion.Euler(curPitch, curYaw, 0f);
  }

  public void OnDrag(PointerEventData e)
  {
    dragging = true;
    float dYaw = -e.delta.x * Sensitivity;
    float dPitch = e.delta.y * Sensitivity;

    targetYaw += dYaw;
    targetPitch += dPitch;

    velYaw = dYaw;
    velPitch = dPitch;
  }

  public void OnEndDrag(PointerEventData e) => dragging = false;

  void Update()
  {
    // 놓은 뒤 관성으로 목표값이 조금 더 이동
    if (!dragging && (Mathf.Abs(velYaw) > 0.02f || Mathf.Abs(velPitch) > 0.02f))
    {
      targetYaw += velYaw;
      targetPitch += velPitch;
      velYaw *= InertiaDamping;
      velPitch *= InertiaDamping;
    }

    // 실제 회전이 목표를 부드럽게 쫓아감 (프레임레이트 무관)
    float t = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
    curYaw = Mathf.Lerp(curYaw, targetYaw, t);
    curPitch = Mathf.Lerp(curPitch, targetPitch, t);

    T.localRotation = Quaternion.Euler(curPitch, curYaw, 0f);
  }
}
