using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Quest에서 시작 시 시점이 너무 낮을 때 Camera Offset을 올려 최소 눈높이를 보장합니다.
/// XR Origin (XR Rig)에 붙여 사용하세요.
/// </summary>
[RequireComponent(typeof(XROrigin))]
public class XRHeightFix : MonoBehaviour
{
    [Tooltip("이 높이(m)보다 낮게 시작하면 보정합니다.")]
    public float minEyeHeight = 1.3f;

    [Tooltip("보정 시 맞출 눈높이(m).")]
    public float targetEyeHeight = 1.6f;

    [Tooltip("트래킹 안정화를 기다리는 시간(초).")]
    public float settleDelay = 0.5f;

    XROrigin _origin;

    IEnumerator Start()
    {
        _origin = GetComponent<XROrigin>();
        yield return new WaitForSeconds(settleDelay);

        // 헤드셋 위치가 들어올 때까지 최대 3초 대기
        float t = 0f;
        while (t < 3f && _origin.Camera != null && _origin.Camera.transform.localPosition == Vector3.zero)
        {
            t += Time.deltaTime;
            yield return null;
        }

        Apply();
    }

    public void Apply()
    {
        if (_origin == null || _origin.Camera == null || _origin.CameraFloorOffsetObject == null) return;

        float eye = _origin.CameraInOriginSpaceHeight; // 원점(바닥) 기준 카메라 높이
        if (eye >= minEyeHeight) return;

        var offset = _origin.CameraFloorOffsetObject.transform;
        var p = offset.localPosition;
        p.y += targetEyeHeight - eye;
        offset.localPosition = p;
        Debug.Log($"[XRHeightFix] eye {eye:F2}m -> {targetEyeHeight:F2}m (offset y={p.y:F2})");
    }
}
