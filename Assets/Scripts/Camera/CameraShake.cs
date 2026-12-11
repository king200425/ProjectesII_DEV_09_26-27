using System.Collections;
using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public float shakeDuration = 0.2f;
    public float shakeStrength = 0.12f;

    private Coroutine shakeCoroutine;
    private Vector3 baseLocalPosition;
    private bool isShaking;

    public void Shake()
    {
        Shake(shakeDuration, shakeStrength);
    }

    public void Shake(float duration, float strength)
    {
        if (duration <= 0f || strength <= 0f) return;

        if (!isShaking)
            baseLocalPosition = transform.localPosition;

        if (shakeCoroutine != null)
            StopCoroutine(shakeCoroutine);

        shakeCoroutine = StartCoroutine(ShakeRoutine(duration, strength));
    }

    IEnumerator ShakeRoutine(float duration, float strength)
    {
        isShaking = true;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float currentStrength = strength * damper;
            float x = Random.Range(-1f, 1f) * currentStrength;
            float y = Random.Range(-1f, 1f) * currentStrength;

            transform.localPosition = baseLocalPosition + new Vector3(x, y, 0f);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        transform.localPosition = baseLocalPosition;
        isShaking = false;
        shakeCoroutine = null;
    }

    void OnDisable()
    {
        if (isShaking)
        {
            transform.localPosition = baseLocalPosition;
            isShaking = false;
        }
        shakeCoroutine = null;
    }
}
