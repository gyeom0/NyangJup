using UnityEngine;

// 카드 앞/뒤 전환. 지금 카드의 실제 회전(좌우+상하 전부)을 보고 어느 면이
// 카메라를 향하는지 판정해서 보이지 않는 면은 꺼줌 (UI는 뒷면 컬링이 없어서 직접 처리).
// 이 스크립트는 회전 대상(카드) 자기 자신에 붙어있어야 함.
// Back 오브젝트는 로컬 Y축을 180도 돌려서 앞면 뒤에 겹쳐 배치할 것.
public class CardFlip : MonoBehaviour
{
  public GameObject Front;
  public GameObject Back;

  void Update()
  {
    // 회전이 적용된 "정면" 방향이 원래 정면과 같은 쪽을 보면 앞면, 반대면 뒷면.
    // yaw만 보던 걸 pitch까지 포함한 실제 3D 방향으로 일반화.
    Vector3 frontNormal = transform.rotation * Vector3.forward;
    bool showFront = Vector3.Dot(frontNormal, Vector3.forward) >= 0f;

    if (Front.activeSelf != showFront) Front.SetActive(showFront);
    if (Back.activeSelf == showFront) Back.SetActive(!showFront);
  }
}
