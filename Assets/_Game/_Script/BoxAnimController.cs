using System;
using DG.Tweening;
using UnityEngine;

public class BoxAnimController : MonoBehaviour
{
    [Header("Box Flaps (Gắn 4 nắp thùng vào đây)")]
    public Transform leftFlap;
    public Transform rightFlap;
    public Transform frontFlap;
    public Transform backFlap;

    [Header("Animation Settings")]
    public float duration = 0.5f;

    [Header("Open Settings")]
    [SerializeField] private float openAngleLeft = 0;
    [SerializeField] private float openAngleRight = 0;
    [SerializeField] private float openAngleFront = 0;
    [SerializeField] private float openAngleBack = 0;

    [Tooltip("Hiệu ứng gia tốc. OutBack tạo cảm giác nắp thùng bật ra và hơi nảy nhẹ cực kỳ đã mắt")]
    public Ease easeType = Ease.OutBack;

    private bool isOpen = false;
    private Action _onOpenComplete;

    /// <summary>
    /// Entry point chính: được gọi bởi BoxManager khi người chơi tương tác với hộp.
    /// Chỉ mở (không toggle đóng lại) và gọi callback khi anim hoàn thành.
    /// </summary>
    /// <param name="onComplete">Callback được gọi sau khi anim mở xong.</param>
    public void InteractBoxAnim(Action onComplete = null)
    {
        // Chỉ cho phép mở một lần
        if (isOpen) return;

        _onOpenComplete = onComplete;
        OpenBoxAnim();
    }

    /// <summary>
    /// Phát DOTween animation mở/đóng nắp hộp.
    /// </summary>
    public void OpenBoxAnim()
    {
        isOpen = !isOpen;

        leftFlap.DOKill();
        rightFlap.DOKill();
        frontFlap.DOKill();
        backFlap.DOKill();

        OpenFlaps();
    }

    private void OpenFlaps()
    {
        frontFlap.DOLocalRotate(new Vector3(openAngleFront, 0, 0), duration).SetEase(easeType);
        backFlap.DOLocalRotate(new Vector3(openAngleBack, 0, 0), duration).SetEase(easeType).OnComplete(() =>
        {
            leftFlap.DORotate(new Vector3(0, 0, openAngleLeft), duration).SetEase(easeType);
            rightFlap.DORotate(new Vector3(0, 0, openAngleRight), duration).SetEase(easeType).OnComplete(OnAnimationFinished);
        });
    }

    private void OnAnimationFinished()
    {
        if (isOpen)
        {
            Debug.Log("[BoxAnimController] Thùng đã mở hoàn toàn!");

            // Gọi callback để BoxManager biết lúc nào có thể spawn đồ vật
            _onOpenComplete?.Invoke();
            _onOpenComplete = null;
        }
    }
}
