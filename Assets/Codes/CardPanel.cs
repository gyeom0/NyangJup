using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;

public class CardPanel : MonoBehaviour
{
  public TextMeshProUGUI NumberText;
  public RawImage CatImage;
  public Image GenderIcon;
  public TextMeshProUGUI NameText;
  public TextMeshProUGUI LocationText;
  public TextMeshProUGUI DateText;
  public TMP_InputField MemoInputField;
  public GameObject Overlay;

  [Header("회전 카드")]
  public DragRotate3D CardRotator;        // 카드 루트(회전 대상)
  public TextMeshProUGUI IdText;          // 카드 뒷면 — 글자만

  public void Show(CatData cat, int index)
  {
    Overlay.SetActive(true);
    NumberText.text = "No." + (index + 1);
    NameText.text = cat.name;
    DateText.text = cat.date;
    LocationText.text = cat.location;
    MemoInputField.text = cat.memo;
    MemoInputField.onValueChanged.AddListener((value) =>
    {
      cat.memo = value;
      GameManager.Instance.SaveCats();
    });

    var tex = ImageLoader.LoadFromPath(cat.photoPath);
    if (tex != null) CatImage.texture = tex;

    if (IdText != null) IdText.text = "#" + cat.id;
    if (CardRotator != null) CardRotator.ResetRotation();

    gameObject.SetActive(true);
  }

  public void OnClickCloseButton()
  {
    Overlay.SetActive(false);
    gameObject.SetActive(false);
  }
}

