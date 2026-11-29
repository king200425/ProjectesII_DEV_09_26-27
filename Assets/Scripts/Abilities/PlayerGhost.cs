using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerGhost : MonoBehaviour
{
    [Header("Disappear Settings")]
    public float disappearDuration = 0.5f;

    [Header("Ghost Gun")]
    public Transform gunPivot;
    public Transform gunFlip;
    public Transform muzzlePoint;
    public GameObject bulletPrefab;

    private List<RecordedFrame> frames;
    private List<RecordedShot> shots;

    private GhostAnimation ghostAnimation;
    private SpriteRenderer ghostSprite;
    private GunRecoil gunRecoil;

    private bool isReplaying = false;

    private PlayerRecorder playerRecorder;
    private GhostReplayBody replayBody;

    void Awake()
    {
        ghostAnimation = GetComponent<GhostAnimation>();

        // Find ghost body, not gun
        SpriteRenderer[] sprites =
            GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer sprite in sprites)
        {
            if (sprite.gameObject.name == "Visual")
            {
                ghostSprite = sprite;
                break;
            }
        }

        if (ghostSprite == null)
        {
            UnityEngine.Debug.LogError(
                "Ghost Visual SpriteRenderer missing!");
        }

        if (gunPivot != null)
        {
            gunRecoil = gunPivot.GetComponentInChildren<GunRecoil>();
        }
    }

    public void SetInitialPose(bool facingLeft, float gunAngle)
    {
        if (ghostSprite != null)
            ghostSprite.flipX = facingLeft;

        if (gunPivot != null)
            gunPivot.rotation = Quaternion.Euler(0f, 0f, gunAngle);

        if (gunFlip != null)
        {
            gunFlip.localScale = new Vector3(
                1f,
                facingLeft ? -1f : 1f,
                1f
            );
        }
    }

    public void StartReplay(
        List<RecordedFrame> recordedFrames,
        List<RecordedShot> recordedShots)
    {
        TryStartReplay(recordedFrames, recordedShots);
    }

    public bool TryStartReplay(
        List<RecordedFrame> recordedFrames,
        List<RecordedShot> recordedShots,
        PlayerRecorder owner = null)
    {
        if (isReplaying || recordedFrames == null || recordedFrames.Count < 2)
            return false;

        frames = new List<RecordedFrame>(recordedFrames);
        shots = new List<RecordedShot>(recordedShots);

        isReplaying = true;

        // Find the player recorder
        playerRecorder = owner != null ? owner : FindFirstObjectByType<PlayerRecorder>();

        if (playerRecorder != null)
        {
            playerRecorder.SetReplaying(true);
        }

        replayBody = GetComponent<GhostReplayBody>();
        if (replayBody == null) replayBody = gameObject.AddComponent<GhostReplayBody>();
        replayBody.BeginReplay(frames, playerRecorder);

        StartCoroutine(Replay());
        return true;
    }

    IEnumerator Replay()
    {
        float elapsed = 0f;
        int frameIndex = 0;
        int shotIndex = 0;

        float replayDuration = frames[frames.Count - 1].time;

        while (elapsed < replayDuration)
        {
            elapsed += Time.deltaTime;

            // Find movement frame
            while (frameIndex < frames.Count - 2 &&
                   frames[frameIndex + 1].time < elapsed)
            {
                frameIndex++;
            }

            RecordedFrame a = frames[frameIndex];
            RecordedFrame b = frames[frameIndex + 1];

            float t = Mathf.InverseLerp(a.time, b.time, elapsed);

            // The solid replay body samples this route in the physics step.

            // Replay facing direction
            if (ghostSprite != null)
                ghostSprite.flipX = a.facingLeft;

            // Replay movement animation
            if (ghostAnimation != null)
                ghostAnimation.SetMoving(a.isMoving);

            // Replay gun rotation
            float angle = Mathf.LerpAngle(
                a.gunAngle,
                b.gunAngle,
                t
            );

            if (gunPivot != null)
                gunPivot.rotation = Quaternion.Euler(0f, 0f, angle);

            if (gunFlip != null)
            {
                bool aimingLeft =
                    Mathf.Cos(angle * Mathf.Deg2Rad) < 0f;

                gunFlip.localScale = new Vector3(
                    1f,
                    aimingLeft ? -1f : 1f,
                    1f
                );
            }

            // Replay shots at recorded times
            while (shotIndex < shots.Count &&
                   shots[shotIndex].time <= elapsed)
            {
                FireRecordedShot(shots[shotIndex]);
                shotIndex++;
            }

            yield return null;
        }

        // Restore final recorded frame
        RecordedFrame lastFrame = frames[frames.Count - 1];

        if (replayBody != null) replayBody.FinishReplay(lastFrame.position);
        else transform.position = lastFrame.position;

        if (ghostSprite != null)
            ghostSprite.flipX = lastFrame.facingLeft;

        if (gunPivot != null)
        {
            gunPivot.rotation = Quaternion.Euler(
                0f, 0f, lastFrame.gunAngle);
        }

        if (gunFlip != null)
        {
            gunFlip.localScale = new Vector3(
                1f,
                lastFrame.facingLeft ? -1f : 1f,
                1f
            );
        }

        // Fire any shots recorded at the very end
        while (shotIndex < shots.Count)
        {
            FireRecordedShot(shots[shotIndex]);
            shotIndex++;
        }

        // Play disappear animation
        if (ghostAnimation != null)
        {
            ghostAnimation.SetMoving(false);
            ghostAnimation.Disappear();
        }

        UnityEngine.Debug.Log("Ghost disappearing!");

        yield return new WaitForSeconds(disappearDuration);

        isReplaying = false;

        if (playerRecorder != null)
        {
            playerRecorder.SetReplaying(false);
        }

        Destroy(gameObject);
    }

    void OnDisable()
    {
        if (replayBody != null) replayBody.StopSolid();
        if (isReplaying && playerRecorder != null) playerRecorder.SetReplaying(false);
        isReplaying = false;
    }

    void FireRecordedShot(RecordedShot shot)
    {
        if (bulletPrefab == null || muzzlePoint == null)
            return;

        // Spawn bullet from the ghost's own gun
        GameObject bullet = Instantiate(
            bulletPrefab,
            muzzlePoint.position,
            shot.rotation
        );

        Bullet projectile = bullet.GetComponent<Bullet>();
        if (projectile != null)
            projectile.isGhostBullet = true;

        // Play gun recoil
        if (gunRecoil != null)
            gunRecoil.PlayRecoil();
    }
}

