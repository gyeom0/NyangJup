using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

// 드래그가 아닌 '탭'일 때만 OnTap 실행.
// 같은 오브젝트의 DragRotate3D와 공존 가능 — 드래그로 판정되면 EventSystem이
// 클릭(OnPointerClick)을 취소하므로, 카드 돌리려고 드래그한 경우엔 OnTap이 안 불린다.
[RequireComponent(typeof(UnityEngine.UI.Graphic))]
public class TapToClose : MonoBehaviour, IPointerClickHandler
{
  public UnityEvent OnTap;

  public void OnPointerClick(PointerEventData e)
  {
    if (e.dragging) return;   // 혹시 모를 경우 대비 한 번 더 확인
    OnTap?.Invoke();
  }
}
