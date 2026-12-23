using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using HumanAPI;

namespace HFFHairPatch
{
    // Called from the patched RagdollCustomization.BindToSkin (local-model branch).
    // The AssetBundle carries ONLY data (mesh / material / transforms), so we build the
    // game components here with the running game's own Assembly-CSharp types.
    // Runtime driver for the full-body source rig: every one of the 244 source bones is
    // rigidly attached to the closest HFF ragdoll segment (driver 0..15). On every frame each
    // bone follows the delta from its HFF segment's bind transform, relative to the ragdoll root.
    public sealed class RamuneDriver : MonoBehaviour
    {
        private static HumanSegment GetSegment(Ragdoll rd, int d)
        {
            switch (d)
            {
                case 0: return rd.partHips;
                case 1: return rd.partWaist;
                case 2: return rd.partChest;
                case 3: return rd.partHead;
                case 4: return rd.partLeftArm;
                case 5: return rd.partLeftForearm;
                case 6: return rd.partLeftHand;
                case 7: return rd.partLeftThigh;
                case 8: return rd.partLeftLeg;
                case 9: return rd.partLeftFoot;
                case 10: return rd.partRightArm;
                case 11: return rd.partRightForearm;
                case 12: return rd.partRightHand;
                case 13: return rd.partRightThigh;
                case 14: return rd.partRightLeg;
                case 15: return rd.partRightFoot;
                default: return null;
            }
        }

        private static bool IsFiniteMatrix(Matrix4x4 m)
        {
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                {
                    float v = m[r, c];
                    if (float.IsNaN(v) || float.IsInfinity(v)) return false;
                }
            return true;
        }

        private static float MatrixMaxAbsDiff(Matrix4x4 a, Matrix4x4 b)
        {
            float max = 0f;
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                {
                    float diff = Mathf.Abs(a[r, c] - b[r, c]);
                    if (diff > max) max = diff;
                }
            return max;
        }

        private int healthCheckFrames = 0;
        private bool healthCheckLogged = false;
        private void CheckBindHealthInFrame()
        {
            if (healthCheckLogged || ragdoll == null || invBind == null || delta == null) return;
            healthCheckFrames++;
            if (healthCheckFrames < 3) return;
            healthCheckLogged = true;
            bool finite = true; Matrix4x4 zero = Matrix4x4.zero;
            for (int d = 0; d < DriverCount; d++)
            {
                if (!IsFiniteMatrix(invBind[d]) || !IsFiniteMatrix(delta[d])) finite = false;
            }
            int badBones = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i];
                if (b == null) { badBones++; continue; }
                Vector3 lp = b.localPosition; Quaternion lq = b.localRotation;
                if (float.IsNaN(lp.x) || float.IsNaN(lp.y) || float.IsNaN(lp.z) || float.IsNaN(lq.x) || float.IsNaN(lq.y) || float.IsNaN(lq.z) || float.IsNaN(lq.w)) badBones++;
            }
            Debug.Log("[HFFHairPatch] Bind health v7.5: frames=" + healthCheckFrames + " matricesFinite=" + finite + " nonFiniteBones=" + badBones + " bones=" + bones.Length + " root='" + ragdoll.name + "'");
        }

        private Ragdoll ragdoll;
        private Transform[] bones;
        private Vector3[] restPos;
        private int[] driverIndex;
        private int[] parentIndex;
        private bool[] legacyBone;
        private bool[] passiveBone;
        private bool useLegacyLegs = true;
        private int[] order;
        private Transform[] segTransforms;
        private Matrix4x4[] invBind;
        private Matrix4x4[] delta;
        private Quaternion[] driverRot;
        private Vector3[] curPos;
        private Quaternion[] curRot;
        private bool useFk;
        private Vector3 hipsPivot;
        private int hipsDriver;
        private bool useArmDirs;
        private Vector3 kUpperL, kForeL, kUpperR, kForeR;
        private Quaternion dbgArmL = Quaternion.identity, dbgForeL = Quaternion.identity, dbgArmR = Quaternion.identity, dbgForeR = Quaternion.identity;
        // v8.3 palm-orientation retarget: source hand frame + HFF hand roll projected onto the
        // target forearm direction. Gives natural palm toward the body (idle) / down (reaching).
        private bool useHandFrames;
        private Vector3 handDirL, handDirR, palmNormalL, palmNormalR;
        private Quaternion sourceHandFrameL = Quaternion.identity, sourceHandFrameR = Quaternion.identity;
        private Quaternion dbgHandL = Quaternion.identity, dbgHandR = Quaternion.identity;
        private int leftHandIndex = -1;
        private int rightHandIndex = -1;
        private int leftShoulderIndex = -1;
        private int rightShoulderIndex = -1;
        private int armLogCount;
        private float armLogTimer;
        private const int DriverCount = 16;
        private KipfelHairDriver hairDriver;
        public Transform[] Bones { get { return bones; } }
        public Vector3[] RestPos { get { return restPos; } }
        public int[] ParentIndex { get { return parentIndex; } }
        public void SetHairDriver(KipfelHairDriver hd) { hairDriver = hd; }
        // Lowest world-space Y of the 16 HFF ragdoll segments; used as a robust floor estimate for the hair solver.
        public float LowestSegmentY()
        {
            if (segTransforms == null) return 0f;
            float m = float.MaxValue;
            for (int d = 0; d < segTransforms.Length; d++)
            {
                Transform st = segTransforms[d];
                if (st == null) continue;
                float y = st.position.y;
                if (!float.IsNaN(y) && !float.IsInfinity(y) && y < m) m = y;
            }
            return m == float.MaxValue ? 0f : m;
        }

        public void Initialize(Ragdoll rd, SkinnedMeshRenderer renderer)
        {
            if (rd == null || renderer == null) throw new ArgumentNullException("rd/renderer");
            ragdoll = rd;
            bones = renderer.bones;
            int n = bones.Length;
            restPos = new Vector3[n];
            driverIndex = new int[n];
            parentIndex = new int[n];
            bool haveParents = true;
            int hipsIndex = -1;
            for (int i = 0; i < n; i++)
            {
                Transform b = bones[i];
                if (b == null) throw new Exception("RamuneDriver: null bone " + i);
                restPos[i] = b.localPosition;
                string nm = b.name;
                if (nm == null || nm.Length < 4 || nm[0] != 'd') throw new Exception("RamuneDriver: bad bone name '" + nm + "'");
                driverIndex[i] = int.Parse(nm.Substring(1, 2));
                int p = -1;
                // New Kipfel bundles encode source parent: d03_p007_b000_name (p999 = no parent).
                if (nm.Length >= 8 && nm[3] == '_' && nm[4] == 'p')
                {
                    int pv;
                    if (!int.TryParse(nm.Substring(5, 3), out pv)) haveParents = false;
                    else if (pv == 999) p = -1;
                    else if (pv >= 0 && pv < n) p = pv;
                    else haveParents = false;
                }
                else haveParents = false;
                parentIndex[i] = p;
                if (p >= i) haveParents = false;
                if (p < 0 && i != 0) haveParents = false;
                if (nm.EndsWith("_下半身", StringComparison.Ordinal)) hipsIndex = i;
            }
            if (hipsIndex < 0) haveParents = false;
            useFk = haveParents;
            if (useFk)
            {
                hipsPivot = restPos[hipsIndex];
                hipsDriver = driverIndex[hipsIndex];
                if (hipsDriver < 0 || hipsDriver >= DriverCount) throw new Exception("RamuneDriver: bad hips driver " + hipsDriver);
                order = new int[n];
                bool[] visited = new bool[n];
                int count = 0;
                for (int i = 0; i < n; i++) VisitBone(i, visited, ref count);
                if (count != n) throw new Exception("RamuneDriver: FK topological order incomplete");
                // Hybrid retarget: arms/torso/head use FK (fixes stretched hands), while the
                // legs and all their descendants keep the previous version's segment-space
                // placement, which followed the HFF ragdoll legs correctly.
                legacyBone = new bool[n];
                passiveBone = new bool[n];
                // Jinmei Q uses source-proportioned FK legs and rigid child attachment bones
                // (Skirt/Tail/Hair/Shoulders/Toe). Kipfel keeps the proven legacy-leg hybrid.
                bool jinmeiRig = renderer.name == "JinmeiBody";
                useLegacyLegs = !jinmeiRig;
                int passiveCount = 0;
                for (int i = 0; i < n; i++)
                {
                    string boneName = bones[i].name;
                    bool isPassive = boneName != null && boneName.IndexOf("_attach_", StringComparison.Ordinal) >= 0;
                    passiveBone[i] = isPassive;
                    if (isPassive) { passiveCount++; continue; }
                    int ld = driverIndex[i];
                    if (useLegacyLegs && (ld == 7 || ld == 8 || ld == 9 || ld == 13 || ld == 14 || ld == 15)) legacyBone[i] = true;
                }
                if (useLegacyLegs)
                {
                    for (int k = 0; k < n; k++)
                    {
                        int li = order[k]; int lp = parentIndex[li];
                        if (lp >= 0 && legacyBone[lp]) legacyBone[li] = true;
                    }
                }
                Debug.Log("[HFFHairPatch] Rig bone roles: jinmeiRig=" + jinmeiRig + " useLegacyLegs=" + useLegacyLegs + " passiveBones=" + passiveCount);
                curPos = new Vector3[n];
                curRot = new Quaternion[n];
                driverRot = new Quaternion[DriverCount];
            }
            segTransforms = new Transform[DriverCount];
            segTransforms[0] = rd.partHips.transform;
            segTransforms[1] = rd.partWaist.transform;
            segTransforms[2] = rd.partChest.transform;
            segTransforms[3] = rd.partHead.transform;
            segTransforms[4] = rd.partLeftArm.transform;
            segTransforms[5] = rd.partLeftForearm.transform;
            segTransforms[6] = rd.partLeftHand.transform;
            segTransforms[7] = rd.partLeftThigh.transform;
            segTransforms[8] = rd.partLeftLeg.transform;
            segTransforms[9] = rd.partLeftFoot.transform;
            segTransforms[10] = rd.partRightArm.transform;
            segTransforms[11] = rd.partRightForearm.transform;
            segTransforms[12] = rd.partRightHand.transform;
            segTransforms[13] = rd.partRightThigh.transform;
            segTransforms[14] = rd.partRightLeg.transform;
            segTransforms[15] = rd.partRightFoot.transform;
            invBind = new Matrix4x4[DriverCount];
            delta = new Matrix4x4[DriverCount];
            Matrix4x4 invRoot = rd.transform.worldToLocalMatrix;
            // v7.5: use the game's canonical bind matrices (captured by Ragdoll.Awake in HumanSegment.bindPose),
            // exactly like native RagdollModel.BindBone. Capturing from the live pose here is unsafe for remote
            // players: their ragdoll can already be posed/moved when the preset arrives asynchronously. That
            // wrong baseline made the first-join avatar float and its legs twitch until a room rejoin.
            int canonicalValid = 0;
            float maxBindDiff = 0f;
            for (int d = 0; d < DriverCount; d++)
            {
                if (segTransforms[d] == null) throw new Exception("RamuneDriver: null HFF segment " + d);
                HumanSegment hs = GetSegment(rd, d);
                Matrix4x4 canonical = (hs != null) ? hs.bindPose : Matrix4x4.zero;
                Matrix4x4 liveInv = (invRoot * segTransforms[d].localToWorldMatrix).inverse;
                bool ok = hs != null && IsFiniteMatrix(canonical) && Mathf.Abs(canonical.determinant) > 1e-8f;
                invBind[d] = ok ? canonical : liveInv;
                if (ok) { canonicalValid++; float diff = MatrixMaxAbsDiff(canonical, liveInv); if (diff > maxBindDiff) maxBindDiff = diff; }
            }
            Debug.Log("[HFFHairPatch] Bind basis v7.5: canonical=HumanSegment.bindPose valid=" + canonicalValid + "/16 fallbackCurrent=" + (DriverCount - canonicalValid) + " maxAbsDiffVsCurrent=" + maxBindDiff.ToString("F6"));
            if (useFk)
            {
                // Arm direction retargeting (rest-pose aware).
                // Kipfel is modelled in an A-pose (arms roughly 35 degrees below horizontal),
                // while HFF is bound in a T-pose and its 16 ragdoll parts can pick up arbitrary
                // roll/twist while tumbling. Copying the raw global part rotations to the arm
                // therefore over-rotates the already lowered arm, and the independent HFF hand
                // twist folds/twists the wrist and fingers. Instead, drive the source arm by the
                // ACTUAL HFF limb directions: shoulder->elbow for the upper arm/sleeve and
                // elbow->wrist for the forearm. The hand stays in its natural wrist pose relative
                // to the forearm (it gets the forearm orientation), so palm/fingers cannot spin
                // independently. Source joint lengths and the fingertips' A-pose shape are kept.
                int lU = -1, lE = -1, rU = -1, rE = -1;
                int lIdxBase = -1, lPinkyBase = -1, lMidTip = -1, rIdxBase = -1, rPinkyBase = -1, rMidTip = -1;
                for (int i = 0; i < n; i++)
                {
                    string bn = bones[i].name;
                    if (bn.EndsWith("_左腕", StringComparison.Ordinal)) lU = i;
                    else if (bn.EndsWith("_左ひじ", StringComparison.Ordinal)) lE = i;
                    else if (bn.EndsWith("_右腕", StringComparison.Ordinal)) rU = i;
                    else if (bn.EndsWith("_右ひじ", StringComparison.Ordinal)) rE = i;
                    else if (bn.EndsWith("_左手首", StringComparison.Ordinal)) leftHandIndex = i;
                    else if (bn.EndsWith("_右手首", StringComparison.Ordinal)) rightHandIndex = i;
                    else if (bn.EndsWith("_左肩", StringComparison.Ordinal)) leftShoulderIndex = i;
                    else if (bn.EndsWith("_右肩", StringComparison.Ordinal)) rightShoulderIndex = i;
                    else if (bn.EndsWith("_左人指１", StringComparison.Ordinal)) lIdxBase = i;
                    else if (bn.EndsWith("_左小指１", StringComparison.Ordinal)) lPinkyBase = i;
                    else if (bn.EndsWith("_左中指３", StringComparison.Ordinal)) lMidTip = i;
                    else if (bn.EndsWith("_右人指１", StringComparison.Ordinal)) rIdxBase = i;
                    else if (bn.EndsWith("_右小指１", StringComparison.Ordinal)) rPinkyBase = i;
                    else if (bn.EndsWith("_右中指３", StringComparison.Ordinal)) rMidTip = i;
                }
                if (lU >= 0 && lE >= 0 && rU >= 0 && rE >= 0 && leftHandIndex >= 0 && rightHandIndex >= 0)
                {
                    kUpperL = restPos[lE] - restPos[lU];
                    kForeL = restPos[leftHandIndex] - restPos[lE];
                    kUpperR = restPos[rE] - restPos[rU];
                    kForeR = restPos[rightHandIndex] - restPos[rE];
                    useArmDirs = kUpperL.sqrMagnitude > 1e-10f && kForeL.sqrMagnitude > 1e-10f && kUpperR.sqrMagnitude > 1e-10f && kForeR.sqrMagnitude > 1e-10f;
                }
                if (useArmDirs && lIdxBase >= 0 && lPinkyBase >= 0 && lMidTip >= 0 && rIdxBase >= 0 && rPinkyBase >= 0 && rMidTip >= 0)
                {
                    // Source A-pose hand: palm normal from index/pinky spread + wrist->middle tip.
                    // left = cross(pinky->index, finger), right = cross(finger, pinky->index) (mirrored).
                    Vector3 lWidth = restPos[lIdxBase] - restPos[lPinkyBase];
                    Vector3 lFinger = restPos[lMidTip] - restPos[leftHandIndex];
                    Vector3 rWidth = restPos[rIdxBase] - restPos[rPinkyBase];
                    Vector3 rFinger = restPos[rMidTip] - restPos[rightHandIndex];
                    Vector3 npL = Vector3.Cross(lWidth, lFinger);
                    Vector3 npR = Vector3.Cross(rFinger, rWidth);
                    if (npL.sqrMagnitude > 1e-12f && npR.sqrMagnitude > 1e-12f && lFinger.sqrMagnitude > 1e-10f && rFinger.sqrMagnitude > 1e-10f)
                    {
                        palmNormalL = npL.normalized; palmNormalR = npR.normalized;
                        handDirL = lFinger.normalized; handDirR = rFinger.normalized;
                        sourceHandFrameL = Quaternion.LookRotation(handDirL, palmNormalL);
                        sourceHandFrameR = Quaternion.LookRotation(handDirR, palmNormalR);
                        useHandFrames = true;
                    }
                }
                Debug.Log("[HFFHairPatch] Arm dir retargeting v5b enabled=" + useArmDirs + " kUpperL=" + kUpperL + " kForeL=" + kForeL + " kUpperR=" + kUpperR + " kForeR=" + kForeR + " shoulders=" + leftShoulderIndex + "/" + rightShoulderIndex);
                Debug.Log("[HFFHairPatch] Hand retarget v8.5-local mode=target-palm-align sourcePalmL=" + palmNormalL + " sourcePalmR=" + palmNormalR + " handDirL=" + handDirL + " handDirR=" + handDirR + " HFF sphere-hand twist ignored=True");
            }
            Debug.Log("[HFFHairPatch] Driver mode=" + (useFk ? (useLegacyLegs ? "FK_TORSO_ARMS_LEGACY_LEGS" : "FK_TORSO_ARMS_PASSIVE_LEGS") : "legacy") + " bones=" + n);
            Apply();
        }

        private void VisitBone(int i, bool[] visited, ref int count)
        {
            if (visited[i]) return;
            int p = parentIndex[i];
            if (p >= 0 && p < bones.Length) VisitBone(p, visited, ref count);
            visited[i] = true;
            order[count++] = i;
        }

        private void LateUpdate()
        {
            Apply();
            CheckBindHealthInFrame();
            // Hair must be simulated AFTER the main skeleton has been placed for this frame.
            // RamuneDriver overwrites every bone; KipfelHairDriver then overrides only the hair bones.
            if (hairDriver != null) hairDriver.Simulate(Time.unscaledDeltaTime);
            if (useFk && armLogCount < 5)
            {
                armLogTimer += Time.unscaledDeltaTime;
                if (armLogTimer >= 1.5f)
                {
                    armLogTimer = 0f; armLogCount++;
                    Debug.Log(string.Format("[HFFHairPatch] ArmDbg #{0} L setArm={1:F0} setFore={2:F0} wristPos={3} | R setArm={4:F0} setFore={5:F0} wristPos={6}",
                        armLogCount, dbgArmL.eulerAngles, dbgForeL.eulerAngles, leftHandIndex >= 0 ? curPos[leftHandIndex].ToString("F3") : "-",
                        dbgArmR.eulerAngles, dbgForeR.eulerAngles, rightHandIndex >= 0 ? curPos[rightHandIndex].ToString("F3") : "-"));
                    Debug.Log(string.Format("[HFFHairPatch] HandDbg v8.5-local #{0} palmL={1} palmR={2} forearmL={3} forearmR={4} mode=target-palm-align",
                        armLogCount, (dbgHandL * palmNormalL).ToString("F2"), (dbgHandR * palmNormalR).ToString("F2"),
                        (dbgForeL * kForeL.normalized).ToString("F2"), (dbgForeR * kForeR.normalized).ToString("F2")));
                }
            }
        }

        private void Apply()
        {
            if (ragdoll == null || bones == null || invBind == null) return;
            Matrix4x4 invRoot = ragdoll.transform.worldToLocalMatrix;
            for (int d = 0; d < DriverCount; d++)
            {
                Transform st = segTransforms[d];
                if (st == null) { delta[d] = Matrix4x4.identity; continue; }
                delta[d] = (invRoot * st.localToWorldMatrix) * invBind[d];
            }
            if (useFk) { ApplyFk(); return; }
            for (int i = 0; i < bones.Length; i++)
            {
                int d = driverIndex[i];
                if (d < 0 || d >= DriverCount) continue;
                Transform b = bones[i];
                if (b == null) continue;
                b.localPosition = delta[d].MultiplyPoint3x4(restPos[i]);
                b.localRotation = delta[d].rotation;
                b.localScale = Vector3.one;
            }
        }

        // FK retarget: every source bone takes its orientation from the driven HFF segment,
        // but joint positions are chained along the SOURCE parent offsets. This prevents long
        // HFF limbs from acting as wrong pivots and stretching a short source arm/hand.
        // v8.5-local: choose the palm normal in the TORSO frame, not the HFF sphere-hand frame.
        // Torso-down when the arm reaches out (palms face down while standing, and down/back when
        // the torso bends forward to plant the hands), blending to inward body-facing when the
        // forearm lies along the torso (arms hanging at the sides).
        private static Vector3 ComputeWristPalmNormal(Vector3 fingerDir, Vector3 downLocal, Vector3 inwardLocal)
        {
            Vector3 ft = fingerDir.normalized;
            float vertical = Mathf.Abs(Vector3.Dot(ft, downLocal));
            // Wider blend: relaxed arms hanging 20-40 degrees forward/outward off vertical still read as
            // body-facing palms; only arms clearly reaching away from the torso stay palm-down.
            float t = Mathf.InverseLerp(0.55f, 0.97f, vertical);
            float k = t * t * (3f - 2f * t);
            Vector3 towardDown = Vector3.ProjectOnPlane(downLocal, ft);
            Vector3 inward = Vector3.ProjectOnPlane(inwardLocal, ft);
            Vector3 target = towardDown * (1f - k) + inward * k;
            if (target.sqrMagnitude < 1e-8f)
            {
                target = inward;
                if (target.sqrMagnitude < 1e-8f) target = Vector3.ProjectOnPlane(Vector3.forward, ft);
                if (target.sqrMagnitude < 1e-8f) target = Vector3.up;
            }
            return target.normalized;
        }
        private void ApplyFk()
        {
            for (int d = 0; d < DriverCount; d++) driverRot[d] = delta[d].rotation;
            if (!useArmDirs)
            {
                // Ramune / legacy models keep the original per-driver orientation mapping.
                dbgArmL = driverRot[4]; dbgForeL = driverRot[5]; dbgArmR = driverRot[10]; dbgForeR = driverRot[11];
                if (useHandFrames)
                {
                    Vector3 ftL = (dbgForeL * handDirL).normalized;
                    Vector3 hffPalmL = driverRot[6] * Vector3.down;
                    Vector3 nProjL = Vector3.ProjectOnPlane(hffPalmL, ftL);
                    dbgHandL = (nProjL.sqrMagnitude > 1e-8f) ? (Quaternion.LookRotation(ftL, nProjL.normalized) * Quaternion.Inverse(sourceHandFrameL)) : dbgForeL;
                    Vector3 ftR = (dbgForeR * handDirR).normalized;
                    Vector3 hffPalmR = driverRot[12] * Vector3.down;
                    Vector3 nProjR = Vector3.ProjectOnPlane(hffPalmR, ftR);
                    dbgHandR = (nProjR.sqrMagnitude > 1e-8f) ? (Quaternion.LookRotation(ftR, nProjR.normalized) * Quaternion.Inverse(sourceHandFrameR)) : dbgForeR;
                }
            }
            else
            {
                Matrix4x4 invRoot = ragdoll.transform.worldToLocalMatrix;
                Vector3 lS = invRoot.MultiplyPoint3x4(segTransforms[4].position);
                Vector3 lE = invRoot.MultiplyPoint3x4(segTransforms[5].position);
                Vector3 lW = invRoot.MultiplyPoint3x4(segTransforms[6].position);
                Vector3 rS = invRoot.MultiplyPoint3x4(segTransforms[10].position);
                Vector3 rE = invRoot.MultiplyPoint3x4(segTransforms[11].position);
                Vector3 rW = invRoot.MultiplyPoint3x4(segTransforms[12].position);
                Vector3 huL = lE - lS, hfL = lW - lE, huR = rE - rS, hfR = rW - rE;
                // v8.4: the HFF arm is a 2-bone limb (Arm -> Forearm -> spherical Hand).
                // 1) Upper arm: a roll-neutral swing from the source A-pose rest direction to the
                //    actual HFF shoulder->elbow direction. Never copy the ragdoll's arbitrary spin.
                if (huL.sqrMagnitude > 1e-10f) { dbgArmL = Quaternion.FromToRotation(kUpperL.normalized, huL.normalized); }
                if (huR.sqrMagnitude > 1e-10f) { dbgArmR = Quaternion.FromToRotation(kUpperR.normalized, huR.normalized); }
                // 2) Forearm: inherit the upper-arm swing first, then bend at the elbow only by
                //    the shortest arc from the swung rest forearm direction to HFF elbow->wrist.
                //    The old code rotated the forearm independently from its global rest direction;
                //    that can differ by a large roll about the limb axis (elbow/sleeve twist).
                Vector3 swungForeL = dbgArmL * kForeL.normalized;
                Vector3 swungForeR = dbgArmR * kForeR.normalized;
                if (hfL.sqrMagnitude > 1e-10f) { dbgForeL = Quaternion.FromToRotation(swungForeL, hfL.normalized) * dbgArmL; } else { dbgForeL = dbgArmL; }
                if (hfR.sqrMagnitude > 1e-10f) { dbgForeR = Quaternion.FromToRotation(swungForeR, hfR.normalized) * dbgArmR; } else { dbgForeR = dbgArmR; }
                // 3) Wrist/hand/fingers: keep the source model's hand/finger shape, rotate the
                //    fingers with the forearm, then apply an explicit roll around the finger axis so
                //    the source PALM normal faces the semantic target (down for reaching arms,
                //    inward toward the body for hanging/crossed arms, down-back for ground contact).
                //    HFF's spherical Hand part is never used as a palm-direction source.
                if (useHandFrames && handDirL.sqrMagnitude > 1e-8f && handDirR.sqrMagnitude > 1e-8f)
                {
                    Vector3 across = rS - lS;
                    Vector3 inwardL = across.sqrMagnitude > 1e-10f ? across.normalized : invRoot.MultiplyVector(Vector3.right).normalized;
                    Vector3 torsoHips = invRoot.MultiplyPoint3x4(segTransforms[0].position);
                    Vector3 torsoChest = invRoot.MultiplyPoint3x4(segTransforms[2].position);
                    Vector3 torsoUp = torsoChest - torsoHips;
                    Vector3 torsoDown = torsoUp.sqrMagnitude > 1e-8f ? -torsoUp.normalized : invRoot.MultiplyVector(Vector3.down).normalized;
                    // Straighten the wrist: point the source fingers along the forearm axis, then roll
                    // about that axis so the palm normal lands exactly on the semantic target.
                    Vector3 ftL = (dbgForeL * kForeL.normalized).normalized;
                    Vector3 ftR = (dbgForeR * kForeR.normalized).normalized;
                    Vector3 targetPalmL = ComputeWristPalmNormal(ftL, torsoDown, inwardL);
                    Vector3 targetPalmR = ComputeWristPalmNormal(ftR, torsoDown, -inwardL);
                    dbgHandL = Quaternion.LookRotation(ftL, targetPalmL) * Quaternion.Inverse(sourceHandFrameL);
                    dbgHandR = Quaternion.LookRotation(ftR, targetPalmR) * Quaternion.Inverse(sourceHandFrameR);
                }
                else
                {
                    dbgHandL = dbgForeL; dbgHandR = dbgForeR;
                }
            }
            Quaternion r0 = driverRot[hipsDriver];
            // Anchor the FK torso at the SOURCE character's hip rest position carried by the
            // HFF Hips-space delta. Never anchor it at the HFF Hips pivot itself: Kipfel's
            // hips sit ~0.39 m above the HFF Hips pivot, so using the HFF pivot made the
            // whole pelvis/torso jump down to HFF hip height as soon as the ragdoll moved,
            // tearing the mesh apart at the waist. delta[hipsDriver] applied to hipsPivot
            // preserves the source offset and matches the legacy segment-space placement
            // for the hip root, while children still chain along SOURCE bone offsets below.
            Vector3 hipAnchor = delta[hipsDriver].MultiplyPoint3x4(hipsPivot);
            for (int k = 0; k < order.Length; k++)
            {
                int i = order[k];
                int d = driverIndex[i];
                if (d < 0 || d >= DriverCount) { curPos[i] = restPos[i]; curRot[i] = Quaternion.identity; continue; }
                curRot[i] = driverRot[d];
                int p = parentIndex[i];
                // Clavicle bones (left/right shoulder) stay with the chest. Rotating them with the
                // upper-arm direction dragged the shoulder cap and the arm root up/in toward the
                // neck. The upper-arm direction now starts at 左腕/右腕 (idx 94/114), pivoting around
                // the actual shoulder joint; sleeves and forearm/hand follow their arm parents as before.
                if (passiveBone != null && passiveBone[i])
                {
                    // Jinmei attach_* bones (hair/ears/skirt/tail/toe/shoulder) are rigid children of their source parent.
                    curRot[i] = (p >= 0 && p < bones.Length) ? curRot[p] : Quaternion.identity;
                }
                else if (i == leftShoulderIndex || i == rightShoulderIndex)
                {
                    curRot[i] = (p >= 0 && p < bones.Length) ? curRot[p] : driverRot[d];
                }
                // Direction-driven arm chain: upper arm + sleeve follow shoulder->elbow; forearm
                // and the natural wrist/hand/fingers follow elbow->wrist.
                else if (d == 4) curRot[i] = dbgArmL;
                else if (d == 5) curRot[i] = dbgForeL;
                else if (d == 6) curRot[i] = useHandFrames ? dbgHandL : dbgForeL;
                else if (d == 10) curRot[i] = dbgArmR;
                else if (d == 11) curRot[i] = dbgForeR;
                else if (d == 12) curRot[i] = useHandFrames ? dbgHandR : dbgForeR;
                if (legacyBone != null && legacyBone[i]) curPos[i] = delta[d].MultiplyPoint3x4(restPos[i]);
                else if (p < 0 || p >= bones.Length) curPos[i] = hipAnchor + r0 * (restPos[i] - hipsPivot);
                else curPos[i] = curPos[p] + curRot[p] * (restPos[i] - restPos[p]);
            }
            for (int i = 0; i < bones.Length; i++)
            {
                Transform b = bones[i];
                if (b == null) continue;
                b.localPosition = curPos[i];
                b.localRotation = curRot[i];
                b.localScale = Vector3.one;
            }
        }
    }

    // v7.4: the same position-based Verlet solver now also drives Kipfel's tail (bone chain しっぽ3..しっぽ6,
    // appended to the KipfelBody skinned mesh). Tail root bones しっぽ1/しっぽ2 stay pinned to the pelvis so the
    // shirt/vest hem vertices weighted to them never move with the dynamics; しっぽ3..6 carry only the fluffy
    // tail and its ribbon. Tail use lower drag-limited lateral wag + backward trail force, body capsules and floor.
    // Original hair notes (v7.1): position-based (Verlet) hair solver for the independent KipfelHair part, simulated in the
    // character's pelvis (source bone '下半身') frame so world-space walking/running/tumbling of the
    // player does not inject momentum and make the hair flail. Gravity and wind are transformed into
    // that frame; ground contact is still evaluated in world space.
    // - 44 dynamic hair joints (12 roots + 3 rigid front-bang leaves pinned to the skull; six tiny 11mm
    //   attachment bones stay rigid with their hair root).
    // - Gravity + gusting backward wind (only while the torso is upright), air drag, pinned hair roots,
    //   distance constraints, ground contact and 14 analytic body capsules (torso, both arms, both legs).
    // - No Unity rigidbodies/colliders are created; the capsules follow the source skeleton bones and the
    //   floor estimate follows the lowest HFF ragdoll segment. Hat bones/mesh are never touched.
    public sealed class KipfelHairDriver : MonoBehaviour
    {
        private struct Capsule { public Vector3 a; public Vector3 b; public float r; public Vector3 center; public float boundR2; }
        private const int CapsuleCount = 14;
        private RamuneDriver driver;
        private Transform[] bones;
        private Vector3[] restPos;
        private int[] parentIndex;
        private bool[] isHair;
        private bool[] isTail;
        private bool[] isDynamic;
        private int[] depth;
        private int[] rootId;
        private int[] rootMaxDepth;
        private int[] primaryChild;
        private float[] restLen;
        private Vector3[] restOff;
        private int[] hairOrder;
        private int[] dynamicOrder;
        private int[] pinnedOrder;
        private Vector3[] curPos;
        private Vector3[] prevPos;
        private Vector3[] pinnedPos;
        private Quaternion[] pinnedRot;
        private Quaternion[] simRot;
        private Capsule[] capsules;
        private bool[] anchorInside;
        private int headIndex = -1;
        private int iHips = -1, iChest = -1, iNeck = -1;
        private int[] iSh = new int[2], iEl = new int[2], iWr = new int[2];
        private int[] iLegHip = new int[2], iLegKnee = new int[2], iLegAnkle = new int[2], iLegToe = new int[2];
        private bool collisionsEnabled;
        private bool hasState;
        private Vector3 lastSimHeadPos;
        private Vector3 windForward = Vector3.forward;
        private float simTime;
        private bool loggedFirstFrame;
        private const float Gravity = -9.8f;
        private const float WindBack = 4.8f;
        private const float WindSide = 0.30f;
        private const float AirDrag = 9.0f;
        private const float MaxSpeed = 2.0f;
        private const float SolverIterations = 4;
        private const float GroundMargin = 0.020f;
        private const float MinDynamicLen = 0.025f;
        // Tail (しっぽ3..6): calm lateral wag while keeping the natural backward-curving rest pose.
        private const float TailWindBack = 6.8f;
        private const float TailWagSide = 1.25f;
        private const float TailAirDrag = 6.5f;
        private const float TailMaxSpeed = 2.2f;
        private const float TailGroundOffset = 0.055f;
        // v7.5 performance: cap integration substeps and collide only against capsules near each joint. Geometry is unchanged.
        private const float SubstepSeconds = 0.020f;
        private const int MaxSubsteps = 2;

        private static bool IsHairName(string nm)
        {
            if (string.IsNullOrEmpty(nm)) return false;
            // Kipfel Japanese bone names. 帽子リボン/帽子耳 (hat) do not match and stay rigid with the skull.
            return nm.Contains("側髪") || nm.Contains("前髪") || nm.Contains("後髪") || nm.Contains("アホ毛");
        }

        private static bool IsTailName(string nm)
        {
            return !string.IsNullOrEmpty(nm) && nm.Contains("しっぽ");
        }

        private static bool IsStaticTailBase(string nm)
        {
            // Only the tail root pair stays rigid; these two bones also weight the lower shirt/vest hem in the source PMX.
            return !string.IsNullOrEmpty(nm) && (nm.EndsWith("しっぽ1", StringComparison.Ordinal) || nm.EndsWith("しっぽ2", StringComparison.Ordinal));
        }

        private int FindBone(string suffix)
        {
            string tail = "_" + suffix;
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name != null && bones[i].name.EndsWith(tail, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void Initialize(RamuneDriver drv, SkinnedMeshRenderer hr)
        {
            if (drv == null || hr == null) throw new ArgumentNullException("driver/hairRenderer");
            if (hr.sharedMesh == null) throw new Exception("KipfelHairDriver: hair mesh missing");
            driver = drv; bones = drv.Bones; restPos = drv.RestPos; parentIndex = drv.ParentIndex;
            if (bones == null || restPos == null || parentIndex == null) throw new Exception("KipfelHairDriver: driver arrays missing");
            int n = bones.Length;
            isHair = new bool[n]; isTail = new bool[n]; depth = new int[n]; rootId = new int[n]; rootMaxDepth = new int[n];
            restLen = new float[n]; restOff = new Vector3[n]; primaryChild = new int[n];
            for (int i = 0; i < n; i++) { rootId[i] = -1; primaryChild[i] = -1; }
            int hairCount = 0, rootCount = 0, tailCount = 0;
            for (int i = 0; i < n; i++)
            {
                string nm = bones[i] != null ? bones[i].name : null;
                if (nm == null) continue;
                if (nm.EndsWith("_頭", StringComparison.Ordinal)) headIndex = i;
                bool tailName = IsTailName(nm);
                if (!IsHairName(nm) && !tailName) continue;
                isHair[i] = true; hairCount++;
                if (tailName) { isTail[i] = true; tailCount++; }
                int p = parentIndex[i];
                if (p >= 0 && p < n)
                {
                    restOff[i] = restPos[i] - restPos[p]; restLen[i] = restOff[i].magnitude;
                    if (isHair[p]) { depth[i] = depth[p] + 1; rootId[i] = rootId[p]; }
                    else { depth[i] = 0; rootId[i] = i; rootCount++; }
                }
                else { depth[i] = 0; rootId[i] = i; rootCount++; }
                int rr = rootId[i];
                if (depth[i] > rootMaxDepth[rr]) rootMaxDepth[rr] = depth[i];
            }
            if (headIndex < 0) throw new Exception("KipfelHairDriver: head bone '_頭' not found");
            hairOrder = new int[hairCount]; int hc = 0;
            for (int i = 0; i < n; i++) if (isHair[i]) hairOrder[hc++] = i;
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k];
                for (int q = 0; q < hairOrder.Length; q++)
                {
                    int c = hairOrder[q];
                    if (parentIndex[c] != i) continue;
                    if (primaryChild[i] < 0 || restLen[c] > restLen[primaryChild[i]]) primaryChild[i] = c;
                }
            }
            isDynamic = new bool[n]; dynamicOrder = new int[hairCount]; pinnedOrder = new int[hairCount];
            int dc = 0, pc = 0, tailDyn = 0;
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k];
                bool tailBase = isTail[i] && IsStaticTailBase(bones[i].name);
                if (depth[i] >= 1 && restLen[i] >= MinDynamicLen && !tailBase) { isDynamic[i] = true; dynamicOrder[dc++] = i; if (isTail[i]) tailDyn++; }
                else pinnedOrder[pc++] = i;
            }
            // Resize the work lists to exact counts.
            int[] dyn = new int[dc]; Array.Copy(dynamicOrder, dyn, dc); dynamicOrder = dyn;
            int[] pin = new int[pc]; Array.Copy(pinnedOrder, pin, pc); pinnedOrder = pin;
            int pinBad = 0, primBad = 0;
            for (int k = 0; k < pinnedOrder.Length; k++) { int i = pinnedOrder[k]; if (parentIndex[i] >= 0 && isDynamic[parentIndex[i]]) pinBad++; }
            for (int k = 0; k < dynamicOrder.Length; k++) { int i = dynamicOrder[k]; int c = primaryChild[i]; if (c >= 0 && !isDynamic[c]) primBad++; }
            curPos = new Vector3[n]; prevPos = new Vector3[n]; pinnedPos = new Vector3[n]; pinnedRot = new Quaternion[n]; simRot = new Quaternion[n];
            for (int i = 0; i < n; i++) { simRot[i] = Quaternion.identity; pinnedRot[i] = Quaternion.identity; }
            // Body collision bones (all are non-hair source bones driven by the main FK/legacy driver each frame).
            iHips = FindBone("下半身"); iChest = FindBone("上半身2"); iNeck = FindBone("首");
            string[] sideNames = new string[] { "左", "右" };
            for (int s = 0; s < 2; s++)
            {
                iSh[s] = FindBone(sideNames[s] + "腕"); iEl[s] = FindBone(sideNames[s] + "ひじ"); iWr[s] = FindBone(sideNames[s] + "手首");
                iLegHip[s] = FindBone(sideNames[s] + "足"); iLegKnee[s] = FindBone(sideNames[s] + "ひざ"); iLegAnkle[s] = FindBone(sideNames[s] + "足首"); iLegToe[s] = FindBone(sideNames[s] + "つま先");
            }
            collisionsEnabled = iHips >= 0 && iChest >= 0 && iNeck >= 0;
            for (int s = 0; s < 2; s++) collisionsEnabled = collisionsEnabled && iSh[s] >= 0 && iEl[s] >= 0 && iWr[s] >= 0 && iLegHip[s] >= 0 && iLegKnee[s] >= 0 && iLegAnkle[s] >= 0 && iLegToe[s] >= 0;
            capsules = new Capsule[CapsuleCount];
            anchorInside = new bool[CapsuleCount];
            hasState = false; loggedFirstFrame = false; simTime = 0f;
            if (tailCount != 6 || tailDyn != 4) Debug.LogWarning("[HFFHairPatch] Kipfel tail bones not in expected layout: tailBones=" + tailCount + " tailDynamic=" + tailDyn);
            Debug.Log("[HFFHairPatch] Kipfel hair+tail solver v7.5-perf initialized: locref=pelvis(downhill) hair=" + (hairCount - tailCount) + " tailBones=" + tailCount + " tailDynamic=" + tailDyn + " dynamic=" + dynamicOrder.Length + " pinned=" + pinnedOrder.Length + " roots=" + rootCount + " headIdx=" + headIndex + " smr=" + hr.name + " capsuleBonesOk=" + collisionsEnabled + " badPinParent=" + pinBad + " badPrimary=" + primBad + " wind=" + WindBack + " gravity=" + Gravity + " tailWind=" + TailWindBack + " tailWag=" + TailWagSide + " tailDrag=" + TailAirDrag + " substepSeconds=" + SubstepSeconds + " maxSubsteps=" + MaxSubsteps + " nearCapsuleBroadphase=sphere");
        }

        private Vector3 PosOf(int i)
        {
            if (i < 0 || i >= bones.Length) return Vector3.zero;
            return isDynamic[i] ? curPos[i] : pinnedPos[i];
        }

        private void ResetStateToRigid(Matrix4x4 w2l, Quaternion invRefRot)
        {
            // Main driver has just placed every hair bone rigidly from the current head pose. Store the rigid pose in the
            // pelvis reference frame; translations/rotations of the whole player then cancel out of the simulation.
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k];
                Vector3 p = w2l.MultiplyPoint3x4(bones[i].position); Quaternion r = invRefRot * bones[i].rotation;
                curPos[i] = p; prevPos[i] = p; pinnedPos[i] = p; pinnedRot[i] = r; simRot[i] = bones[i].rotation;
            }
            if (headIndex >= 0) lastSimHeadPos = w2l.MultiplyPoint3x4(bones[headIndex].position);
            hasState = true;
        }

        private void UpdatePinnedBones(Matrix4x4 w2l, Quaternion invRefRot)
        {
            // Roots follow the skull rigidly. Tiny attachment bones (11 mm) inherit their hair parent's rigid rotation.
            for (int k = 0; k < pinnedOrder.Length; k++)
            {
                int i = pinnedOrder[k];
                int p = parentIndex[i];
                if (p < 0 || !isHair[p])
                {
                    // Rigid placement made by RamuneDriver this frame, expressed in the pelvis frame.
                    pinnedPos[i] = w2l.MultiplyPoint3x4(bones[i].position);
                    pinnedRot[i] = invRefRot * bones[i].rotation;
                }
                else
                {
                    pinnedRot[i] = pinnedRot[p];
                    pinnedPos[i] = pinnedPos[p] + pinnedRot[p] * restOff[i];
                }
            }
        }

        private void AddCapsule(ref int k, Vector3 a, Vector3 b, float r)
        {
            Capsule cap;
            cap.a = a; cap.b = b; cap.r = r;
            cap.center = (a + b) * 0.5f;
            float br = (b - a).magnitude * 0.5f + r + 1e-4f;
            cap.boundR2 = br * br;
            capsules[k] = cap; k++;
        }

        private void UpdateCapsules(Matrix4x4 w2l)
        {
            if (!collisionsEnabled) return;
            int k = 0;
            Vector3 hipsP = w2l.MultiplyPoint3x4(bones[iHips].position), chestP = w2l.MultiplyPoint3x4(bones[iChest].position), neckP = w2l.MultiplyPoint3x4(bones[iNeck].position);
            AddCapsule(ref k, hipsP, chestP, 0.195f);   // pelvis/waist/chest
            AddCapsule(ref k, chestP, neckP, 0.155f);   // upper chest/neck
            for (int s = 0; s < 2; s++)
            {
                Vector3 sh = w2l.MultiplyPoint3x4(bones[iSh[s]].position), el = w2l.MultiplyPoint3x4(bones[iEl[s]].position), wr = w2l.MultiplyPoint3x4(bones[iWr[s]].position);
                AddCapsule(ref k, sh, el, 0.095f);                      // upper arm + sleeve
                AddCapsule(ref k, el, wr, 0.090f);                      // forearm + sleeve
                Vector3 dir = wr - el; if (dir.sqrMagnitude > 1e-8f) dir.Normalize(); else dir = Vector3.forward;
                AddCapsule(ref k, wr, wr + dir * 0.085f, 0.060f);      // hand
                AddCapsule(ref k, w2l.MultiplyPoint3x4(bones[iLegHip[s]].position), w2l.MultiplyPoint3x4(bones[iLegKnee[s]].position), 0.105f);   // thigh
                AddCapsule(ref k, w2l.MultiplyPoint3x4(bones[iLegKnee[s]].position), w2l.MultiplyPoint3x4(bones[iLegAnkle[s]].position), 0.095f); // shin
                AddCapsule(ref k, w2l.MultiplyPoint3x4(bones[iLegAnkle[s]].position), w2l.MultiplyPoint3x4(bones[iLegToe[s]].position), 0.095f);  // boot
            }
        }

        private static Vector3 ClosestOnSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float l2 = ab.sqrMagnitude;
            if (l2 < 1e-12f) return a;
            float t = Vector3.Dot(p - a, ab) / l2; if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return a + ab * t;
        }

        private static bool PushOut(Vector3 p, Capsule c, out Vector3 normal, out float depth)
        {
            // Cheap bounding-sphere rejection: a capsule is wholly inside the sphere around its midpoint.
            Vector3 dc = p - c.center;
            if (dc.sqrMagnitude > c.boundR2) { normal = Vector3.zero; depth = 0f; return false; }
            Vector3 cp = ClosestOnSegment(p, c.a, c.b); Vector3 dv = p - cp;
            float rr = c.r - 1e-5f; float dsq = dv.sqrMagnitude;
            if (dsq < rr * rr)
            {
                float dist = Mathf.Sqrt(dsq);
                depth = c.r - dist;
                if (dist > 1e-6f) normal = dv / dist; else normal = new Vector3(0f, 0f, -1f);
                return true;
            }
            normal = Vector3.zero; depth = 0f; return false;
        }

        private static bool InsideCapsule(Vector3 p, Capsule c)
        {
            Vector3 dc = p - c.center; if (dc.sqrMagnitude > c.boundR2) return false;
            Vector3 cp = ClosestOnSegment(p, c.a, c.b); float ir = c.r - 1e-4f; return (p - cp).sqrMagnitude < ir * ir;
        }

        private static Quaternion SafeFromTo(Vector3 from, Vector3 to)
        {
            float fl = from.magnitude, tl = to.magnitude;
            if (fl < 1e-7f || tl < 1e-7f || float.IsNaN(fl) || float.IsNaN(tl)) return Quaternion.identity;
            Vector3 a = from / fl, b = to / tl; float d = Vector3.Dot(a, b);
            if (d > 0.999999f) return Quaternion.identity;
            if (d < -0.9999f)
            {
                Vector3 axis = Vector3.Cross(a, Vector3.right);
                if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(a, Vector3.up);
                if (axis.sqrMagnitude < 1e-8f) axis = Vector3.Cross(a, Vector3.forward);
                return Quaternion.AngleAxis(180f, axis.normalized);
            }
            return Quaternion.FromToRotation(a, b);
        }

        // Called by RamuneDriver.LateUpdate immediately after the rigid skeleton pass.
        public void Simulate(float dt)
        {
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (bones == null || headIndex < 0 || bones[headIndex] == null || iHips < 0 || bones[iHips] == null) return;
            float frameDt = Mathf.Clamp(dt, 0.001f, 0.04f);
            // Pelvis reference frame: the player's whole-body translation/rotation is factored out, so walking,
            // running, spinning or tumbling cannot pump momentum into the hair.
            Transform refT = bones[iHips];
            Matrix4x4 l2w = refT.localToWorldMatrix;
            Matrix4x4 w2l = refT.worldToLocalMatrix;
            Quaternion refRot = refT.rotation;
            Quaternion invRefRot = Quaternion.Inverse(refRot);
            Vector3 headLocalNow = w2l.MultiplyPoint3x4(bones[headIndex].position);
            if (!hasState) ResetStateToRigid(w2l, invRefRot);
            else if ((headLocalNow - lastSimHeadPos).sqrMagnitude > 2.25f) ResetStateToRigid(w2l, invRefRot);
            UpdatePinnedBones(w2l, invRefRot);
            UpdateCapsules(w2l);
            Quaternion headRot = bones[headIndex].rotation;
            // Character yaw for the wind, taken from the head's horizontal forward direction.
            Vector3 fwd = headRot * Vector3.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.01f)
            {
                Vector3 targetWind = fwd.normalized;
                // Smooth yaw changes so a quick head turn does not snap the wind direction and fling the hair.
                float windBlend = 1f - Mathf.Exp(-1.2f * frameDt);
                if (windForward.sqrMagnitude < 0.25f) windForward = targetWind;
                else { windForward = Vector3.Slerp(windForward, targetWind, windBlend); if (windForward.sqrMagnitude > 1e-6f) windForward.Normalize(); }
            }
            Vector3 backW = -windForward;
            Vector3 sideW = Vector3.Cross(Vector3.up, windForward);
            if (sideW.sqrMagnitude > 1e-6f) sideW.Normalize(); else sideW = Vector3.right;
            // Gravity and wind are expressed in the pelvis frame for the local solver.
            Vector3 back = invRefRot * backW;
            Vector3 sideDir = invRefRot * sideW;
            Vector3 upLocal = invRefRot * Vector3.up;
            Vector3 downLocal = invRefRot * Vector3.down;
            Vector3 upToLocal = w2l.MultiplyVector(Vector3.up);
            // Back wind only while the torso is upright. Bent over / on all fours gravity alone lets the hair hang
            // straight down; otherwise the backward wind would press it into the belly or legs.
            float upright = 0f;
            int iTorso = iChest;
            if (iTorso >= 0 && iTorso < bones.Length)
            {
                Vector3 up = bones[iTorso].rotation * Vector3.up;
                upright = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.80f, up.y));
            }
            else upright = 1f;
            float floorBase = driver.LowestSegmentY() - 0.05f;
            if (float.IsNaN(floorBase) || float.IsInfinity(floorBase)) floorBase = 0f;
            float floorLimit = floorBase + GroundMargin;
            int sub = Mathf.Clamp(Mathf.CeilToInt(frameDt / SubstepSeconds), 1, MaxSubsteps);
            float h = frameDt / sub;
            float h2 = h * h;
            float dragFactor = Mathf.Exp(-AirDrag * h);
            float tailDragFactor = Mathf.Exp(-TailAirDrag * h);
            float t = simTime;
            for (int sk = 0; sk < sub; sk++)
            {
                t += h;
                // 1) Verlet integration (gravity + wind + drag; inertia comes for free from the moving pinned roots).
                for (int k = 0; k < dynamicOrder.Length; k++)
                {
                    int i = dynamicOrder[k];
                    if (isTail[i])
                    {
                        // Tail: heavy fluffy secondary motion. Gentle lateral wag + backward trail wind; less wind when bent.
                        Vector3 tvel = (curPos[i] - prevPos[i]) * tailDragFactor;
                        float tvm = tvel.magnitude; float tmaxStep = TailMaxSpeed * h; if (tvm > tmaxStep) tvel *= tmaxStep / tvm;
                        int tr = rootId[i]; float tmd = rootMaxDepth[tr] > 0 ? (float)depth[i] / (float)rootMaxDepth[tr] : 0f;
                        float tGust = 0.95f + 0.05f * Mathf.Sin(t * 1.1f + tmd * 0.6f);
                        float wag = Mathf.Sin(t * 2.0f - tmd * 0.9f) + 0.25f * Mathf.Sin(t * 3.3f + 0.8f - tmd * 1.4f);
                        float tailLift = 0.15f * Mathf.Sin(t * 1.6f - tmd * 0.8f);
                        Vector3 tAcc = downLocal * (-Gravity) + back * (TailWindBack * tGust * upright) + sideDir * (TailWagSide * wag * (0.6f + 0.4f * upright)) + upLocal * tailLift;
                        Vector3 told = curPos[i];
                        prevPos[i] = told;
                        curPos[i] = told + tvel + tAcc * h2;
                        continue;
                    }
                    Vector3 vel = (curPos[i] - prevPos[i]) * dragFactor;
                    float vm = vel.magnitude; float maxStep = MaxSpeed * h; if (vm > maxStep) vel *= maxStep / vm;
                    int r = rootId[i]; float ph = r * 0.731f + restPos[r].x * 1.7f + restPos[r].z * 1.3f;
                    int dpt = depth[i]; float md = rootMaxDepth[r] > 0 ? (float)dpt / (float)rootMaxDepth[r] : 0f;
                    float gust = 0.95f + 0.04f * Mathf.Sin(t * 0.9f + ph * 0.7f) + 0.012f * Mathf.Sin(t * 2.3f + ph * 1.9f + dpt * 0.4f);
                    float side = 0.07f * Mathf.Sin(t * 1.35f + ph * 1.3f + dpt * 0.45f) + 0.025f * Mathf.Sin(t * 2.8f + ph * 0.6f + dpt * 0.7f);
                    float lift = 0.10f * Mathf.Sin(t * 1.8f + ph + dpt);
                    // Front/side locks get less wind so they do not get pressed into the face; back hair gets the full push.
                    float rootWind = restPos[r].z > 0.03f ? 0.45f : 1f;
                    float windScale = upright * rootWind * (0.8f + 0.2f * md);
                    Vector3 acc = downLocal * (-Gravity) + (back * (WindBack * gust) + sideDir * (WindSide * side) + upLocal * lift) * windScale;
                    Vector3 old = curPos[i];
                    prevPos[i] = old;
                    curPos[i] = old + vel + acc * h2;
                }
                // 2) Distance constraints + analytic capsule / floor contacts, relaxed for a few iterations.
                for (int it = 0; it < (int)SolverIterations; it++)
                {
                    for (int k = 0; k < dynamicOrder.Length; k++)
                    {
                        int i = dynamicOrder[k]; int p = parentIndex[i];
                        Vector3 anchor = (p >= 0 && p < bones.Length && isDynamic[p]) ? curPos[p] : pinnedPos[p];
                        Vector3 dd = curPos[i] - anchor; float ln = dd.magnitude; float L = restLen[i];
                        if (ln > 1e-6f) curPos[i] = anchor + dd * (L / ln);
                        else
                        {
                            int r = rootId[i]; Vector3 fallback = restLen[i] > 1e-6f ? restOff[i] / restLen[i] : Vector3.down;
                            curPos[i] = anchor + pinnedRot[r] * fallback * L;
                        }
                    }
                    for (int k = 0; k < dynamicOrder.Length; k++)
                    {
                        int i = dynamicOrder[k]; int p = parentIndex[i];
                        bool pd = p >= 0 && p < bones.Length && isDynamic[p];
                        Vector3 anchor = pd ? curPos[p] : pinnedPos[p];
                        Vector3 Pi = curPos[i];
                        if (collisionsEnabled)
                        {
                            for (int c = 0; c < capsules.Length; c++)
                            {
                                Vector3 nrm; float depth;
                                if (PushOut(Pi, capsules[c], out nrm, out depth)) Pi += nrm * (depth + 0.006f);
                            }
                            // The anchor does not change during this joint's segment sweep; evaluate its 14 capsule masks once.
                            for (int c = 0; c < capsules.Length; c++) anchorInside[c] = InsideCapsule(anchor, capsules[c]);
                            for (int f = 0; f < 3; f++)
                            {
                                float frac = f == 0 ? 0.35f : (f == 1 ? 0.65f : 0.88f);
                                Vector3 S = anchor + (Pi - anchor) * frac;
                                for (int c = 0; c < capsules.Length; c++)
                                {
                                    if (anchorInside[c]) continue;
                                    Vector3 nrm; float depth;
                                    if (PushOut(S, capsules[c], out nrm, out depth)) Pi += nrm * ((depth + 0.006f) / frac);
                                }
                            }
                        }
                        // Ground stays a world-space horizontal plane. Evaluate world Y from the affine row, then lift
                        // directly along the pelvis-local direction of world +Y (equiv. to w2l * (world+up*delta), no scale assumptions).
                        float worldY = l2w.m10 * Pi.x + l2w.m11 * Pi.y + l2w.m12 * Pi.z + l2w.m13;
                        float limitY = floorLimit + (isTail[i] ? TailGroundOffset : 0f);
                        if (worldY < limitY) Pi += upToLocal * (limitY - worldY);
                        if (float.IsNaN(Pi.x) || float.IsNaN(Pi.y) || float.IsNaN(Pi.z) || float.IsInfinity(Pi.x) || float.IsInfinity(Pi.y) || float.IsInfinity(Pi.z))
                        {
                            int r = rootId[i]; Vector3 fallback = restLen[i] > 1e-6f ? restOff[i] / restLen[i] : Vector3.down;
                            Pi = anchor + pinnedRot[r] * fallback * restLen[i];
                        }
                        curPos[i] = Pi;
                    }
                }
            }
            simTime = t;
            // 3) Convert solved joint positions into bone orientations. Bones in the prefab are flat siblings with identity
            // rest rotation, so each bone's rotation maps its rest outgoing vector directly to the solved current vector.
            for (int k = 0; k < pinnedOrder.Length; k++) { int i = pinnedOrder[k]; simRot[i] = refRot * pinnedRot[i]; }
            for (int k = 0; k < dynamicOrder.Length; k++)
            {
                int i = dynamicOrder[k]; int c = primaryChild[i];
                Vector3 restv, curv;
                if (c >= 0 && isHair[c])
                {
                    restv = restPos[c] - restPos[i];
                    curv = (isDynamic[c] ? curPos[c] : pinnedPos[c]) - curPos[i];
                }
                else
                {
                    int pv = parentIndex[i];
                    restv = restPos[i] - restPos[pv];
                    curv = curPos[i] - (isDynamic[pv] ? curPos[pv] : pinnedPos[pv]);
                }
                int pp = parentIndex[i];
                Quaternion parentR;
                if (pp >= 0 && isHair[pp]) parentR = isDynamic[pp] ? simRot[pp] : refRot * pinnedRot[pp];
                else parentR = headRot;
                // restv / curv are pelvis-local vectors; reference and current vectors are compared in world space so
                // the resulting bone orientation includes the player's current body orientation (refRot), while the
                // parent's twist about the hair axis is preserved.
                Vector3 refWorld = parentR * restv;
                Vector3 curvWorld = l2w.MultiplyVector(curv);
                Quaternion rel = SafeFromTo(refWorld, curvWorld);
                simRot[i] = rel * parentR;
            }
            // 4) Commit to transforms: main driver overwrites them again next frame before Simulate. Hat bones untouched.
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k]; Transform b = bones[i]; if (b == null) continue;
                Vector3 lp = isDynamic[i] ? curPos[i] : pinnedPos[i];
                b.position = l2w.MultiplyPoint3x4(lp);
                b.rotation = simRot[i];
                b.localScale = Vector3.one;
            }
            lastSimHeadPos = w2l.MultiplyPoint3x4(bones[headIndex].position);
            if (!loggedFirstFrame)
            {
                loggedFirstFrame = true;
                Vector3 tip = curPos[dynamicOrder.Length > 0 ? dynamicOrder[dynamicOrder.Length - 1] : hairOrder[0]];
                Vector3 tipWorld = l2w.MultiplyPoint3x4(tip);
                Debug.Log(string.Format("[HFFHairPatch] Kipfel hair+tail solver v7.5-perf first frame: ref=pelvis(downhill) floorBase={0:F3} floorLimit={1:F3} upright={2:F2} sub={3} h={4:F4} dyn={5} tipWorld={6} tipLocal={7}", floorBase, floorLimit, upright, sub, h, dynamicOrder.Length, tipWorld.ToString("F3"), tip.ToString("F3")));
                Debug.Log("[HFFHairPatch] Kipfel tail dynamics v7.5-perf active: dynamicJoints=4 (shippo3..6), pinnedRoot=shippo1..2, tailWind=" + TailWindBack + " tailWag=" + TailWagSide + " tailDrag=" + TailAirDrag + " maxSpeed=" + TailMaxSpeed + " groundOffset=" + TailGroundOffset);
            }
        }
    }

    public static class RuntimeHelpers
    {
        public static RagdollModel EnsureRagdoll(GameObject go)
        {
            if (go == null) return null;
            RagdollModel existing = go.GetComponent<RagdollModel>();
            if (existing != null) return existing;
            if (go.name.StartsWith("HFFChar_", StringComparison.Ordinal))
            {
                RagdollModel full = go.AddComponent<RagdollModel>();
                full.ragdollPart = WorkshopItemType.ModelFull;
                full.rigType = RagdollModel.Rigging.BoneMap;
                full.replacesCharacter = false;
                full.clipInCustomize = false;
                full.allowHead = false;
                full.allowUpperBody = false;
                full.allowLowerBody = false;
                full.AllowPaint = false;
                full.baseTexture = null;
                full.maskTexture = null;
                full.mask1 = false;
                full.mask2 = false;
                full.mask3 = false;
                full.color1 = Color.black;
                full.color2 = Color.black;
                full.color3 = Color.black;
                Debug.Log("[HFFHairPatch] Attached RagdollModel to full-body " + go.name + " (part=" + full.ragdollPart + ", custom driver pending)");
                return full;
            }
            if (!go.name.StartsWith("HFFHair_", StringComparison.Ordinal)) return null;
            RagdollModel model = go.AddComponent<RagdollModel>();
            model.ragdollPart = WorkshopItemType.ModelHead;
            model.rigType = RagdollModel.Rigging.AutoRig;
            model.replacesCharacter = false;
            model.clipInCustomize = false;
            model.allowHead = true;
            model.allowUpperBody = true;
            model.allowLowerBody = true;
            model.AllowPaint = false;
            model.baseTexture = null;
            model.maskTexture = null;
            model.mask1 = false;
            model.mask2 = false;
            model.mask3 = false;
            model.color1 = Color.black;
            model.color2 = Color.black;
            model.color3 = Color.black;
            Transform anchor = go.transform.Find("HairHeadAnchor");
            if (anchor != null) model.partHead = anchor;
            Transform volT = go.transform.Find("HairWeightOverride");
            if (volT == null) volT = go.transform.Find("HairHeadAnchor/HairWeightOverride");
            if (volT != null)
            {
                SkinOverrideVolume vol = volT.GetComponent<SkinOverrideVolume>();
                if (vol == null) vol = volT.gameObject.AddComponent<SkinOverrideVolume>();
                vol.isBox = true;
                vol.weight = 1f;
                vol.boxScale = new Vector3(4f, 6f, 4f);
                vol.innerRadius = 0.49f;
                vol.outerRadius = 0.5f;
                vol.sphereModeWeight = 1f;
                vol.colour = new Color(1f, 0f, 0f, 0.5f);
            }
            Debug.Log("[HFFHairPatch] Attached RagdollModel + HairWeightOverride to " + go.name + " (part=" + model.ragdollPart + ", anchor=" + (anchor != null) + ", volume=" + (volT != null) + ")");
            return model;
        }

        // Replacement for RagdollModel.BindToRagdoll inside RagdollCustomization.BindToSkin.
        // Normal / hair models keep the native path; HFFChar_ full-body models get our 244-bone driver.
        // The game's BindToSkin calls assetBundle.Unload(false) immediately after Instantiate.
        // Textures referenced by the prefab are still streamed asynchronously at that moment;
        // unloading the bundle archive first makes those texture loads fail (pink/missing body textures).
        // Keep the bundle resident for the lifetime of the process instead (a few MB per model).
        public static void KeepBundle(object bundle, bool unloadObjects)
        {
            Debug.Log("[HFFHairPatch] Keeping AssetBundle alive for async textures (requested unloadObjects=" + unloadObjects + ")");
        }

        private static readonly Dictionary<string, AssetBundle> BundleCache = new Dictionary<string, AssetBundle>();

        // KeepBundle keeps async-streamed textures alive, so a second BindToSkin call (e.g. opening
        // the customization scene) must reuse the SAME loaded AssetBundle instead of trying to load
        // the same archive again (Unity refuses duplicate loads and returns null -> game crash).
        public static AssetBundle LoadBundleCached(WorkshopItemMetadata meta)
        {
            if (meta == null) return null;
            string key = meta.folder ?? string.Empty;
            AssetBundle cached;
            if (BundleCache.TryGetValue(key, out cached) && cached != null)
            {
                Debug.Log("[HFFHairPatch] Reusing cached AssetBundle for " + key);
                return cached;
            }
            AssetBundle loaded = WorkshopRepository.LoadBundle(meta);
            if (loaded != null)
            {
                BundleCache[key] = loaded;
                Debug.Log("[HFFHairPatch] Cached AssetBundle for " + key);
            }
            return loaded;
        }

        public static void BindRagdollModel(RagdollModel model, Ragdoll ragdoll)
        {
            if (model == null) return;
            if (!model.gameObject.name.StartsWith("HFFChar_", StringComparison.Ordinal))
            {
                model.BindToRagdoll(ragdoll);
                return;
            }
            Transform tr = model.transform;
            tr.SetParent(ragdoll.transform, false);
            tr.localPosition = Vector3.zero;
            tr.localRotation = Quaternion.identity;
            // v8.2: Kipfel is a little smaller than HFF's native models; enlarge the whole visual rig by 10% about the ground origin. Driver math stays in unscaled local space.
            bool isKipfel = model.gameObject.name.StartsWith("HFFChar_Kipfel", StringComparison.Ordinal);
            bool isJinmei = model.gameObject.name.StartsWith("HFFChar_Jinmei", StringComparison.Ordinal);
            if (isJinmei) tr.localScale = new Vector3(1.35f, 1.35f, 1.35f);
            else tr.localScale = isKipfel ? new Vector3(1.1f, 1.1f, 1.1f) : Vector3.one;
            if (isKipfel) Debug.Log("[HFFHairPatch] Kipfel visual rig scale set to " + tr.localScale.x.ToString("F2") + " (v8.2, whole model +10% about ground origin)");
            if (isJinmei) Debug.Log("[HFFHairPatch] Jinmei visual rig scale set to " + tr.localScale.x.ToString("F2") + " (Q版 about ground origin)");
            Transform bodyT = tr.Find("RamuneBody");
            if (bodyT == null) bodyT = tr.Find("KipfelBody");
            if (bodyT == null) bodyT = tr.Find("JinmeiBody");
            SkinnedMeshRenderer smr = bodyT != null ? bodyT.GetComponent<SkinnedMeshRenderer>() : null;
            if (smr == null) smr = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr == null || smr.bones == null || smr.bones.Length == 0) throw new Exception("HFFChar_: RamuneBody SkinnedMeshRenderer/bones missing");
            RamuneDriver driver = model.gameObject.GetComponent<RamuneDriver>();
            if (driver == null) driver = model.gameObject.AddComponent<RamuneDriver>();
            driver.Initialize(ragdoll, smr);
            // v6: hair is an independent skinned part (KipfelHair) on the same skeleton. It gets
            // data-driven gravity/back-wind/inertia bending after the main driver each frame. The
            // separate KipfelHat part is never touched by the hair driver, so the hat stays rigid with the head.
            Transform hairT = tr.Find("KipfelHair");
            if (hairT != null)
            {
                SkinnedMeshRenderer hairSmr = hairT.GetComponent<SkinnedMeshRenderer>();
                if (hairSmr != null)
                {
                    KipfelHairDriver hairDrv = model.gameObject.GetComponent<KipfelHairDriver>();
                    if (hairDrv == null) hairDrv = model.gameObject.AddComponent<KipfelHairDriver>();
                    hairDrv.Initialize(driver, hairSmr);
                    driver.SetHairDriver(hairDrv);
                }
            }
            // Facial driver is model-specific: Kipfel uses 10 mood shapes; Jinmei Q uses its own
            // 8 native shapes (Blink / BlinkLeft / BlinkRight / Mouth A I U E O).
            if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
            {
                if (isJinmei)
                {
                    JinmeiFaceDriver jf = model.gameObject.GetComponent<JinmeiFaceDriver>();
                    if (jf == null) jf = model.gameObject.AddComponent<JinmeiFaceDriver>();
                    jf.Initialize(smr, ragdoll);
                }
                else
                {
                    KipfelFaceDriver faceDrv = model.gameObject.GetComponent<KipfelFaceDriver>();
                    if (faceDrv == null) faceDrv = model.gameObject.AddComponent<KipfelFaceDriver>();
                    faceDrv.Initialize(smr, ragdoll);
                }
            }
            FieldInfo renderersField = typeof(RagdollModel).GetField("texturedRenderers", BindingFlags.Instance | BindingFlags.NonPublic);
            if (renderersField == null) throw new Exception("RagdollModel.texturedRenderers field not found");
            renderersField.SetValue(model, model.GetComponentsInChildren<Renderer>(true));
            RagdollTexture tex = model.gameObject.AddComponent<RagdollTexture>();
            tex.BindToModel(model);
            model.texture = tex;
            Debug.Log("[HFFHairPatch] Full-body driver attached to " + model.gameObject.name + ": bones=" + smr.bones.Length + " segments=16 smr=" + smr.name + " rootParent=" + tr.parent.name);
        }
    }

    // v8.2: facial expression layer. Blink + 9 expressions are baked into KipfelBody as blendshapes
    // ('Blink','Smile','Happy','Surprised','Angry','Sad','Wry','Star','Dizzy','Playful', weight 0..100).
    // v8.4/v8.5: Local player (NetPlayer.isLocalPlayer) holds Alt and rolls the mouse wheel to cycle the
    // 10 expressions (wheel up = previous, wheel down = next, wraps around). The wheel is a visual
    // overlay only: no OS cursor unlock, no mouse-position aiming, no MenuSystem input override.
    // Remote players keep natural blink. No B-key cycling.
    public sealed class KipfelFaceDriver : MonoBehaviour
    {
        private static readonly string[] ExpressionShapeNames = { null, "Smile", "Happy", "Surprised", "Angry", "Sad", "Wry", "Star", "Dizzy", "Playful" };
        private static readonly string[] ExpressionDisplayNames = { "默认", "微笑", "开心", "惊讶", "生气", "难过", "委屈", "星星眼", "晕", "俏皮吐舌" };
        private static readonly bool[] ExpressionAllowBlink = { true, true, false, true, true, true, false, true, true, false };
        private const int ExpressionCount = 10;
        private SkinnedMeshRenderer body;
        private int blinkIndex = -1;
        private int[] expressionShapeIndices = new int[ExpressionCount];
        private bool isLocalPlayer = false;
        private int currentExpression = 0;
        private System.Random rng;
        private int state = 0; // 0 idle, 1 closing, 2 closed hold, 3 opening
        private float stateTimer = 0f;
        private float idleDelay = 1.5f;
        private float closeDur = 0.075f;
        private float holdDur = 0.03f;
        private float openDur = 0.13f;
        private float weight = 0f;
        private float applied = -1f;
        private bool pendingDouble = false;
        private bool doubleAfter = false;
        private bool secondOfDouble = false;
        private int blinkCount = 0;
        private int lastLoggedCount = 0;

        // ---- v8.2 radial expression wheel ----
        private bool wheelOpen = false;
        private float wheelScrollAccum = 0f;
        private int wheelHover = 0;
        private Vector2 wheelCenter = Vector2.zero;
        private float wheelRadius = 240f;
        private Texture2D wheelTexture;
        private Texture2D pointerTexture;
        private int wheelTextureHover = -1;
        private int wheelTextureSize = 0;
        private CursorLockMode savedLockState = CursorLockMode.None;
        private bool savedCursorVisible = true;
        // v8.3b: MenuSystem.OnGUI -> BindCursor(force=true) re-locks the OS cursor every frame during gameplay.
        // While the wheel is open, temporarily make MenuSystem take its menu-input branch so the mouse can move.
        private bool wheelMenuTouched = false;
        private bool wheelPrevUseMenuInput = false;
        private bool wheelPrevControllerLastInput = false;
        private Font uiFont;
        private GUIStyle labelStyle;
        private GUIStyle labelShadowStyle;
        private GUIStyle labelHighlightStyle;
        private GUIStyle centerStyle;
        private GUIStyle centerShadowStyle;
        private GUIStyle hintStyle;
        private GUIStyle hintShadowStyle;
        private int styleRadiusKey = -1;

        private float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        public void Initialize(SkinnedMeshRenderer renderer, Ragdoll ragdoll)
        {
            if (wheelOpen) EndWheelVisuals();
            body = renderer;
            blinkIndex = -1;
            for (int k = 0; k < ExpressionCount; k++) expressionShapeIndices[k] = -1;
            isLocalPlayer = false;
            currentExpression = 0;
            state = 0; stateTimer = 0f; weight = 0f; applied = -1f; blinkCount = 0; lastLoggedCount = 0;
            pendingDouble = false; doubleAfter = false; secondOfDouble = false;
            try
            {
                Multiplayer.NetPlayer np = ragdoll != null ? ragdoll.GetComponentInParent<Multiplayer.NetPlayer>() : null;
                if (np != null) isLocalPlayer = np.isLocalPlayer;
            }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Kipfel face system: player lookup failed: " + ex.Message); }
            if (body == null || body.sharedMesh == null)
            {
                Debug.LogWarning("[HFFHairPatch] Kipfel face system: body renderer/mesh missing");
                return;
            }
            Mesh mesh = body.sharedMesh;
            int shapeCount = mesh.blendShapeCount;
            string shapeList = "";
            for (int i = 0; i < shapeCount; i++)
            {
                string sn = mesh.GetBlendShapeName(i);
                shapeList += (i == 0 ? "" : ",") + sn;
                if (sn == "Blink") blinkIndex = i;
                for (int k = 1; k < ExpressionCount; k++)
                {
                    if (ExpressionShapeNames[k] == sn) expressionShapeIndices[k] = i;
                }
            }
            rng = new System.Random(unchecked(Environment.TickCount * 397 ^ body.GetInstanceID() * 17));
            idleDelay = Range(0.8f, 2.2f);
            if (blinkIndex < 0)
            {
                Debug.LogWarning("[HFFHairPatch] Kipfel face system: Blink shape not found on " + body.name + " shapes=" + shapeCount + " [" + shapeList + "]");
                return;
            }
            body.SetBlendShapeWeight(blinkIndex, 0f);
            applied = 0f;
            int ready = 0;
            for (int k = 1; k < ExpressionCount; k++)
            {
                if (expressionShapeIndices[k] >= 0) body.SetBlendShapeWeight(expressionShapeIndices[k], 0f);
                if (expressionShapeIndices[k] >= 0) ready++; else Debug.LogWarning("[HFFHairPatch] Kipfel face system: missing expression shape " + ExpressionShapeNames[k]);
            }
            Debug.Log("[HFFHairPatch] Kipfel face system v8.5-local initialized: renderer=" + body.name + " shapes=" + shapeCount + " [" + shapeList + "] blinkIndex=" + blinkIndex + " expressions=" + ready + "/" + (ExpressionCount - 1) + " localInput=" + isLocalPlayer + " input=hold-Alt + mouse-wheel cycle (up=previous/down=next/wrap) release=close cursorUntouched=True blinkInterval=2.2-5.8s doubleChance=0.14");
        }

        private bool ExpressionAllowsBlink()
        {
            if (currentExpression <= 0 || currentExpression >= ExpressionCount) return true;
            return ExpressionAllowBlink[currentExpression];
        }

        private void ResetBlink()
        {
            state = 0; stateTimer = 0f; weight = 0f; pendingDouble = false; doubleAfter = false; secondOfDouble = false;
            if (blinkIndex >= 0 && applied != 0f && body != null) body.SetBlendShapeWeight(blinkIndex, 0f);
            applied = 0f;
        }

        private void ApplyExpressionWeights()
        {
            for (int k = 1; k < ExpressionCount; k++)
            {
                int si = expressionShapeIndices[k];
                if (si >= 0) body.SetBlendShapeWeight(si, k == currentExpression ? 100f : 0f);
            }
        }

        // HFFMomo ExprSync: read the selected mode, or apply a mode received from another installed client.
        public int GetExpressionMode() { return currentExpression; }

        public void ApplyRemoteExpression(int target)
        {
            if (body == null || blinkIndex < 0) return;
            if (target < 0 || target >= ExpressionCount) return;
            if (target == currentExpression) return;
            currentExpression = target;
            ResetBlink();
            ApplyExpressionWeights();
            idleDelay = Range(0.8f, 2.2f);
            Debug.Log("[HFFHairPatch] Kipfel expression -> #" + currentExpression + " " + ExpressionDisplayNames[currentExpression] + " (network remote) renderer=" + body.name + " allowBlink=" + ExpressionAllowsBlink());
        }

        // ---------- radial wheel: open / hover / close ----------
        private void EnterWheelCursorMode()
        {
            try
            {
                MenuSystem ms = MenuSystem.instance;
                if (ms == null) return;
                FieldInfo fUse = typeof(MenuSystem).GetField("useMenuInput", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo fCtrl = typeof(MenuSystem).GetField("controllerLastInput", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fUse != null)
                {
                    wheelPrevUseMenuInput = (bool)fUse.GetValue(ms);
                    wheelMenuTouched = true;
                    fUse.SetValue(ms, true);
                }
                if (fCtrl != null)
                {
                    wheelPrevControllerLastInput = (bool)fCtrl.GetValue(ms);
                    fCtrl.SetValue(ms, false);
                }
                if (ms.mouseBlocker != null) ms.mouseBlocker.SetActive(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Debug.Log("[HFFHairPatch] Kipfel wheel cursor mode v8.3b: MenuSystem menu-input engaged (prev=" + wheelPrevUseMenuInput + ") mouseBlocker=false");
            }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Kipfel wheel cursor mode failed: " + ex.Message); }
        }

        private void ExitWheelCursorMode()
        {
            if (!wheelMenuTouched) return;
            wheelMenuTouched = false;
            try
            {
                MenuSystem ms = MenuSystem.instance;
                if (ms == null) return;
                FieldInfo fUse = typeof(MenuSystem).GetField("useMenuInput", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo fCtrl = typeof(MenuSystem).GetField("controllerLastInput", BindingFlags.Instance | BindingFlags.NonPublic);
                if (fUse != null)
                {
                    if (!wheelPrevUseMenuInput && ms.state != MenuSystemState.Inactive) return; // game opened a real menu meanwhile: do not override it
                    fUse.SetValue(ms, wheelPrevUseMenuInput);
                }
                if (fCtrl != null) fCtrl.SetValue(ms, wheelPrevControllerLastInput);
                Debug.Log("[HFFHairPatch] Kipfel wheel cursor mode v8.3b: restored MenuSystem.useMenuInput=" + wheelPrevUseMenuInput);
            }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Kipfel wheel cursor restore failed: " + ex.Message); }
        }

        private void OpenWheel()
        {
            if (wheelOpen) return;
            if (MenuSystem.instance != null && MenuSystem.instance.state != MenuSystemState.Inactive) return; // do not hijack menus or customization UI
            wheelRadius = Mathf.Min((float)Screen.width, (float)Screen.height) * 0.235f;
            if (wheelRadius < 80f) wheelRadius = 80f;
            wheelCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            wheelHover = currentExpression;
            wheelScrollAccum = 0f;
            wheelOpen = true;
            uiFont = null; styleRadiusKey = -1;
            BuildWheelStyles();
            Debug.Log("[HFFHairPatch] Kipfel expression wheel opened (hold Alt + scroll): center=" + wheelCenter + " radius=" + wheelRadius.ToString("F0") + " current=#" + currentExpression + " " + ExpressionDisplayNames[currentExpression] + " cursorUntouched=True");
        }

        private void EndWheelVisuals()
        {
            wheelOpen = false;
            wheelScrollAccum = 0f;
            if (wheelTexture != null)
            {
                UnityEngine.Object.Destroy(wheelTexture);
                wheelTexture = null;
            }
            if (pointerTexture != null)
            {
                UnityEngine.Object.Destroy(pointerTexture);
                pointerTexture = null;
            }
            wheelTextureHover = -1;
            wheelTextureSize = 0;
        }

        private void ApplyWheelExpression(int target, string source)
        {
            if (target == currentExpression) return;
            currentExpression = target;
            ResetBlink();
            ApplyExpressionWeights();
            idleDelay = Range(0.8f, 2.2f);
            Debug.Log("[HFFHairPatch] Kipfel expression -> #" + currentExpression + " " + ExpressionDisplayNames[currentExpression] + " (" + source + ") renderer=" + (body != null ? body.name : "?") + " allowBlink=" + ExpressionAllowsBlink());
        }

        private void CloseWheel(bool apply)
        {
            if (!wheelOpen) return;
            int selected = wheelHover;
            EndWheelVisuals();
            Debug.Log("[HFFHairPatch] Kipfel expression wheel closed: current=#" + currentExpression + " " + ExpressionDisplayNames[currentExpression] + " selected=#" + selected + " noScroll=" + (selected == currentExpression));
        }

        private void UpdateWheelInput()
        {
            bool held = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!wheelOpen)
            {
                if (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt)) OpenWheel();
                return;
            }
            if (!held) { CloseWheel(true); return; }
            if (MenuSystem.instance != null && MenuSystem.instance.state != MenuSystemState.Inactive) { CloseWheel(false); return; }
            // v8.5: hold Alt + mouse wheel cycles expressions (Ctrl conflicts with gameplay). The OS cursor is never unlocked,
            // captured or repositioned; there is no mouse-position aiming or dead zone.
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) < 0.0001f) return;
            wheelScrollAccum += scroll;
            int step = 0;
            while (wheelScrollAccum >= 1f) { wheelScrollAccum -= 1f; step -= 1; }   // wheel up: previous expression
            while (wheelScrollAccum <= -1f) { wheelScrollAccum += 1f; step += 1; }  // wheel down: next expression
            if (step == 0) return;
            int target = ((wheelHover + step) % ExpressionCount + ExpressionCount) % ExpressionCount;
            wheelHover = target;
            Debug.Log("[HFFHairPatch] Kipfel expression wheel scroll: step=" + step + " -> #" + target + " " + ExpressionDisplayNames[target] + " (hold Alt + wheel)");
            ApplyWheelExpression(target, "Alt+wheel");
        }

        // Map the cursor to one of 10 36-degree wedges, clockwise from the top (index 0 = 默认).
        // Inside the centre dead zone the current expression stays highlighted (release there = cancel).
        private int ComputeWheelHover(Vector2 mp)
        {
            Vector2 d = mp - wheelCenter;
            float dead = wheelRadius * 0.16f;
            if (d.sqrMagnitude < dead * dead) return currentExpression;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            float cw = Mathf.Repeat(90f - angle, 360f);
            float sectorWidth = 360f / ExpressionCount;
            return Mathf.FloorToInt((cw + sectorWidth * 0.5f) / sectorWidth) % ExpressionCount;
        }

        // ---------- radial wheel: IMGUI drawing ----------
        private void BuildWheelStyles()
        {
            int key = Mathf.RoundToInt(wheelRadius);
            if (styleRadiusKey == key && labelStyle != null) return;
            int baseSize = Mathf.Max(12, Mathf.RoundToInt(wheelRadius * 0.082f));
            int smallSize = Mathf.Max(11, Mathf.RoundToInt(wheelRadius * 0.060f));
            int titleSize = Mathf.Max(15, Mathf.RoundToInt(wheelRadius * 0.072f));
            uiFont = null;
            try { uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" }, baseSize); }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Kipfel wheel: dynamic OS font unavailable, using default GUI font: " + ex.Message); }
            labelStyle = new GUIStyle();
            if (uiFont != null) labelStyle.font = uiFont;
            labelStyle.fontSize = baseSize;
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.wordWrap = false;
            labelStyle.clipping = TextClipping.Overflow;
            labelStyle.normal.textColor = new Color(0.98f, 0.96f, 1f, 1f);
            labelShadowStyle = new GUIStyle(labelStyle);
            labelShadowStyle.normal.textColor = new Color(0.06f, 0.03f, 0.09f, 0.90f);
            labelHighlightStyle = new GUIStyle(labelStyle);
            labelHighlightStyle.fontStyle = FontStyle.Bold;
            labelHighlightStyle.normal.textColor = new Color(0.16f, 0.05f, 0.19f, 1f);
            centerStyle = new GUIStyle(labelStyle);
            centerStyle.fontSize = titleSize;
            centerStyle.fontStyle = FontStyle.Bold;
            centerStyle.normal.textColor = new Color(1f, 0.86f, 0.94f, 1f);
            centerShadowStyle = new GUIStyle(centerStyle);
            centerShadowStyle.normal.textColor = new Color(0.05f, 0.02f, 0.08f, 0.90f);
            hintStyle = new GUIStyle(labelStyle);
            hintStyle.fontSize = smallSize;
            hintStyle.normal.textColor = new Color(1f, 0.92f, 0.97f, 0.96f);
            hintShadowStyle = new GUIStyle(hintStyle);
            hintShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            styleRadiusKey = key;
        }

        private void EnsureWheelTexture()
        {
            int res = 512;
            if (wheelTexture != null && wheelTextureSize == res && wheelTextureHover == wheelHover) return;
            if (wheelTexture == null)
            {
                wheelTexture = new Texture2D(res, res, TextureFormat.RGBA32, false);
                wheelTexture.name = "HFFKipfelExpressionWheel";
                wheelTexture.wrapMode = TextureWrapMode.Clamp;
                wheelTexture.filterMode = FilterMode.Bilinear;
                wheelTexture.hideFlags = HideFlags.HideAndDontSave;
                wheelTextureSize = res;
            }
            Color32[] px = new Color32[res * res];
            Color32 border = new Color32(24, 15, 35, 252);
            Color32 centerCol = new Color32(22, 15, 33, 244);
            Color32 baseA = new Color32(48, 34, 67, 238);
            Color32 baseB = new Color32(61, 44, 83, 238);
            Color32 baseHover = new Color32(86, 60, 116, 242);
            Color32 highlight = new Color32(255, 118, 188, 250);
            Color32 highlightEdge = new Color32(255, 190, 224, 252);
            float half = res * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float u = (x + 0.5f) / half - 1f;
                    float v = (y + 0.5f) / half - 1f;
                    float rr = Mathf.Sqrt(u * u + v * v);
                    if (rr > 1.003f) { px[y * res + x] = new Color32(0, 0, 0, 0); continue; }
                    Color32 c;
                    if (rr > 0.948f)
                    {
                        c = border;
                    }
                    else if (rr < 0.290f)
                    {
                        c = centerCol;
                    }
                    else if (rr < 0.312f)
                    {
                        c = border;
                    }
                    else
                    {
                        float angle = Mathf.Atan2(v, u) * Mathf.Rad2Deg;
                        float sectorWidth = 360f / ExpressionCount;
                        // v8.3: align the painted wedge with ComputeWheelHover/hover labels.
                        // Hover treats index 0 as the TOP sector (angles 72..108 deg); the old
                        // texture started index 0 at 90 deg, shifting every wedge/label by half a sector.
                        float cw = Mathf.Repeat(90f - angle + sectorWidth * 0.5f, 360f);
                        int sec = Mathf.FloorToInt(cw / sectorWidth) % ExpressionCount;
                        float frac = cw - Mathf.Floor(cw / sectorWidth) * sectorWidth;
                        float edgeDist = Mathf.Min(frac, sectorWidth - frac);
                        if (edgeDist < 0.60f) c = border;
                        else if (sec == wheelHover)
                        {
                            c = (edgeDist < 2.4f || rr > 0.925f) ? highlightEdge : highlight;
                        }
                        else
                        {
                            c = (sec % 2 == 0) ? baseA : baseB;
                            if (rr > 0.922f) c = baseHover;
                        }
                    }
                    if (rr > 0.992f)
                    {
                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((1.003f - rr) / 0.011f * 255f), 0, 255);
                        c.a = (byte)(c.a * a / 255);
                    }
                    px[y * res + x] = c;
                }
            }
            wheelTexture.SetPixels32(px);
            wheelTexture.Apply(false, false);
            wheelTextureHover = wheelHover;
        }

        // v8.3: software cursor reticle. Some game states keep the OS cursor hidden even after
        // Cursor.visible=true, so draw a high-contrast reticle at Input.mousePosition on top of
        // the IMGUI wheel. The real cursor state is still restored when the wheel closes.
        private void EnsurePointerTexture()
        {
            if (pointerTexture != null) return;
            int res = 64;
            pointerTexture = new Texture2D(res, res, TextureFormat.RGBA32, false);
            pointerTexture.name = "HFFKipfelWheelPointer";
            pointerTexture.wrapMode = TextureWrapMode.Clamp;
            pointerTexture.filterMode = FilterMode.Bilinear;
            pointerTexture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[res * res];
            float half = res * 0.5f;
            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32 c = new Color32(0, 0, 0, 0);
                    if (r <= 30f && r > 25f) c = new Color32(18, 8, 26, 235);
                    else if (r <= 25f && r > 18f) c = new Color32(255, 255, 255, 255);
                    else if (r <= 18f && r > 14f) c = new Color32(255, 92, 174, 255);
                    else if (r <= 14f && r > 5f) c = new Color32(24, 12, 34, 190);
                    else if (r <= 5f) c = new Color32(255, 255, 255, 255);
                    px[y * res + x] = c;
                }
            }
            pointerTexture.SetPixels32(px);
            pointerTexture.Apply(false, false);
        }

        private void DrawWheelText(float cx, float cy, float R, string text, GUIStyle style, GUIStyle shadow)
        {
            float w = R * 0.52f; float h = R * 0.15f;
            if (shadow != null) GUI.Label(new Rect(cx - w * 0.5f + 1.5f, cy - h * 0.5f + 1.8f, w, h), text, shadow);
            GUI.Label(new Rect(cx - w * 0.5f, cy - h * 0.5f, w, h), text, style);
        }

        private void OnGUI()
        {
            if (!wheelOpen) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            BuildWheelStyles();
            EnsureWheelTexture();
            float R = wheelRadius;
            float cx = wheelCenter.x;
            float cy = Screen.height - wheelCenter.y;
            // Soft full-screen dim + wheel disc.
            Color oldGuiColor = GUI.color;
            GUI.color = new Color(0.02f, 0.01f, 0.04f, 0.28f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cx - R, cy - R, R * 2f, R * 2f), wheelTexture, ScaleMode.StretchToFill, true);
            // Wedge labels.
            float labelRadius = R * 0.66f;
            float labelW = R * 0.40f;
            float labelH = R * 0.13f;
            for (int i = 0; i < ExpressionCount; i++)
            {
                float ang = (90f - i * (360f / ExpressionCount)) * Mathf.Deg2Rad;
                float lx = cx + Mathf.Cos(ang) * labelRadius;
                float ly = cy - Mathf.Sin(ang) * labelRadius;
                Rect lr = new Rect(lx - labelW * 0.5f, ly - labelH * 0.5f, labelW, labelH);
                if (i == wheelHover)
                {
                    GUI.Label(lr, ExpressionDisplayNames[i], labelHighlightStyle);
                }
                else
                {
                    GUI.Label(new Rect(lr.x + 1.6f, lr.y + 1.8f, lr.width, lr.height), ExpressionDisplayNames[i], labelShadowStyle);
                    GUI.Label(lr, ExpressionDisplayNames[i], labelStyle);
                }
            }
            // Center: hovered expression name + release hint.
            int show = wheelHover;
            if (show < 0 || show >= ExpressionCount) show = currentExpression;
            float cw = R * 0.50f;
            float ch = R * 0.13f;
            Rect nameRect = new Rect(cx - cw * 0.5f, cy - R * 0.135f, cw, ch);
            GUI.Label(new Rect(nameRect.x + 1.5f, nameRect.y + 1.8f, cw, ch), ExpressionDisplayNames[show], centerShadowStyle);
            GUI.Label(nameRect, ExpressionDisplayNames[show], centerStyle);
            Rect hintRect = new Rect(cx - cw * 0.5f, cy + R * 0.025f, cw, R * 0.095f);
                GUI.Label(new Rect(hintRect.x + 1.2f, hintRect.y + 1.5f, cw, hintRect.height), "松开 Alt 关闭", hintShadowStyle);
                GUI.Label(hintRect, "松开 Alt 关闭", hintStyle);
            // Top title + bottom help line.
            float tw = R * 2.5f;
            float th = R * 0.16f;
            float tx = cx - tw * 0.5f;
            float ty = cy - R - R * 0.23f;
            if (ty < 6f) ty = 6f;
            Rect titleRect = new Rect(tx, ty, tw, th);
            GUI.Label(new Rect(tx + 1.8f, ty + 2f, tw, th), "Kipfel 表情轮盘", centerShadowStyle);
            GUI.Label(titleRect, "Kipfel 表情轮盘", centerStyle);
            float hy = cy + R + R * 0.085f;
            if (hy + th > Screen.height - 4f) hy = Screen.height - th - 4f;
            Rect helpRect = new Rect(tx, hy, tw, th);
                GUI.Label(new Rect(tx + 1.5f, hy + 1.8f, tw, th), "滚轮切换表情（上=上一个 / 下=下一个）· 松开 Alt 关闭", hintShadowStyle);
                GUI.Label(helpRect, "滚轮切换表情（上=上一个 / 下=下一个）· 松开 Alt 关闭", hintStyle);
            GUI.color = oldGuiColor;
        }

        private void OnDisable()
        {
            if (wheelOpen) EndWheelVisuals();
        }

        private void OnDestroy()
        {
            if (wheelOpen) EndWheelVisuals();
            else if (wheelTexture != null)
            {
                UnityEngine.Object.Destroy(wheelTexture);
                wheelTexture = null;
            }
            if (pointerTexture != null)
            {
                UnityEngine.Object.Destroy(pointerTexture);
                pointerTexture = null;
            }
        }

        private void LateUpdate()
        {
            if (body == null || blinkIndex < 0) return;
            if (isLocalPlayer) UpdateWheelInput();
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;
            if (!ExpressionAllowsBlink())
            {
                if (applied != 0f || weight != 0f || state != 0) ResetBlink();
                return;
            }
            stateTimer += dt;
            if (state == 0)
            {
                weight = 0f;
                if (stateTimer >= idleDelay)
                {
                    stateTimer = 0f; state = 1; blinkCount++;
                    closeDur = Range(0.065f, 0.090f); holdDur = Range(0.025f, 0.050f); openDur = Range(0.110f, 0.160f);
                    if (pendingDouble) { secondOfDouble = true; pendingDouble = false; }
                    else { secondOfDouble = false; doubleAfter = Range(0f, 1f) < 0.14f; }
                }
            }
            if (state == 1)
            {
                float t = Mathf.Clamp01(stateTimer / closeDur);
                weight = t * t * (3f - 2f * t);
                if (t >= 1f) { state = 2; stateTimer = 0f; weight = 1f; }
            }
            else if (state == 2)
            {
                weight = 1f;
                if (stateTimer >= holdDur) { state = 3; stateTimer = 0f; }
            }
            else if (state == 3)
            {
                float t = Mathf.Clamp01(stateTimer / openDur);
                weight = 1f - t * t * (3f - 2f * t);
                if (t >= 1f)
                {
                    weight = 0f; state = 0; stateTimer = 0f;
                    if (secondOfDouble) { secondOfDouble = false; idleDelay = Range(2.4f, 6.0f); }
                    else if (doubleAfter) { doubleAfter = false; pendingDouble = true; idleDelay = Range(0.085f, 0.130f); }
                    else idleDelay = Range(2.2f, 5.8f);
                }
            }
            float target = weight * 100f;
            if (Mathf.Abs(target - applied) > 0.01f)
            {
                applied = target;
                body.SetBlendShapeWeight(blinkIndex, target);
                if (state == 2 && blinkCount > lastLoggedCount)
                {
                    lastLoggedCount = blinkCount;
                    if (blinkCount <= 3) Debug.Log("[HFFHairPatch] Kipfel blink #" + blinkCount + " closed (shape " + blinkIndex + " weight=" + target.ToString("F1") + ") renderer=" + body.name);
                }
            }
        }
    }
    // Jinmei Q face system (independent from Kipfel): native shapes only
    // Blink / BlinkLeft / BlinkRight / MouthA,I,U,E,O. Natural random full blink plus an
    // Alt+mouse-wheel local gesture wheel. No cursor capture, no shared state with Kipfel.
    public sealed class JinmeiFaceDriver : MonoBehaviour
    {
        private const int ModeCount = 9;
        private static readonly string[] ModeNames = { "默认", "闭眼", "左眨眼", "右眨眼", "口型A", "口型I", "口型U", "口型E", "口型O" };
        private static readonly string[] MouthShapeNames = { "MouthA", "MouthI", "MouthU", "MouthE", "MouthO" };
        private SkinnedMeshRenderer body;
        private int blinkIndex = -1, blinkLeftIndex = -1, blinkRightIndex = -1;
        private readonly int[] mouthIndices = new int[5];
        private bool isLocalPlayer = false;
        private int mode = 0;
        private System.Random rng;
        private int state = 0;
        private float stateTimer = 0f, idleDelay = 1.5f, closeDur = 0.075f, holdDur = 0.03f, openDur = 0.13f;
        private float autoWeight = 0f, appliedAuto = -1f;
        private bool pendingDouble = false, doubleAfter = false, secondOfDouble = false;
        private int blinkCount = 0, lastLoggedCount = 0;

        private bool wheelOpen = false;
        private float wheelScrollAccum = 0f;
        private int wheelHover = 0;
        private Vector2 wheelCenter = Vector2.zero;
        private float wheelRadius = 240f;
        private Texture2D wheelTexture;
        private Texture2D pillTexture;
        private Font uiFont;
        private GUIStyle labelStyle;
        private GUIStyle labelShadowStyle;
        private GUIStyle labelHighlightStyle;
        private GUIStyle centerStyle;
        private GUIStyle centerShadowStyle;
        private GUIStyle hintStyle;
        private GUIStyle hintShadowStyle;
        private GUIStyle titleStyle;
        private int styleRadiusKey = -1;

        private float Range(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        public void Initialize(SkinnedMeshRenderer renderer, Ragdoll ragdoll)
        {
            if (wheelOpen) EndWheelVisuals();
            body = renderer;
            blinkIndex = blinkLeftIndex = blinkRightIndex = -1;
            for (int i = 0; i < mouthIndices.Length; i++) mouthIndices[i] = -1;
            isLocalPlayer = false; mode = 0; state = 0; stateTimer = 0f; autoWeight = 0f; appliedAuto = -1f;
            blinkCount = 0; lastLoggedCount = 0; pendingDouble = false; doubleAfter = false; secondOfDouble = false;
            try
            {
                Multiplayer.NetPlayer np = ragdoll != null ? ragdoll.GetComponentInParent<Multiplayer.NetPlayer>() : null;
                if (np != null) isLocalPlayer = np.isLocalPlayer;
            }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Jinmei face system: player lookup failed: " + ex.Message); }
            if (body == null || body.sharedMesh == null)
            {
                Debug.LogWarning("[HFFHairPatch] Jinmei face system: body renderer/mesh missing");
                return;
            }
            Mesh mesh = body.sharedMesh;
            int shapeCount = mesh.blendShapeCount;
            string shapeList = "";
            for (int i = 0; i < shapeCount; i++)
            {
                string sn = mesh.GetBlendShapeName(i);
                shapeList += (i == 0 ? "" : ",") + sn;
                if (sn == "Blink") blinkIndex = i;
                else if (sn == "BlinkLeft") blinkLeftIndex = i;
                else if (sn == "BlinkRight") blinkRightIndex = i;
                else
                {
                    for (int k = 0; k < MouthShapeNames.Length; k++) if (MouthShapeNames[k] == sn) mouthIndices[k] = i;
                }
            }
            rng = new System.Random(unchecked(Environment.TickCount * 397 ^ body.GetInstanceID() * 17));
            idleDelay = Range(0.8f, 2.2f);
            int mouths = 0; for (int k = 0; k < mouthIndices.Length; k++) if (mouthIndices[k] >= 0) mouths++;
            int ready = mouths + (blinkIndex >= 0 ? 1 : 0) + (blinkLeftIndex >= 0 ? 1 : 0) + (blinkRightIndex >= 0 ? 1 : 0);
            if (blinkIndex < 0)
            {
                Debug.LogWarning("[HFFHairPatch] Jinmei face system: Blink shape not found on " + body.name + " shapes=" + shapeCount + " [" + shapeList + "]");
                return;
            }
            appliedAuto = 0f; autoWeight = 0f;
            ApplyWeights();
            Debug.Log("[HFFHairPatch] Jinmei face system v1.0-local initialized: renderer=" + body.name + " shapes=" + shapeCount + " [" + shapeList + "] blink=" + blinkIndex + "/" + blinkLeftIndex + "/" + blinkRightIndex + " mouths=" + mouths + "/5 total=" + ready + "/8 localInput=" + isLocalPlayer + " input=hold-Alt + mouse-wheel cycle modes=" + ModeCount + " release=close cursorUntouched=True blinkInterval=2.2-5.8s doubleChance=0.14");
        }

        private bool ModeAllowsAutoBlink() { return mode == 0 || mode >= 4; }

        private void SetWeight(int idx, float w) { if (body != null && idx >= 0) body.SetBlendShapeWeight(idx, w); }

        private void ApplyWeights()
        {
            float autoTarget = ModeAllowsAutoBlink() ? autoWeight * 100f : 0f;
            SetWeight(blinkIndex, mode == 1 ? 100f : autoTarget);
            SetWeight(blinkLeftIndex, mode == 2 ? 100f : 0f);
            SetWeight(blinkRightIndex, mode == 3 ? 100f : 0f);
            for (int k = 0; k < mouthIndices.Length; k++) SetWeight(mouthIndices[k], mode == 4 + k ? 100f : 0f);
        }

        private void ResetBlink()
        {
            state = 0; stateTimer = 0f; autoWeight = 0f; pendingDouble = false; doubleAfter = false; secondOfDouble = false;
            appliedAuto = 0f;
            ApplyWeights();
        }

        // ---------- gesture wheel: open / cycle / close ----------
        private void OpenWheel()
        {
            if (wheelOpen) return;
            if (MenuSystem.instance != null && MenuSystem.instance.state != MenuSystemState.Inactive) return;
            wheelRadius = Mathf.Min((float)Screen.width, (float)Screen.height) * 0.235f;
            if (wheelRadius < 80f) wheelRadius = 80f;
            wheelCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            wheelHover = mode;
            wheelScrollAccum = 0f;
            wheelOpen = true;
            uiFont = null; styleRadiusKey = -1;
            BuildWheelStyles();
            Debug.Log("[HFFHairPatch] Jinmei gesture wheel opened (hold Alt + scroll): center=" + wheelCenter + " radius=" + wheelRadius.ToString("F0") + " current=#" + mode + " " + ModeNames[mode] + " cursorUntouched=True");
        }

        private void EndWheelVisuals()
        {
            wheelOpen = false;
            wheelScrollAccum = 0f;
            if (wheelTexture != null) { UnityEngine.Object.Destroy(wheelTexture); wheelTexture = null; }
            if (pillTexture != null) { UnityEngine.Object.Destroy(pillTexture); pillTexture = null; }
            styleRadiusKey = -1;
        }

        private void ApplyMode(int target, string source)
        {
            if (target < 0 || target >= ModeCount) return;
            bool changed = target != mode;
            mode = target;
            ResetBlink();
            ApplyWeights();
            if (changed) Debug.Log("[HFFHairPatch] Jinmei gesture -> #" + mode + " " + ModeNames[mode] + " (" + source + ") renderer=" + (body != null ? body.name : "?") + " allowAutoBlink=" + ModeAllowsAutoBlink());
        }

        // HFFMomo ExprSync: read the selected mode, or apply a mode received from another installed client.
        public int GetExpressionMode() { return mode; }

        public void ApplyRemoteExpression(int target)
        {
            if (body == null || blinkIndex < 0) return;
            if (target < 0 || target >= ModeCount) return;
            bool changed = target != mode;
            mode = target;
            ResetBlink();
            ApplyWeights();
            if (changed) Debug.Log("[HFFHairPatch] Jinmei gesture -> #" + mode + " " + ModeNames[mode] + " (network remote) renderer=" + (body != null ? body.name : "?") + " allowAutoBlink=" + ModeAllowsAutoBlink());
        }

        private void CloseWheel()
        {
            if (!wheelOpen) return;
            EndWheelVisuals();
            Debug.Log("[HFFHairPatch] Jinmei gesture wheel closed: current=#" + mode + " " + ModeNames[mode]);
        }

        private void UpdateWheelInput()
        {
            bool held = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!wheelOpen)
            {
                if (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt)) OpenWheel();
                return;
            }
            if (!held) { CloseWheel(); return; }
            if (MenuSystem.instance != null && MenuSystem.instance.state != MenuSystemState.Inactive) { CloseWheel(); return; }
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) < 0.0001f) return;
            wheelScrollAccum += scroll;
            int step = 0;
            while (wheelScrollAccum >= 1f) { wheelScrollAccum -= 1f; step -= 1; }
            while (wheelScrollAccum <= -1f) { wheelScrollAccum += 1f; step += 1; }
            if (step == 0) return;
            int target = ((wheelHover + step) % ModeCount + ModeCount) % ModeCount;
            wheelHover = target;
            Debug.Log("[HFFHairPatch] Jinmei gesture wheel scroll: step=" + step + " -> #" + target + " " + ModeNames[target] + " (hold Alt + wheel)");
            ApplyMode(target, "Alt+wheel");
        }

        // ---------- radial wheel: IMGUI drawing (clean disc + selected pill, no sector-label alignment dependency) ----------
        private void BuildWheelStyles()
        {
            int key = Mathf.RoundToInt(wheelRadius);
            if (styleRadiusKey == key && labelStyle != null) return;
            int baseSize = Mathf.Max(12, Mathf.RoundToInt(wheelRadius * 0.082f));
            int smallSize = Mathf.Max(11, Mathf.RoundToInt(wheelRadius * 0.060f));
            int titleSize = Mathf.Max(15, Mathf.RoundToInt(wheelRadius * 0.072f));
            uiFont = null;
            try { uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Arial Unicode MS", "Arial" }, baseSize); }
            catch (Exception ex) { Debug.LogWarning("[HFFHairPatch] Jinmei wheel: dynamic OS font unavailable, using default GUI font: " + ex.Message); }
            labelStyle = new GUIStyle();
            if (uiFont != null) labelStyle.font = uiFont;
            labelStyle.fontSize = baseSize;
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.wordWrap = false;
            labelStyle.clipping = TextClipping.Overflow;
            labelStyle.normal.textColor = new Color(0.98f, 0.96f, 1f, 1f);
            labelShadowStyle = new GUIStyle(labelStyle);
            labelShadowStyle.normal.textColor = new Color(0.06f, 0.04f, 0.12f, 0.92f);
            labelHighlightStyle = new GUIStyle(labelStyle);
            labelHighlightStyle.fontStyle = FontStyle.Bold;
            labelHighlightStyle.normal.textColor = new Color(0.16f, 0.07f, 0.26f, 1f);
            centerStyle = new GUIStyle(labelStyle);
            centerStyle.fontSize = titleSize;
            centerStyle.fontStyle = FontStyle.Bold;
            centerStyle.normal.textColor = new Color(1f, 0.88f, 0.66f, 1f);
            centerShadowStyle = new GUIStyle(centerStyle);
            centerShadowStyle.normal.textColor = new Color(0.05f, 0.03f, 0.10f, 0.9f);
            titleStyle = new GUIStyle(centerStyle);
            titleStyle.normal.textColor = new Color(0.95f, 0.90f, 1f, 1f);
            hintStyle = new GUIStyle(labelStyle);
            hintStyle.fontSize = smallSize;
            hintStyle.normal.textColor = new Color(1f, 0.93f, 0.82f, 0.96f);
            hintShadowStyle = new GUIStyle(hintStyle);
            hintShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            styleRadiusKey = key;
        }

        private void EnsureWheelTexture()
        {
            int res = 512;
            if (wheelTexture == null)
            {
                wheelTexture = new Texture2D(res, res, TextureFormat.RGBA32, false);
                wheelTexture.name = "HFFJinmeiGestureWheel";
                wheelTexture.wrapMode = TextureWrapMode.Clamp;
                wheelTexture.filterMode = FilterMode.Bilinear;
                wheelTexture.hideFlags = HideFlags.HideAndDontSave;
                Color32[] px = new Color32[res * res];
                Color32 border = new Color32(26, 17, 48, 252);
                Color32 centerCol = new Color32(28, 19, 52, 246);
                Color32 gold = new Color32(238, 197, 130, 252);
                Color32 outerCol = new Color32(66, 47, 108, 242);
                Color32 innerCol = new Color32(38, 27, 70, 242);
                float half = res * 0.5f;
                for (int y = 0; y < res; y++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        float u = (x + 0.5f) / half - 1f;
                        float v = (y + 0.5f) / half - 1f;
                        float rr = Mathf.Sqrt(u * u + v * v);
                        if (rr > 1.003f) { px[y * res + x] = new Color32(0, 0, 0, 0); continue; }
                        Color32 c;
                        if (rr > 0.948f) c = border;
                        else if (rr < 0.290f) c = centerCol;
                        else if (rr < 0.312f) c = gold;
                        else
                        {
                            float t = Mathf.InverseLerp(0.312f, 0.948f, rr);
                            float a = Mathf.Lerp(innerCol.r, outerCol.r, t), b = Mathf.Lerp(innerCol.g, outerCol.g, t), d = Mathf.Lerp(innerCol.b, outerCol.b, t);
                            float al = Mathf.Lerp(innerCol.a, outerCol.a, t);
                            c = new Color32((byte)Mathf.RoundToInt(a), (byte)Mathf.RoundToInt(b), (byte)Mathf.RoundToInt(d), (byte)Mathf.RoundToInt(al));
                            // subtle radial rings give the plate depth without any angular overlay
                            float ring = Mathf.Abs(Mathf.Repeat(rr * 10f, 1f) - 0.5f);
                            if (ring > 0.475f && rr > 0.33f && rr < 0.93f)
                            {
                                c.r = (byte)Mathf.Min(255, c.r + 6); c.g = (byte)Mathf.Min(255, c.g + 5); c.b = (byte)Mathf.Min(255, c.b + 10);
                            }
                        }
                        if (rr > 0.992f)
                        {
                            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((1.003f - rr) / 0.011f * 255f), 0, 255);
                            c.a = (byte)(c.a * a / 255);
                        }
                        px[y * res + x] = c;
                    }
                }
                wheelTexture.SetPixels32(px);
                wheelTexture.Apply(false, false);
            }
            if (pillTexture == null)
            {
                int pw = 128, ph = 64;
                pillTexture = new Texture2D(pw, ph, TextureFormat.RGBA32, false);
                pillTexture.name = "HFFJinmeiWheelPill";
                pillTexture.wrapMode = TextureWrapMode.Clamp;
                pillTexture.filterMode = FilterMode.Bilinear;
                pillTexture.hideFlags = HideFlags.HideAndDontSave;
                Color32[] ppx = new Color32[pw * ph];
                for (int y = 0; y < ph; y++)
                {
                    for (int x = 0; x < pw; x++)
                    {
                        float nx = ((x + 0.5f) / pw - 0.5f) * 2f;
                        float ny = ((y + 0.5f) / ph - 0.5f) * 2f;
                        float d = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.98f - d) / 0.14f));
                        ppx[y * pw + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                pillTexture.SetPixels32(ppx);
                pillTexture.Apply(false, false);
            }
        }

        private void OnGUI()
        {
            if (!wheelOpen) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            BuildWheelStyles();
            EnsureWheelTexture();
            float R = wheelRadius;
            float cx = wheelCenter.x;
            float cy = Screen.height - wheelCenter.y;
            Color oldGuiColor = GUI.color;
            GUI.color = new Color(0.02f, 0.01f, 0.04f, 0.28f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cx - R, cy - R, R * 2f, R * 2f), wheelTexture, ScaleMode.StretchToFill, true);
            float labelRadius = R * 0.64f;
            float labelW = R * 0.36f;
            float labelH = R * 0.13f;
            // selected soft pill behind the hovered label
            {
                float ha = (90f - wheelHover * (360f / ModeCount)) * Mathf.Deg2Rad;
                float hx = cx + Mathf.Cos(ha) * labelRadius;
                float hy = cy - Mathf.Sin(ha) * labelRadius;
                GUI.color = new Color(1f, 0.72f, 0.40f, 0.96f);
                GUI.DrawTexture(new Rect(hx - R * 0.235f, hy - R * 0.096f, R * 0.47f, R * 0.192f), pillTexture, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
            for (int i = 0; i < ModeCount; i++)
            {
                float ang = (90f - i * (360f / ModeCount)) * Mathf.Deg2Rad;
                float lx = cx + Mathf.Cos(ang) * labelRadius;
                float ly = cy - Mathf.Sin(ang) * labelRadius;
                Rect lr = new Rect(lx - labelW * 0.5f, ly - labelH * 0.5f, labelW, labelH);
                if (i == wheelHover) GUI.Label(lr, ModeNames[i], labelHighlightStyle);
                else
                {
                    GUI.Label(new Rect(lr.x + 1.6f, lr.y + 1.8f, lr.width, lr.height), ModeNames[i], labelShadowStyle);
                    GUI.Label(lr, ModeNames[i], labelStyle);
                }
            }
            float cw = R * 0.50f;
            float ch = R * 0.13f;
            Rect nameRect = new Rect(cx - cw * 0.5f, cy - R * 0.135f, cw, ch);
            GUI.Label(new Rect(nameRect.x + 1.5f, nameRect.y + 1.8f, cw, ch), ModeNames[mode], centerShadowStyle);
            GUI.Label(nameRect, ModeNames[mode], centerStyle);
            Rect hintRect = new Rect(cx - cw * 0.5f, cy + R * 0.025f, cw, R * 0.095f);
            GUI.Label(new Rect(hintRect.x + 1.2f, hintRect.y + 1.5f, cw, hintRect.height), "松开 Alt 关闭", hintShadowStyle);
            GUI.Label(hintRect, "松开 Alt 关闭", hintStyle);
            float tw = R * 2.6f;
            float th = R * 0.16f;
            float tx = cx - tw * 0.5f;
            float ty = cy - R - R * 0.23f;
            if (ty < 6f) ty = 6f;
            GUI.Label(new Rect(tx + 1.8f, ty + 2f, tw, th), "金妹表情轮盘", centerShadowStyle);
            GUI.Label(new Rect(tx, ty, tw, th), "金妹表情轮盘", titleStyle);
            float hy2 = cy + R + R * 0.085f;
            if (hy2 + th > Screen.height - 4f) hy2 = Screen.height - th - 4f;
            GUI.Label(new Rect(tx + 1.5f, hy2 + 1.8f, tw, th), "Alt+滚轮：眨眼 / 口型（上=上一个，下=下一个）· 松开 Alt 关闭", hintShadowStyle);
            GUI.Label(new Rect(tx, hy2, tw, th), "Alt+滚轮：眨眼 / 口型（上=上一个，下=下一个）· 松开 Alt 关闭", hintStyle);
            GUI.color = oldGuiColor;
        }

        private void OnDisable()
        {
            if (wheelOpen) EndWheelVisuals();
        }

        private void OnDestroy()
        {
            if (wheelOpen) EndWheelVisuals();
            if (wheelTexture != null) { UnityEngine.Object.Destroy(wheelTexture); wheelTexture = null; }
            if (pillTexture != null) { UnityEngine.Object.Destroy(pillTexture); pillTexture = null; }
        }

        private void LateUpdate()
        {
            if (body == null || blinkIndex < 0) return;
            if (isLocalPlayer) UpdateWheelInput();
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;
            if (!ModeAllowsAutoBlink())
            {
                if (state != 0 || autoWeight != 0f || appliedAuto != 0f)
                {
                    state = 0; stateTimer = 0f; autoWeight = 0f; pendingDouble = false; doubleAfter = false; secondOfDouble = false;
                    appliedAuto = 0f; ApplyWeights();
                }
                return;
            }
            stateTimer += dt;
            if (state == 0)
            {
                autoWeight = 0f;
                if (stateTimer >= idleDelay)
                {
                    stateTimer = 0f; state = 1; blinkCount++;
                    closeDur = Range(0.065f, 0.090f); holdDur = Range(0.025f, 0.050f); openDur = Range(0.110f, 0.160f);
                    if (pendingDouble) { secondOfDouble = true; pendingDouble = false; }
                    else { secondOfDouble = false; doubleAfter = Range(0f, 1f) < 0.14f; }
                }
            }
            if (state == 1)
            {
                float t = Mathf.Clamp01(stateTimer / closeDur);
                autoWeight = t * t * (3f - 2f * t);
                if (t >= 1f) { state = 2; stateTimer = 0f; autoWeight = 1f; }
            }
            else if (state == 2)
            {
                autoWeight = 1f;
                if (stateTimer >= holdDur) { state = 3; stateTimer = 0f; }
            }
            else if (state == 3)
            {
                float t = Mathf.Clamp01(stateTimer / openDur);
                autoWeight = 1f - t * t * (3f - 2f * t);
                if (t >= 1f)
                {
                    autoWeight = 0f; state = 0; stateTimer = 0f;
                    if (secondOfDouble) { secondOfDouble = false; idleDelay = Range(2.4f, 6.0f); }
                    else if (doubleAfter) { doubleAfter = false; pendingDouble = true; idleDelay = Range(0.085f, 0.130f); }
                    else idleDelay = Range(2.2f, 5.8f);
                }
            }
            float target = autoWeight * 100f;
            if (Mathf.Abs(target - appliedAuto) > 0.01f)
            {
                appliedAuto = target;
                ApplyWeights();
                if (state == 2 && blinkCount > lastLoggedCount)
                {
                    lastLoggedCount = blinkCount;
                    if (blinkCount <= 3) Debug.Log("[HFFHairPatch] Jinmei blink #" + blinkCount + " closed (Blink shape " + blinkIndex + " weight=" + target.ToString("F1") + ") renderer=" + body.name);
                }
            }
        }
    }

    // Replacement for CustomizationSelectModelMenuItem.Bind: official local-model metadata
    // has no builtin modelPrefab, so the original crashed on modelPrefab.name. Builtin
    // models keep the original SKINS/<prefab> localization; local models show their title.
    public static class UiHelpers
    {
        static FieldInfo Field(string name)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo f = typeof(CustomizationSelectModelMenuItem).GetField(name, flags);
            if (f == null) f = typeof(ListViewItem).GetField(name, flags);
            return f;
        }

        static string BuiltinLabel(string prefabName)
        {
            try
            {
                Type loc = typeof(WorkshopItemMetadata).Assembly.GetType("I2.Loc.LocalizationManager");
                if (loc != null)
                {
                    MethodInfo m = loc.GetMethod("GetTermTranslation", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string), typeof(int) }, null);
                    if (m != null)
                    {
                        string s = m.Invoke(null, new object[] { "SKINS/" + prefabName, -1 }) as string;
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[HFFHairPatch] localization fallback: " + e.Message); }
            return prefabName;
        }

        public static void Bind(CustomizationSelectModelMenuItem item, int index, object data)
        {
            if (item == null) return;
            Field("index").SetValue(item, index);
            Field("data").SetValue(item, data);
            WorkshopItemMetadata meta = data as WorkshopItemMetadata;
            if (meta != null)
            {
                string text;
                if (meta.isModel)
                {
                    RagdollModelMetadata rm = data as RagdollModelMetadata;
                    if (rm != null && rm.modelPrefab != null) text = BuiltinLabel(rm.modelPrefab.name);
                    else if (!string.IsNullOrEmpty(meta.title)) text = meta.title;
                    else if (rm != null && !string.IsNullOrEmpty(rm.model)) text = rm.model;
                    else text = meta.folder ?? string.Empty;
                }
                else text = meta.title ?? string.Empty;
                object label = Field("label").GetValue(item);
                if (label != null)
                {
                    PropertyInfo p = label.GetType().GetProperty("text", BindingFlags.Instance | BindingFlags.Public);
                    if (p != null) p.SetValue(label, text, null);
                }
                object image = Field("image").GetValue(item);
                if (image != null)
                {
                    PropertyInfo p = image.GetType().GetProperty("texture", BindingFlags.Instance | BindingFlags.Public);
                    if (p != null) p.SetValue(image, meta.thumbnailTexture, null);
                }
            }
            FieldInfo bf = Field("boundData");
            if (bf != null)
            {
                object old = bf.GetValue(item);
                if (old != null)
                {
                    MethodInfo m = old.GetType().GetMethod("ReleaseThumbnailReference", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (m != null) m.Invoke(old, null);
                }
                bf.SetValue(item, meta);
            }
        }
    }
}
