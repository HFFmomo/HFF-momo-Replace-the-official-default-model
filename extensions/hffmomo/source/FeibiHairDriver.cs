using System;
using System.Threading;
using UnityEngine;

namespace HFFHairPatch
{
    // Feibi Q: one-piece rear hair sheet. A single 4-joint chain (attach_HouHair_0..3) is treated as
    // ONE stiff ribbon, never split into strands. The Verlet/spring pass runs on a dedicated background
    // CPU thread using only plain data snapshots. Upright it hangs down like the source rest pose; as the
    // chest bends forward the target direction blends from -torsoUp to horizontal-behind + slight upward,
    // so the whole sheet floats behind the back in parallel instead of falling down into the torso.
    public sealed class FeibiHairDriver : MonoBehaviour
    {
        private const int ChainLen = 4;
        private const float SubstepSeconds = 0.020f;
        private const int MaxSubsteps = 2;
        private const float SpringK = 160f;
        private const float DampingC = 15f;
        private const float BendLift = 0.28f;
        private const float SwaySide = 0.030f;
        private RamuneDriver driver;
        private Transform[] bones;
        private int[] parentIndex;
        private Vector3[] restPos;
        private int[] hairOrder;
        private float[] restLen;
        private int headIndex = -1;
        private int chestIndex = -1;
        private int hipsIndex = -1;
        private bool initialized;
        private bool workerStop;
        private Thread workerThread;
        private volatile bool workerErrorLogged;
        // main <-> worker mailbox
        private readonly object mailboxLock = new object();
        private bool inboxHasJob;
        private int inboxEpoch;
        private bool inboxReset;
        private float inboxDt;
        private Vector3 inboxChestUpLocal, inboxBackLocal, inboxUpLocal;
        private float inboxTorsoUpY;
        private Vector3[] inboxPos;
        private bool outboxHasResult;
        private int outboxEpoch;
        private bool outboxResetApplied;
        private bool outboxFirstFrame;
        private string outboxError;
        private Vector3[] outboxPos;
        private Quaternion[] outboxRotLocal;
        private float outFirstBend;
        private Vector3 outFirstDirLocal;
        private int outFirstSub, outFirstThread;
        // main-thread state
        private int epoch;
        private bool needReset = true;
        private bool mainLoggedFirstFrame;
        private long submittedFrames, appliedFrames;
        private Vector3[] snapPos, applyPos;
        private Quaternion[] applyRotLocal;
        // worker-only job copy and simulation state
        private int jobEpoch;
        private bool jobReset;
        private float jobDt;
        private Vector3 jobChestUpLocal, jobBackLocal, jobUpLocal;
        private float jobTorsoUpY;
        private Vector3[] jobPos;
        private bool jobResetApplied, jobEmitFirst;
        private float jobLogBend;
        private Vector3 jobLogDir;
        private int jobLogSub;
        private Vector3[] curPos, prevPos, jobOutPos;
        private Quaternion[] jobOutRotLocal;
        private bool hasState;
        private bool workerLoggedFirstFrame;
        private float simTime;

        private int FindBoneSuffix(string suffix)
        {
            string tail = "_" + suffix;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && bones[i].name != null && bones[i].name.EndsWith(tail, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void Initialize(RamuneDriver drv, SkinnedMeshRenderer hr)
        {
            if (drv == null || hr == null) throw new ArgumentNullException("driver/hairRenderer");
            if (hr.sharedMesh == null) throw new Exception("FeibiHairDriver: hair mesh missing");
            driver = drv; bones = drv.Bones; parentIndex = drv.ParentIndex; restPos = drv.RestPos;
            if (bones == null || restPos == null || parentIndex == null) throw new Exception("FeibiHairDriver: driver arrays missing");
            headIndex = FindBoneSuffix("頭"); chestIndex = FindBoneSuffix("胸");
            if (headIndex < 0 || chestIndex < 0) throw new Exception("FeibiHairDriver: head/chest bone not found: head=" + headIndex + " chest=" + chestIndex);
            hipsIndex = FindBoneSuffix("下半身");
            int n = bones.Length;
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                string nm = bones[i] != null ? bones[i].name : null;
                if (!string.IsNullOrEmpty(nm) && nm.Contains("attach_HouHair_")) count++;
            }
            if (count != ChainLen) throw new Exception("FeibiHairDriver: expected one rear hair chain of " + ChainLen + " joints, got " + count);
            hairOrder = new int[count];
            int c = 0;
            for (int i = 0; i < n; i++)
            {
                string nm = bones[i] != null ? bones[i].name : null;
                if (!string.IsNullOrEmpty(nm) && nm.Contains("attach_HouHair_")) hairOrder[c++] = i;
            }
            restLen = new float[count];
            for (int k = 0; k < count; k++)
            {
                int i = hairOrder[k]; int p = parentIndex[i];
                if (k == 0) { if (p < 0) throw new Exception("FeibiHairDriver: hair root has no head parent"); restLen[k] = 0f; }
                else { if (p != hairOrder[k - 1]) throw new Exception("FeibiHairDriver: rear hair must be a single unbranched chain at " + k); restLen[k] = (restPos[i] - restPos[p]).magnitude; }
            }
            inboxPos = new Vector3[count]; snapPos = new Vector3[count]; applyPos = new Vector3[count]; applyRotLocal = new Quaternion[count];
            jobPos = new Vector3[count]; jobOutPos = new Vector3[count]; jobOutRotLocal = new Quaternion[count]; curPos = new Vector3[count]; prevPos = new Vector3[count];
            outboxPos = new Vector3[count];
            outboxRotLocal = new Quaternion[count];
            epoch = 0; needReset = true; mainLoggedFirstFrame = false; workerErrorLogged = false; submittedFrames = 0; appliedFrames = 0;
            inboxHasJob = false; outboxHasResult = false; outboxError = null; outboxEpoch = -1; hasState = false; workerLoggedFirstFrame = false; simTime = 0f;
            if (workerThread != null) ShutdownWorker();
            workerStop = false; initialized = true;
            workerThread = new Thread(WorkerLoop);
            workerThread.IsBackground = true;
            workerThread.Priority = System.Threading.ThreadPriority.BelowNormal;
            workerThread.Name = "HFFMomo-FeibiHairSolver";
            workerThread.Start();
            Debug.Log("[HFFHairPatch] Feibi rear hair solver v1-async initialized: one-piece chain joints=" + count + " (attach_HouHair_0 pinned, 1..3 dynamic) restLen=" + restLen[1].ToString("F3") + "/" + restLen[2].ToString("F3") + "/" + restLen[3].ToString("F3") + " headIdx=" + headIndex + " chestIdx=" + chestIndex + " smr=" + hr.name + " springK=" + SpringK + " damping=" + DampingC + " bendLift=" + BendLift + " worker=background-thread");
        }

        private void OnDestroy() { ShutdownWorker(); }

        private void ShutdownWorker()
        {
            initialized = false; workerStop = true;
            lock (mailboxLock) { Monitor.PulseAll(mailboxLock); }
            Thread t = workerThread; workerThread = null;
            if (t != null && t.IsAlive) { try { t.Join(120); } catch { } }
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

        // Pitch/roll invariant horizontal facing of the character. Upright the torso forward axis is
        // horizontal, but in a deep forward bow chest.forward points straight down; normalizing its tiny
        // residual projection (or a rolled head) made the hair stream sideways. Near vertical we take the
        // horizontal part of torso UP instead (it points toward the bow heading for a forward bend).
        private static Vector3 HorizontalFacing(Quaternion torsoRot, Quaternion fallbackRot)
        {
            Vector3 f = torsoRot * Vector3.forward; f.y = 0f;
            Vector3 u = torsoRot * Vector3.up; u.y = 0f;
            float fm = f.sqrMagnitude, um = u.sqrMagnitude;
            if (fm > 0.15f) return f / Mathf.Sqrt(fm);
            if (um > 1e-4f)
            {
                Vector3 uh = u / Mathf.Sqrt(um);
                Vector3 fb = fallbackRot * Vector3.forward; fb.y = 0f;
                if (fb.sqrMagnitude > 1e-4f && Vector3.Dot(fb, uh) < 0f) uh = -uh;
                return uh;
            }
            Vector3 ff = fallbackRot * Vector3.forward; ff.y = 0f;
            if (ff.sqrMagnitude > 1e-6f) return ff.normalized;
            return Vector3.forward;
        }

        // Called by RamuneDriver.LateUpdate immediately after the rigid skeleton pass.
        // Physics pause/resume: ignore old mailbox output and re-seed from the rigid head-local pose.
        public void InvalidateForResume()
        {
            if (!initialized) return;
            epoch++;
            needReset = true;
            lock (mailboxLock) { inboxHasJob = false; outboxHasResult = false; }
        }

        public void Simulate(float dt)
        {
            if (!initialized || workerThread == null) return;
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (bones == null || headIndex < 0 || chestIndex < 0 || bones[headIndex] == null || bones[chestIndex] == null) return;
            float frameDt = Mathf.Clamp(dt, 0.001f, 0.04f);
            Transform head = bones[headIndex];
            Transform chest = bones[chestIndex];
            Matrix4x4 l2w = head.localToWorldMatrix;
            Matrix4x4 w2l = head.worldToLocalMatrix;
            Quaternion refRot = head.rotation;
            Vector3 chestUpW = chest.rotation * Vector3.up;
            // Primary heading: horizontal direction the upper torso physically leans away from the hips.
            // It follows the actual bow (any yaw/roll) without degenerate forward-vector projection.
            Vector3 fwdW = Vector3.zero;
            if (hipsIndex >= 0 && bones[hipsIndex] != null)
            {
                Vector3 leanW = chest.position - bones[hipsIndex].position; leanW.y = 0f;
                if (leanW.sqrMagnitude > 0.0004f) fwdW = leanW.normalized;
            }
            if (fwdW.sqrMagnitude < 0.5f) fwdW = HorizontalFacing(chest.rotation, head.rotation);
            Vector3 chestUpLocal = w2l.MultiplyVector(chestUpW);
            Vector3 backLocal = w2l.MultiplyVector(-fwdW);
            Vector3 upLocal = w2l.MultiplyVector(Vector3.up);
            float torsoUpY = chestUpW.y;
            int hc = hairOrder.Length;
            for (int k = 0; k < hc; k++)
            {
                Transform b = bones[hairOrder[k]];
                if (b != null) snapPos[k] = w2l.MultiplyPoint3x4(b.position); else snapPos[k] = Vector3.zero;
            }
            bool hasResult = false, resultFirst = false;
            string err = null;
            float logBend = 0f; Vector3 logDir = Vector3.zero; int logSub = 0, logThread = 0;
            lock (mailboxLock)
            {
                if (outboxHasResult && outboxEpoch == epoch)
                {
                    Array.Copy(outboxPos, applyPos, applyPos.Length);
                    Array.Copy(outboxRotLocal, applyRotLocal, applyRotLocal.Length);
                    resultFirst = outboxFirstFrame && !mainLoggedFirstFrame;
                    logBend = outFirstBend; logDir = outFirstDirLocal; logSub = outFirstSub; logThread = outFirstThread;
                    outboxHasResult = false; hasResult = true;
                }
                if (outboxError != null && !workerErrorLogged) { err = outboxError; workerErrorLogged = true; outboxError = null; }
                Array.Copy(snapPos, inboxPos, snapPos.Length);
                inboxEpoch = epoch; inboxReset = needReset; inboxDt = frameDt;
                inboxChestUpLocal = chestUpLocal; inboxBackLocal = backLocal; inboxUpLocal = upLocal; inboxTorsoUpY = torsoUpY;
                inboxHasJob = true;
                Monitor.PulseAll(mailboxLock);
            }
            needReset = false;
            if (err != null)
            {
                Debug.LogError("[HFFHairPatch] Feibi hair worker failed: " + err);
                initialized = false; return;
            }
            if (hasResult)
            {
                for (int k = 0; k < hc; k++)
                {
                    Transform b = bones[hairOrder[k]]; if (b == null) continue;
                    b.position = l2w.MultiplyPoint3x4(applyPos[k]);
                    b.rotation = refRot * applyRotLocal[k];
                    b.localScale = Vector3.one;
                }
                appliedFrames++;
                if (resultFirst)
                {
                    mainLoggedFirstFrame = true;
                    Debug.Log(string.Format("[HFFHairPatch] Feibi rear hair solver v1-async first frame: bend={0:F2} dirLocal={1} sub={2} dyn=3 onePiece=True worker=True workerThread={3} mainThread={4}", logBend, logDir.ToString("F3"), logSub, logThread, Thread.CurrentThread.ManagedThreadId));
                }
            }
            submittedFrames++;
            if (submittedFrames == 180)
                Debug.Log(string.Format("[HFFHairPatch] Feibi hair worker stats v1-async: submitted={0} applied={1} inPipeline={2} chain=one-piece(4 joints, 3 dynamic) mainThread={3}", submittedFrames, appliedFrames, submittedFrames - appliedFrames, Thread.CurrentThread.ManagedThreadId));
        }

        private void WorkerLoop()
        {
            try
            {
                while (true)
                {
                    lock (mailboxLock)
                    {
                        while (!workerStop && !inboxHasJob) Monitor.Wait(mailboxLock);
                        if (workerStop) return;
                        jobEpoch = inboxEpoch; jobReset = inboxReset; jobDt = inboxDt;
                        jobChestUpLocal = inboxChestUpLocal; jobBackLocal = inboxBackLocal; jobUpLocal = inboxUpLocal; jobTorsoUpY = inboxTorsoUpY;
                        Array.Copy(inboxPos, jobPos, jobPos.Length);
                        inboxHasJob = false;
                    }
                    SolveJob();
                    lock (mailboxLock)
                    {
                        if (workerStop) return;
                        Array.Copy(jobOutPos, outboxPos, outboxPos.Length);
                        Array.Copy(jobOutRotLocal, outboxRotLocal, outboxRotLocal.Length);
                        outboxEpoch = jobEpoch; outboxResetApplied = jobResetApplied; outboxFirstFrame = jobEmitFirst;
                        outFirstBend = jobLogBend; outFirstDirLocal = jobLogDir; outFirstSub = jobLogSub; outFirstThread = Thread.CurrentThread.ManagedThreadId;
                        outboxHasResult = true;
                        Monitor.PulseAll(mailboxLock);
                    }
                }
            }
            catch (Exception ex)
            {
                lock (mailboxLock) { outboxError = ex.ToString(); Monitor.PulseAll(mailboxLock); }
            }
        }

        // Pure CPU solver: uses only the job snapshot and worker-owned state; no Unity scene API is touched.
        private void SolveJob()
        {
            float frameDt = Mathf.Clamp(jobDt, 0.001f, 0.04f);
            bool didReset = false;
            int nc = hairOrder.Length;
            Vector3 rootPinned = jobPos[0];
            if (jobReset || !hasState || (curPos[0] - rootPinned).sqrMagnitude > 0.25f)
            {
                for (int k = 0; k < nc; k++) { curPos[k] = jobPos[k]; prevPos[k] = jobPos[k]; }
                hasState = true; didReset = true;
            }
            curPos[0] = rootPinned; prevPos[0] = rootPinned;
            // Upright: target is straight down along the torso axis (rest hanging pose).
            // Bent forward: blend to horizontal-behind + a little upward, so the sheet floats behind the back.
            float bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.92f, 0.20f, jobTorsoUpY));
            Vector3 chestUpL = jobChestUpLocal;
            Vector3 hang = chestUpL.sqrMagnitude > 1e-8f ? -chestUpL : new Vector3(0f, -1f, 0f);
            hang = hang.normalized;
            Vector3 backL = jobBackLocal; if (backL.sqrMagnitude > 1e-8f) backL = backL.normalized; else backL = new Vector3(0f, 0f, -1f);
            Vector3 upL = jobUpLocal; if (upL.sqrMagnitude > 1e-8f) upL = upL.normalized; else upL = new Vector3(0f, 1f, 0f);
            float lift = BendLift * (0.35f + 0.65f * bend);
            Vector3 lifted = backL + upL * lift; lifted.Normalize();
            Vector3 dir = Vector3.Slerp(hang, lifted, bend);
            if (dir.sqrMagnitude > 1e-8f) dir.Normalize(); else dir = hang;
            Vector3 sideAxis = Vector3.Cross(upL, dir);
            if (sideAxis.sqrMagnitude > 1e-6f) sideAxis.Normalize(); else sideAxis = Vector3.right;
            float sway = SwaySide * Mathf.Sin(simTime * 1.8f) + 0.012f * Mathf.Sin(simTime * 3.3f + 0.6f);
            Vector3 steer = dir + sideAxis * (sway * (0.45f + 0.55f * bend));
            if (steer.sqrMagnitude > 1e-8f) steer.Normalize(); else steer = dir;
            int sub = Mathf.Clamp(Mathf.CeilToInt(frameDt / SubstepSeconds), 1, MaxSubsteps);
            float h = frameDt / sub;
            float damping = Mathf.Exp(-DampingC * h);
            float kick = SpringK * h * h;
            for (int sk = 0; sk < sub; sk++)
            {
                simTime += h;
                for (int k = 1; k < nc; k++)
                {
                    Vector3 anchor = curPos[k - 1];
                    float L = restLen[k];
                    Vector3 target = anchor + steer * L;
                    Vector3 old = curPos[k];
                    Vector3 vel = (old - prevPos[k]) * damping;
                    Vector3 np = old + vel + (target - old) * kick;
                    Vector3 dv = np - anchor; float dl = dv.magnitude;
                    if (dl > 1e-6f) np = anchor + dv * (L / dl); else np = anchor + steer * L;
                    if (float.IsNaN(np.x) || float.IsNaN(np.y) || float.IsNaN(np.z) || float.IsInfinity(np.x) || float.IsInfinity(np.y) || float.IsInfinity(np.z)) np = anchor + steer * L;
                    prevPos[k] = old;
                    curPos[k] = np;
                }
                curPos[0] = rootPinned;
            }
            // Joint positions -> head-local bone rotations. All segments share one steering direction, so the
            // sheet stays parallel / one piece; no strand-specific branches exist in this rig.
            jobOutPos[0] = rootPinned; jobOutRotLocal[0] = Quaternion.identity;
            for (int k = 1; k < nc; k++)
            {
                Vector3 restv, curv;
                if (k < nc - 1) { restv = jobPos[k + 1] - jobPos[k]; curv = curPos[k + 1] - curPos[k]; }
                else { restv = jobPos[k] - jobPos[k - 1]; curv = curPos[k] - curPos[k - 1]; }
                Quaternion parentR = jobOutRotLocal[k - 1];
                Vector3 refLocal = parentR * restv;
                Quaternion rel = SafeFromTo(refLocal, curv);
                jobOutRotLocal[k] = rel * parentR;
                jobOutPos[k] = curPos[k];
            }
            jobResetApplied = didReset; jobEmitFirst = false;
            if (!workerLoggedFirstFrame)
            {
                workerLoggedFirstFrame = true; jobEmitFirst = true;
                jobLogBend = bend; jobLogDir = steer; jobLogSub = sub;
            }
        }
    }
}
