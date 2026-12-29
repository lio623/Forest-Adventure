using System.Collections;
using UnityEngine;

/// <summary>
/// 顺序机关控制器：记录玩家触发开关的顺序。
/// 输入正确顺序后打开石门；输入错误顺序会清空进度并重置指示灯。
/// 可以用于石柱机关，也可以用于地面压力板机关。
/// </summary>
public class SequenceGateController : MonoBehaviour
{
    [Tooltip("正确顺序。用 SequenceSwitch.index 作为编号。")]
    public int[] correctSequence = new int[0];

    [Tooltip("所有参与机关的开关，用于错误时统一重置指示灯")]
    public SequenceSwitch[] switches = new SequenceSwitch[0];

    [Tooltip("要打开/升起的石门 Transform")]
    public Transform gateDoor;

    [Tooltip("石门打开时在本地坐标上的位移")]
    public Vector3 gateOpenOffset = new Vector3(0f, 3.2f, 0f);

    [Tooltip("石门打开动画时长")]
    public float gateOpenDuration = 1f;

    [Header("可选效果")]
    public bool shakeCameraOnSolve;
    public CameraFollow cameraFollow;
    public float shakeDuration = 0.45f;
    public float shakeMagnitude = 0.10f;

    int progress;
    bool solved;

    public bool IsSolved { get { return solved; } }

    public void Press(int index)
    {
        if (solved || correctSequence == null || correctSequence.Length == 0)
            return;

        if (progress < correctSequence.Length && index == correctSequence[progress])
        {
            if (switches != null && index >= 0 && index < switches.Length &&
                switches[index] != null)
                switches[index].SetIndicator(true);

            progress++;
            if (progress >= correctSequence.Length)
                Solve();
        }
        else
        {
            ResetProgress();
        }
    }

    void ResetProgress()
    {
        progress = 0;
        if (switches != null)
        {
            foreach (SequenceSwitch item in switches)
            {
                if (item != null)
                    item.SetIndicator(false);
            }
        }
    }

    void Solve()
    {
        solved = true;

        if (shakeCameraOnSolve && cameraFollow != null)
            cameraFollow.Shake(shakeDuration, shakeMagnitude);

        if (gateDoor != null)
            StartCoroutine(OpenGate());
    }

    IEnumerator OpenGate()
    {
        Vector3 startPosition = gateDoor.localPosition;
        Vector3 endPosition = startPosition + gateOpenOffset;
        float elapsed = 0f;

        while (elapsed < gateOpenDuration)
        {
            elapsed += Time.deltaTime;
            gateDoor.localPosition = Vector3.Lerp(
                startPosition, endPosition, Mathf.Clamp01(elapsed / gateOpenDuration));
            yield return null;
        }

        gateDoor.localPosition = endPosition;
        foreach (Collider col in gateDoor.GetComponentsInChildren<Collider>(true))
            col.enabled = false;
    }
}
