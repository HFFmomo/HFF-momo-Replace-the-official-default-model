using System;
using UnityEngine;
using HumanAPI;

namespace HFFHairPatch
{
    // Jinmei Q cat-ear idle gesture driver (v1, 2026-12-24).
    // Uses the two baked blend shapes EarFoldL / EarFoldR (0..100): 0 = ears upright, 100 = folded flat (airplane ears).
    // Every few seconds the ears do a very quick flick: both ears fold, one ear folds, or both half-fold for a short beat,
    // then spring back. Local visual overlay only; never touches the face shape weights.
    public sealed class JinmeiEarDriver : MonoBehaviour
    {
        private SkinnedMeshRenderer body;
        private int earL = -1;
        private int earR = -1;
        private System.Random rng;
        // 0 = idle, 1 = folding, 2 = holding, 3 = rising
        private int state = 0;
        private float stateTimer = 0f;
        private float idleDelay = 2.2f;
        private float foldDur = 0.08f;
        private float holdDur = 0.12f;
        private float riseDur = 0.22f;
        private float startL = 0f, startR = 0f;
        private float targetL = 0f, targetR = 0f;
        private float foldL = 0f, foldR = 0f;
        private float appliedL = -1f, appliedR = -1f;
        private int foldCount = 0;

        private float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        public void Initialize(SkinnedMeshRenderer renderer, Ragdoll rd)
        {
            body = renderer;
            earL = -1; earR = -1;
            if (body != null && body.sharedMesh != null)
            {
                Mesh mesh = body.sharedMesh;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string sn = mesh.GetBlendShapeName(i);
                    if (sn == "EarFoldL") earL = i;
                    else if (sn == "EarFoldR") earR = i;
                }
            }
            rng = new System.Random(Environment.TickCount * 397 + GetInstanceID());
            state = 0; stateTimer = 0f; idleDelay = Range(1.8f, 4.5f);
            foldL = 0f; foldR = 0f; appliedL = -1f; appliedR = -1f; foldCount = 0;
            ApplyWeights(true);
            if (earL < 0 && earR < 0) Debug.LogWarning("[HFFHairPatch] Jinmei ear driver: EarFoldL/EarFoldR shapes missing on " + (body != null ? body.name : "<null>"));
            else Debug.Log("[HFFHairPatch] Jinmei ear driver initialized: EarFoldL=" + earL + " EarFoldR=" + earR + " smr=" + body.name + " mode=fast-fold idle=1.8-4.5s");
        }

        private void ApplyWeights(bool force)
        {
            if (body == null) return;
            float wl = foldL * 100f, wr = foldR * 100f;
            if (earL >= 0 && (force || Math.Abs(wl - appliedL) > 0.01f)) { body.SetBlendShapeWeight(earL, wl); appliedL = wl; }
            if (earR >= 0 && (force || Math.Abs(wr - appliedR) > 0.01f)) { body.SetBlendShapeWeight(earR, wr); appliedR = wr; }
        }

        private void LateUpdate()
        {
            if (body == null || (earL < 0 && earR < 0)) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (dt > 0.05f) dt = 0.05f;
            stateTimer += dt;
            if (state == 0)
            {
                if (stateTimer >= idleDelay)
                {
                    state = 1; stateTimer = 0f; foldCount++;
                    startL = foldL; startR = foldR;
                    foldDur = Range(0.07f, 0.10f);
                    holdDur = Range(0.08f, 0.22f);
                    riseDur = Range(0.18f, 0.28f);
                    double r = rng.NextDouble();
                    if (r < 0.45) { targetL = 1f; targetR = 1f; }
                    else if (r < 0.80)
                    {
                        if (rng.NextDouble() < 0.5) { targetL = 1f; targetR = 0f; }
                        else { targetL = 0f; targetR = 1f; }
                    }
                    else { targetL = 0.55f; targetR = 0.55f; }
                }
            }
            else if (state == 1)
            {
                float t = Mathf.Clamp01(stateTimer / foldDur);
                float s = t * t * (3f - 2f * t);
                foldL = Mathf.Lerp(startL, targetL, s);
                foldR = Mathf.Lerp(startR, targetR, s);
                if (t >= 1f)
                {
                    foldL = targetL; foldR = targetR;
                    state = 2; stateTimer = 0f;
                    if (foldCount <= 3) Debug.Log(string.Format("[HFFHairPatch] Jinmei ears folded #{0}: L={1:F2} R={2:F2} fold={3:F3}s hold={4:F3}s rise={5:F3}s", foldCount, foldL, foldR, foldDur, holdDur, riseDur));
                }
            }
            else if (state == 2)
            {
                if (stateTimer >= holdDur)
                {
                    state = 3; stateTimer = 0f;
                    targetL = foldL; targetR = foldR;
                }
            }
            else if (state == 3)
            {
                float t = Mathf.Clamp01(stateTimer / riseDur);
                float s = t * t * (3f - 2f * t);
                foldL = targetL * (1f - s);
                foldR = targetR * (1f - s);
                if (t >= 1f)
                {
                    foldL = 0f; foldR = 0f;
                    state = 0; stateTimer = 0f;
                    idleDelay = Range(1.8f, 4.5f);
                }
            }
            ApplyWeights(false);
        }
    }
}
