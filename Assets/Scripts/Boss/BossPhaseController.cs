using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class BossPhaseController : MonoBehaviour
{
    [Header("Health and phases")]
    [Min(1)] public int maxHealth = 120;
    [Range(0,1)] public float phaseTwoAt = 2f/3f;
    [Range(0,1)] public float phaseThreeAt = .25f;
    [Header("Body and separate hands")]
    public Animator bodyAnimator;
    public SpriteRenderer bodyRenderer;
    public Collider2D bodyCollider;
    public Transform handsRoot;
    public Transform leftHand;
    public Transform rightHand;
    public Transform fourHandsRoot;
    [Header("Phase transitions")]
    [Min(.1f)] public float phaseTwoHurtSeconds = .25f;
    [Min(0)] public float phaseTwoPauseSeconds = 1f;
    [Min(.1f)] public float phaseTwoRoarSeconds = 1.05f;
    [Min(.01f)] public float handsAppearSeconds = 2.1f;
    [Min(0)] public float phaseTwoSettleSeconds = .45f;
    public AnimationClip fourHandTransform;
    [Header("Defeat fall")]
    public Sprite defeatedSprite;
    [Min(.1f)] public float deathGravity = 24f;
    [Min(.01f)] public float deathTurnSeconds = .4f;
    public float deathRestAngle = -68f;
    [Min(.001f)] public float groundClearance = .025f;
    public LayerMask deathGroundLayers = 1 << 3;
    [Header("Phase and defeat events")]
    public UnityEvent onPhaseTwo = new UnityEvent();
    public UnityEvent onPhaseThree = new UnityEvent();
    public UnityEvent onDefeated = new UnityEvent();

    public int CurrentHealth { get; private set; }
    public int CurrentPhase { get; private set; } = 1;
    public bool IsTransitioning { get; private set; }
    public bool IsDead { get; private set; }
    public bool HasLanded { get; private set; }
    public bool IsPhaseTwoAttacking { get; internal set; }
    public bool IsTransitionHoldingPose { get; private set; }
    public float PhaseTwoRoarDelay => Mathf.Max(.1f,phaseTwoHurtSeconds)+Mathf.Max(0,phaseTwoPauseSeconds);
    public float PhaseTwoHandsDelay => PhaseTwoRoarDelay+Mathf.Max(.1f,phaseTwoRoarSeconds);
    public bool IsInvulnerable => IsDead || IsTransitioning;
    public float HealthFraction => (float)CurrentHealth / Mathf.Max(1,maxHealth);
    public event System.Action Damaged;
    public event System.Action<int,float> TransformationStarted;
    public bool IsDamageFlashOn => !IsDead && flash > 0 && Mathf.Repeat(damagePulseClock,.22f) < .075f;
    Vector3 leftRest, rightRest;
    Transform[] fourHands;
    Vector3[] fourHandRest;
    float clock, flash, damagePulseClock;
    Color bodyColor;
    readonly RaycastHit2D[] deathFloorHits = new RaycastHit2D[16];

    void Awake()
    {
        CurrentHealth = Mathf.Max(1,maxHealth);
        if (leftHand != null) leftRest = leftHand.localPosition;
        if (rightHand != null) rightRest = rightHand.localPosition;
        if (bodyRenderer != null) bodyColor = bodyRenderer.color;
        if (handsRoot != null) handsRoot.gameObject.SetActive(false);
        if (fourHandsRoot != null)
        {
            fourHands = new Transform[fourHandsRoot.childCount];
            fourHandRest = new Vector3[fourHands.Length];
            for (int i = 0; i < fourHands.Length; i++)
            { fourHands[i] = fourHandsRoot.GetChild(i); fourHandRest[i] = fourHands[i].localPosition; }
            fourHandsRoot.gameObject.SetActive(false);
        }
    }
    void Start() { if (bodyAnimator != null) bodyAnimator.Play("Phase1",0,0); }
    public bool TakeDamage(int amount)
    {
        if (!isActiveAndEnabled || Time.timeScale <= 0 || IsInvulnerable || amount <= 0) return false;
        CurrentHealth = Mathf.Max(0,CurrentHealth-amount);
        if (flash <= 0) damagePulseClock = 0;
        flash = .36f;
        Damaged?.Invoke();
        if (CurrentHealth == 0)
        {
            IsDead = true;
            if (bodyCollider != null) bodyCollider.enabled = false;
            if (handsRoot != null) handsRoot.gameObject.SetActive(false);
            if (fourHandsRoot != null) fourHandsRoot.gameObject.SetActive(false);
            if (bodyAnimator != null) bodyAnimator.enabled = false;
            if (bodyRenderer != null)
            {
                if (defeatedSprite != null) bodyRenderer.sprite = defeatedSprite;
                bodyRenderer.color = defeatedSprite != null ? bodyColor : Color.Lerp(bodyColor,new Color(.45f,.48f,.55f,bodyColor.a),.4f);
            }
            StartCoroutine(FallAfterDefeat());
            onDefeated.Invoke();
            return true;
        }
        Advance();
        return true;
    }
    void Advance()
    {
        if (IsTransitioning || IsDead) return;
        if (CurrentPhase == 1 && HealthFraction <= phaseTwoAt) StartCoroutine(TransformTo(2));
        else if (CurrentPhase == 2 && HealthFraction <= phaseThreeAt) StartCoroutine(TransformTo(3));
    }
    IEnumerator TransformTo(int phase)
    {
        IsTransitioning = true;
        if (bodyCollider != null) bodyCollider.enabled = false;
        flash = phase == 2 ? .28f : 0;
        damagePulseClock = 0;
        if (bodyRenderer != null) bodyRenderer.color = bodyColor;
        CurrentPhase = phase;
        float duration = phase == 2 ? PhaseTwoHandsDelay+Mathf.Max(.01f,handsAppearSeconds)+Mathf.Max(0,phaseTwoSettleSeconds)
            : fourHandTransform != null ? Mathf.Max(.01f,fourHandTransform.length) : .5f;
        Transform visual = bodyRenderer != null ? bodyRenderer.transform : null;
        Quaternion restRotation = visual != null ? visual.localRotation : Quaternion.identity;
        Vector3 restScale = visual != null ? visual.localScale : Vector3.one;
        bool handsStarted = false;
        if (phase == 2)
        {
            if (handsRoot != null) { handsRoot.localScale = Vector3.zero; handsRoot.gameObject.SetActive(false); }
            if (bodyAnimator != null) bodyAnimator.Play("Phase1",0,0);
        }
        else
        {
            if (handsRoot != null) handsRoot.gameObject.SetActive(false);
            if (fourHandsRoot != null) fourHandsRoot.gameObject.SetActive(false);
            if (bodyAnimator != null) bodyAnimator.Play("Transform",0,0);
        }
        TransformationStarted?.Invoke(phase,duration);
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime * TimeSlow.WorldScale;
            if (phase == 2)
            {
                float hurtDuration = Mathf.Max(.1f,phaseTwoHurtSeconds);
                IsTransitionHoldingPose = elapsed >= hurtDuration && elapsed < PhaseTwoRoarDelay;
                if (elapsed < PhaseTwoHandsDelay)
                {
                    float t = Mathf.Clamp01(elapsed/hurtDuration);
                    float roar = Mathf.Clamp01((elapsed-PhaseTwoRoarDelay)/Mathf.Max(.1f,phaseTwoRoarSeconds));
                    float flinch = Mathf.Sin(t*Mathf.PI*.5f)*(1-Mathf.SmoothStep(0,1,roar));
                    float power = Mathf.Sin(roar*Mathf.PI);
                    if (visual != null)
                    {
                        float facing = Mathf.Sign(restScale.x);
                        visual.localRotation = restRotation*Quaternion.Euler(0,0,facing*9*flinch+Mathf.Sin(t*48)*1.2f*(1-t));
                        visual.localScale = Vector3.Scale(restScale,new Vector3(1+.045f*flinch+.035f*power,1-.06f*flinch+.06f*power,1));
                    }
                }
                else
                {
                    if (!handsStarted)
                    {
                        handsStarted = true;
                        if (visual != null) { visual.localRotation = restRotation;visual.localScale = restScale; }
                        if (handsRoot != null) handsRoot.gameObject.SetActive(true);
                        if (bodyAnimator != null) bodyAnimator.Play("Phase2",0,0);
                    }
                    float t = Mathf.Clamp01((elapsed-PhaseTwoHandsDelay)/Mathf.Max(.01f,handsAppearSeconds));
                    if (handsRoot != null) handsRoot.localScale = Vector3.one*Mathf.SmoothStep(0,1,t);
                }
            }
            yield return null;
        }
        IsTransitionHoldingPose = false;
        if (phase == 2)
        {
            if (visual != null) { visual.localRotation = restRotation;visual.localScale = restScale; }
            if (handsRoot != null) handsRoot.localScale = Vector3.one;
            onPhaseTwo.Invoke();
        }
        else
        {
            if (bodyAnimator != null) { bodyAnimator.Play("Phase3",0,0); bodyAnimator.Update(0); }
            if (fourHandsRoot != null) fourHandsRoot.gameObject.SetActive(true);
            onPhaseThree.Invoke();
        }
        IsTransitioning = false;
        Advance();
        if (bodyCollider != null) bodyCollider.enabled = !IsInvulnerable;
    }
    IEnumerator FallAfterDefeat()
    {
        if (bodyRenderer == null) yield break;
        Transform visual = bodyRenderer.transform;
        Quaternion startRotation = visual.rotation;
        Quaternion restRotation = startRotation * Quaternion.Euler(0,0,deathRestAngle);
        float speed = 0, turnTime = 0, floorY = 0;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = deathGroundLayers, useTriggers = false };
        while (!HasLanded)
        {
            float delta = Time.deltaTime * TimeSlow.WorldScale;
            if (delta <= 0) { yield return null; continue; }
            turnTime += delta;
            visual.rotation = Quaternion.Slerp(startRotation,restRotation,Mathf.SmoothStep(0,1,Mathf.Clamp01(turnTime/Mathf.Max(.01f,deathTurnSeconds))));
            speed += Mathf.Max(.1f,deathGravity) * delta;
            float distance = speed * delta;
            Bounds bounds = bodyRenderer.bounds;
            const float lift = .3f;
            int count = Physics2D.BoxCast((Vector2)bounds.center+Vector2.up*lift,(Vector2)bounds.size,0,Vector2.down,filter,deathFloorHits,distance+lift+groundClearance);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = deathFloorHits[i];
                if (hit.collider == null || hit.normal.y < .5f || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance <= .0001f && hit.collider.bounds.max.y > bounds.center.y) continue;
                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    floorY = hit.distance <= .0001f
                        ? hit.collider.ClosestPoint(new Vector2(bounds.center.x,bounds.max.y+groundClearance)).y : hit.point.y;
                }
            }
            if (nearest <= distance+lift+groundClearance)
            {
                visual.position += Vector3.up*(floorY+groundClearance-bodyRenderer.bounds.min.y);
                HasLanded = true;
            }
            else visual.position += Vector3.down*distance;
            yield return null;
        }
        while (turnTime < deathTurnSeconds)
        {
            turnTime += Time.deltaTime * TimeSlow.WorldScale;
            visual.rotation = Quaternion.Slerp(startRotation,restRotation,Mathf.SmoothStep(0,1,Mathf.Clamp01(turnTime/Mathf.Max(.01f,deathTurnSeconds))));
            visual.position += Vector3.up*(floorY+groundClearance-bodyRenderer.bounds.min.y);
            yield return null;
        }
        visual.rotation = restRotation;
        visual.position += Vector3.up*(floorY+groundClearance-bodyRenderer.bounds.min.y);
    }
    void Update()
    {
        float delta = Time.deltaTime * TimeSlow.WorldScale;
        clock += delta;
        if (bodyAnimator != null && !IsDead) bodyAnimator.speed = IsTransitionHoldingPose ? 0 : TimeSlow.WorldScale;
        if (IsDead) return;
        if (flash > 0) damagePulseClock += Time.deltaTime;
        flash = Mathf.Max(0,flash-Time.deltaTime);
        if (bodyRenderer != null) bodyRenderer.color = IsDamageFlashOn ? new Color(1,.4f,.4f,bodyColor.a) : bodyColor;
        if (CurrentPhase == 2 && !IsPhaseTwoAttacking)
        {
            if (leftHand != null) leftHand.localPosition = leftRest + Vector3.up * (Mathf.Sin(clock*2.7f)*.018f);
            if (rightHand != null) rightHand.localPosition = rightRest + Vector3.up * (Mathf.Sin(clock*2.7f+.7f)*.018f);
        }
        else if (CurrentPhase == 3 && !IsTransitioning && fourHands != null)
        {
            for (int i = 0; i < fourHands.Length; i++)
                if (fourHands[i] != null) fourHands[i].localPosition = fourHandRest[i] + Vector3.up * (Mathf.Sin(clock*2.7f+i*.7f)*.018f);
        }
    }
}
