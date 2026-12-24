using System;
using System.Threading;
using UnityEngine;

namespace HFFHairPatch
{
    // v7.6-async: Kipfel hair/tail solver. The Verlet/collision math runs on a dedicated background CPU thread.
    // Each displayed frame applies the latest solved pose in PELVIS-LOCAL space to the current pelvis transform,
    // so the one-frame solver latency never detaches the hair while the player moves. Far / off-screen Kipfels
    // are skipped completely; the main skeleton pass keeps their hair rigid and they reset to rigid when visible again.
    public sealed class KipfelHairDriver : MonoBehaviour
    {
        private struct Capsule { public Vector3 a; public Vector3 b; public float r; public Vector3 center; public float boundR2; }
        private const int CapsuleCount = 14;
        private const int CapBoneCount = 17;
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
        private int[] hairSlot;
        private int headIndex = -1;
        private int iHips = -1, iChest = -1, iNeck = -1;
        private int[] iSh = new int[2], iEl = new int[2], iWr = new int[2];
        private int[] iLegHip = new int[2], iLegKnee = new int[2], iLegAnkle = new int[2], iLegToe = new int[2];
        private int[] capBoneIndex;
        private bool collisionsEnabled;
        private const float Gravity = -9.8f;
        private const float WindBack = 4.8f;
        private const float WindSide = 0.30f;
        private const float AirDrag = 9.0f;
        private const float MaxSpeed = 2.0f;
        private const float SolverIterations = 4;
        private const float GroundMargin = 0.020f;
        private const float MinDynamicLen = 0.025f;
        private const float TailWindBack = 6.8f;
        private const float TailWagSide = 1.25f;
        private const float TailAirDrag = 6.5f;
        private const float TailMaxSpeed = 2.2f;
        private const float TailGroundOffset = 0.055f;
        private const float SubstepSeconds = 0.020f;
        private const int MaxSubsteps = 2;
        // Culling LOD: inside NearAlwaysDistance always simulate (local player / close remote);
        // beyond FarCullDistance never simulate; in between skip when outside the main camera frustum.
        private const float NearAlwaysDistance = 4.5f;
        private const float FarCullDistance = 18.0f;
        private const int StatsLogAfterSubmitted = 180;

        // ===== Main-thread snapshot / apply buffers =====
        private Vector3[] snapPos, snapCapPos, applyPos;
        private Quaternion[] snapRot, applyRotLocal;
        // ===== Mailbox between main thread and worker (all protected by mailboxLock; lock only held for copies) =====
        private readonly object mailboxLock = new object();
        private Thread workerThread;
        private volatile bool workerStop;
        private bool initialized;
        private bool inboxHasJob;
        private int inboxEpoch; private bool inboxReset; private float inboxDt;
        private Matrix4x4 inboxL2W, inboxW2L;
        private Quaternion inboxRefRot, inboxHeadRot;
        private Vector3 inboxHeadPos;
        private float inboxFloorBase, inboxChestUpY;
        private Vector3[] inboxPos, inboxCapPos;
        private Quaternion[] inboxRot;
        private bool outboxHasResult;
        private int outboxEpoch;
        private bool outboxResetApplied, outboxFirstFrame;
        private string outboxError;
        private Vector3[] outboxPos;
        private Quaternion[] outboxRotLocal;
        private float outFirstFloorBase, outFirstFloorLimit, outFirstUpright, outFirstH;
        private int outFirstSub, outFirstThreadId;
        private Vector3 outFirstTipLocal, outFirstTipWorld;
        // ===== Main-thread culling / diagnostics state =====
        private int epoch;
        private bool needReset = true;
        private bool culled;
        private bool mainLoggedFirstFrame, loggedWorkerStats, workerErrorLogged;
        private Camera cachedCamera;
        private float nextCameraLookupTime;
        private Plane[] frustumPlanes;
        private long submittedFrames, appliedFrames, culledFrames;
        private int culledTransitions;
        // ===== Worker-thread owned jobs and solver state (never touched by main thread) =====
        private int jobEpoch; private bool jobReset; private float jobDt;
        private Matrix4x4 jobL2W, jobW2L;
        private Quaternion jobRefRot, jobHeadRot;
        private Vector3 jobHeadPos;
        private float jobFloorBase, jobChestUpY;
        private Vector3[] jobPos, jobCapPos, jobOutPos;
        private Quaternion[] jobRot, jobOutRotLocal;
        private bool jobResetApplied, jobEmitFirstFrame;
        private float jobLogFloorBase, jobLogFloorLimit, jobLogUpright, jobLogH;
        private int jobLogSub;
        private Vector3 jobLogTipLocal, jobLogTipWorld;
        private Vector3[] curPos, prevPos, pinnedPos;
        private Quaternion[] pinnedRot, simRot;
        private Capsule[] capsules;
        private bool[] anchorInside;
        private bool hasState;
        private Vector3 lastSimHeadPos;
        private Vector3 windForward = Vector3.forward;
        private float simTime;
        private bool workerLoggedFirstFrame;

        private static bool IsHairName(string nm)
        {
            if (string.IsNullOrEmpty(nm)) return false;
            return nm.Contains("側髪") || nm.Contains("前髪") || nm.Contains("後髪") || nm.Contains("アホ毛");
        }

        private static bool IsTailName(string nm)
        {
            return !string.IsNullOrEmpty(nm) && nm.Contains("しっぽ");
        }

        private static bool IsStaticTailBase(string nm)
        {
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
            hairSlot = new int[n]; for (int i = 0; i < n; i++) hairSlot[i] = -1;
            for (int k = 0; k < hairOrder.Length; k++) hairSlot[hairOrder[k]] = k;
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
            int[] dyn = new int[dc]; Array.Copy(dynamicOrder, dyn, dc); dynamicOrder = dyn;
            int[] pin = new int[pc]; Array.Copy(pinnedOrder, pin, pc); pinnedOrder = pin;
            int pinBad = 0, primBad = 0;
            for (int k = 0; k < pinnedOrder.Length; k++) { int i = pinnedOrder[k]; if (parentIndex[i] >= 0 && isDynamic[parentIndex[i]]) pinBad++; }
            for (int k = 0; k < dynamicOrder.Length; k++) { int i = dynamicOrder[k]; int c = primaryChild[i]; if (c >= 0 && !isDynamic[c]) primBad++; }
            curPos = new Vector3[n]; prevPos = new Vector3[n]; pinnedPos = new Vector3[n]; pinnedRot = new Quaternion[n]; simRot = new Quaternion[n];
            for (int i = 0; i < n; i++) { simRot[i] = Quaternion.identity; pinnedRot[i] = Quaternion.identity; }
            iHips = FindBone("下半身"); iChest = FindBone("上半身2"); iNeck = FindBone("首");
            string[] sideNames = new string[] { "左", "右" };
            for (int s = 0; s < 2; s++)
            {
                iSh[s] = FindBone(sideNames[s] + "腕"); iEl[s] = FindBone(sideNames[s] + "ひじ"); iWr[s] = FindBone(sideNames[s] + "手首");
                iLegHip[s] = FindBone(sideNames[s] + "足"); iLegKnee[s] = FindBone(sideNames[s] + "ひざ"); iLegAnkle[s] = FindBone(sideNames[s] + "足首"); iLegToe[s] = FindBone(sideNames[s] + "つま先");
            }
            collisionsEnabled = iHips >= 0 && iChest >= 0 && iNeck >= 0;
            for (int s = 0; s < 2; s++) collisionsEnabled = collisionsEnabled && iSh[s] >= 0 && iEl[s] >= 0 && iWr[s] >= 0 && iLegHip[s] >= 0 && iLegKnee[s] >= 0 && iLegAnkle[s] >= 0 && iLegToe[s] >= 0;
            capBoneIndex = new int[] { iHips, iChest, iNeck, iSh[0], iEl[0], iWr[0], iLegHip[0], iLegKnee[0], iLegAnkle[0], iLegToe[0], iSh[1], iEl[1], iWr[1], iLegHip[1], iLegKnee[1], iLegAnkle[1], iLegToe[1] };
            capsules = new Capsule[CapsuleCount];
            anchorInside = new bool[CapsuleCount];
            hasState = false; workerLoggedFirstFrame = false; simTime = 0f;
            // Allocate every per-frame buffer once; Simulate never allocates managed memory.
            inboxPos = new Vector3[hairCount]; inboxRot = new Quaternion[hairCount]; inboxCapPos = new Vector3[CapBoneCount];
            outboxPos = new Vector3[hairCount]; outboxRotLocal = new Quaternion[hairCount];
            snapPos = new Vector3[hairCount]; snapRot = new Quaternion[hairCount]; snapCapPos = new Vector3[CapBoneCount];
            applyPos = new Vector3[hairCount]; applyRotLocal = new Quaternion[hairCount];
            jobPos = new Vector3[hairCount]; jobRot = new Quaternion[hairCount]; jobCapPos = new Vector3[CapBoneCount];
            jobOutPos = new Vector3[hairCount]; jobOutRotLocal = new Quaternion[hairCount];
            frustumPlanes = new Plane[6];
            epoch = 0; needReset = true; culled = false; mainLoggedFirstFrame = false; loggedWorkerStats = false; workerErrorLogged = false; submittedFrames = 0; appliedFrames = 0; culledFrames = 0; culledTransitions = 0;
            inboxHasJob = false; outboxHasResult = false; outboxError = null; outboxEpoch = -1;
            if (tailCount != 6 || tailDyn != 4) Debug.LogWarning("[HFFHairPatch] Kipfel tail bones not in expected layout: tailBones=" + tailCount + " tailDynamic=" + tailDyn);
            if (workerThread != null) ShutdownWorker();
            workerStop = false; initialized = true;
            workerThread = new Thread(WorkerLoop);
            workerThread.IsBackground = true;
            workerThread.Priority = System.Threading.ThreadPriority.BelowNormal;
            workerThread.Name = "HFFMomo-KipfelHairSolver";
            workerThread.Start();
            Debug.Log("[HFFHairPatch] Kipfel hair+tail solver v7.6-async initialized: locref=pelvis(downhill) hair=" + (hairCount - tailCount) + " tailBones=" + tailCount + " tailDynamic=" + tailDyn + " dynamic=" + dynamicOrder.Length + " pinned=" + pinnedOrder.Length + " roots=" + rootCount + " headIdx=" + headIndex + " smr=" + hr.name + " capsuleBonesOk=" + collisionsEnabled + " badPinParent=" + pinBad + " badPrimary=" + primBad + " wind=" + WindBack + " gravity=" + Gravity + " tailWind=" + TailWindBack + " tailWag=" + TailWagSide + " tailDrag=" + TailAirDrag + " substepSeconds=" + SubstepSeconds + " maxSubsteps=" + MaxSubsteps + " nearCapsuleBroadphase=sphere worker=background-thread nearAlways=" + NearAlwaysDistance + " farCull=" + FarCullDistance + " frustumCull=True");
        }

        private void OnDestroy()
        {
            ShutdownWorker();
        }

        private void ShutdownWorker()
        {
            initialized = false;
            workerStop = true;
            lock (mailboxLock) { Monitor.PulseAll(mailboxLock); }
            Thread t = workerThread; workerThread = null;
            if (t != null && t.IsAlive)
            {
                try { t.Join(120); } catch { }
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

        // ===================== Main-thread side =====================

        private bool ShouldSimulate(Vector3 headWorld)
        {
            float now = Time.unscaledTime;
            if (cachedCamera == null || !cachedCamera.isActiveAndEnabled || now >= nextCameraLookupTime)
            {
                cachedCamera = Camera.main;
                nextCameraLookupTime = now + 0.5f;
            }
            Camera cam = cachedCamera;
            if (cam == null) return true; // preview/customization cameras are not always tagged MainCamera: keep dynamics
            float dsq = (headWorld - cam.transform.position).sqrMagnitude;
            if (dsq > FarCullDistance * FarCullDistance) return false;
            if (dsq > NearAlwaysDistance * NearAlwaysDistance)
            {
                GeometryUtility.CalculateFrustumPlanes(cam, frustumPlanes);
                Bounds b = new Bounds(headWorld, new Vector3(2.4f, 2.6f, 2.4f));
                if (!GeometryUtility.TestPlanesAABB(frustumPlanes, b)) return false;
            }
            return true;
        }

        // Called by RamuneDriver.LateUpdate immediately after the rigid skeleton pass.
        // Main thread only snapshots rigid bones, applies the previous worker result in pelvis-local space and queues the next frame.
        // Physics pause/resume: discard any queued or in-flight result and restart from the rigid snapshot next time.
        // Called on the main thread only; the worker stays asleep on its mailbox while paused.
        public void InvalidateForResume()
        {
            if (!initialized) return;
            epoch++;
            needReset = true;
            culled = false;
            lock (mailboxLock) { inboxHasJob = false; outboxHasResult = false; }
        }

        public void Simulate(float dt)
        {
            if (!initialized || workerThread == null) return;
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (bones == null || headIndex < 0 || bones[headIndex] == null || iHips < 0 || bones[iHips] == null) return;
            float frameDt = Mathf.Clamp(dt, 0.001f, 0.04f);
            Vector3 headWorld = bones[headIndex].position;
            if (!ShouldSimulate(headWorld))
            {
                culledFrames++;
                if (!culled)
                {
                    culled = true; epoch++; needReset = true; culledTransitions++;
                    lock (mailboxLock) { inboxHasJob = false; outboxHasResult = false; }
                }
                return;
            }
            if (culled) { culled = false; needReset = true; epoch++; }
            // 1) Snapshot the RIGID pose that RamuneDriver.Apply just wrote this frame.
            Transform hips = bones[iHips];
            Matrix4x4 l2w = hips.localToWorldMatrix;
            Matrix4x4 w2l = hips.worldToLocalMatrix;
            Quaternion refRot = hips.rotation;
            Quaternion headRot = bones[headIndex].rotation;
            float floorBase = driver.LowestSegmentY() - 0.05f;
            if (float.IsNaN(floorBase) || float.IsInfinity(floorBase)) floorBase = 0f;
            float chestUpY = 1f;
            if (iChest >= 0 && iChest < bones.Length && bones[iChest] != null) { chestUpY = (bones[iChest].rotation * Vector3.up).y; if (float.IsNaN(chestUpY)) chestUpY = 1f; }
            int hc = hairOrder.Length;
            for (int k = 0; k < hc; k++) { Transform b = bones[hairOrder[k]]; if (b != null) { snapPos[k] = b.position; snapRot[k] = b.rotation; } }
            if (collisionsEnabled)
            {
                for (int c = 0; c < CapBoneCount; c++) { Transform bt = bones[capBoneIndex[c]]; snapCapPos[c] = bt != null ? bt.position : Vector3.zero; }
            }
            else for (int c = 0; c < CapBoneCount; c++) snapCapPos[c] = Vector3.zero;

            bool hasResult = false, resultReset = false, resultFirst = false;
            string err = null;
            float logFloorBase = 0f, logFloorLimit = 0f, logUpright = 0f, logH = 0f; int logSub = 0, logThread = 0; Vector3 logTipLocal = Vector3.zero, logTipWorld = Vector3.zero;
            lock (mailboxLock)
            {
                // 2) Collect the latest completed result in the same cull epoch.
                if (outboxHasResult && outboxEpoch == epoch)
                {
                    Array.Copy(outboxPos, applyPos, applyPos.Length);
                    Array.Copy(outboxRotLocal, applyRotLocal, applyRotLocal.Length);
                    resultReset = outboxResetApplied;
                    resultFirst = outboxFirstFrame && !mainLoggedFirstFrame;
                    logFloorBase = outFirstFloorBase; logFloorLimit = outFirstFloorLimit; logUpright = outFirstUpright; logH = outFirstH; logSub = outFirstSub; logThread = outFirstThreadId;
                    logTipLocal = outFirstTipLocal; logTipWorld = outFirstTipWorld;
                    outboxHasResult = false; hasResult = true;
                    if (resultReset) needReset = false;
                }
                if (outboxError != null && !workerErrorLogged) { err = outboxError; workerErrorLogged = true; outboxError = null; }
                // 3) Queue this frame's snapshot for the worker. Overwriting an unconsumed older snapshot is intentional: latest pose wins.
                Array.Copy(snapPos, inboxPos, snapPos.Length);
                Array.Copy(snapRot, inboxRot, snapRot.Length);
                Array.Copy(snapCapPos, inboxCapPos, snapCapPos.Length);
                inboxEpoch = epoch; inboxReset = needReset; inboxDt = frameDt;
                inboxL2W = l2w; inboxW2L = w2l; inboxRefRot = refRot; inboxHeadPos = headWorld; inboxHeadRot = headRot;
                inboxFloorBase = floorBase; inboxChestUpY = chestUpY; inboxHasJob = true;
                Monitor.PulseAll(mailboxLock);
            }
            if (err != null)
            {
                Debug.LogError("[HFFHairPatch] Kipfel hair worker failed: " + err);
                initialized = false; // fail safe: leave the hair rigid with the skull; OnDestroy still joins the worker
                return;
            }
            // 4) Apply previous solved pose in the CURRENT pelvis frame. Local positions/rotations keep roots glued during movement.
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
                    Debug.Log(string.Format("[HFFHairPatch] Kipfel hair+tail solver v7.6-async first frame: ref=pelvis(downhill) floorBase={0:F3} floorLimit={1:F3} upright={2:F2} sub={3} h={4:F4} dyn={5} tipWorld={6} tipLocal={7} worker=True workerThread={8} mainThread={9}", logFloorBase, logFloorLimit, logUpright, logSub, logH, dynamicOrder.Length, logTipWorld.ToString("F3"), logTipLocal.ToString("F3"), logThread, Thread.CurrentThread.ManagedThreadId));
                    Debug.Log("[HFFHairPatch] Kipfel tail dynamics v7.6-async active: dynamicJoints=4 (shippo3..6), pinnedRoot=shippo1..2, tailWind=" + TailWindBack + " tailWag=" + TailWagSide + " tailDrag=" + TailAirDrag + " maxSpeed=" + TailMaxSpeed + " groundOffset=" + TailGroundOffset + " displayLatency=1frame");
                }
            }
            submittedFrames++;
            if (!loggedWorkerStats && submittedFrames >= StatsLogAfterSubmitted)
            {
                loggedWorkerStats = true;
                Debug.Log(string.Format("[HFFHairPatch] Kipfel hair worker stats v7.6-async: submitted={0} applied={1} inPipeline={2} culledFrames={3} culledTransitions={4} mainThread={5}", submittedFrames, appliedFrames, submittedFrames - appliedFrames, culledFrames, culledTransitions, Thread.CurrentThread.ManagedThreadId));
            }
        }

        // ===================== Worker-thread side =====================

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
                        jobL2W = inboxL2W; jobW2L = inboxW2L; jobRefRot = inboxRefRot; jobHeadPos = inboxHeadPos; jobHeadRot = inboxHeadRot;
                        jobFloorBase = inboxFloorBase; jobChestUpY = inboxChestUpY;
                        Array.Copy(inboxPos, jobPos, jobPos.Length);
                        Array.Copy(inboxRot, jobRot, jobRot.Length);
                        Array.Copy(inboxCapPos, jobCapPos, jobCapPos.Length);
                        inboxHasJob = false;
                    }
                    SolveJob();
                    lock (mailboxLock)
                    {
                        if (workerStop) return;
                        Array.Copy(jobOutPos, outboxPos, outboxPos.Length);
                        Array.Copy(jobOutRotLocal, outboxRotLocal, outboxRotLocal.Length);
                        outboxEpoch = jobEpoch; outboxResetApplied = jobResetApplied; outboxFirstFrame = jobEmitFirstFrame;
                        outFirstFloorBase = jobLogFloorBase; outFirstFloorLimit = jobLogFloorLimit; outFirstUpright = jobLogUpright; outFirstH = jobLogH; outFirstSub = jobLogSub;
                        outFirstTipLocal = jobLogTipLocal; outFirstTipWorld = jobLogTipWorld; outFirstThreadId = Thread.CurrentThread.ManagedThreadId;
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

        private void ResetStateToRigidFromJob(Matrix4x4 w2l, Quaternion invRefRot, Vector3 headLocalNow)
        {
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k];
                Vector3 p = w2l.MultiplyPoint3x4(jobPos[k]);
                Quaternion r = invRefRot * jobRot[k];
                curPos[i] = p; prevPos[i] = p; pinnedPos[i] = p; pinnedRot[i] = r; simRot[i] = jobRot[k];
            }
            lastSimHeadPos = headLocalNow;
            hasState = true;
        }

        private void UpdatePinnedBonesFromJob(Matrix4x4 w2l, Quaternion invRefRot)
        {
            for (int k = 0; k < pinnedOrder.Length; k++)
            {
                int i = pinnedOrder[k]; int p = parentIndex[i];
                if (p < 0 || !isHair[p])
                {
                    int hs = hairSlot[i];
                    pinnedPos[i] = w2l.MultiplyPoint3x4(jobPos[hs]);
                    pinnedRot[i] = invRefRot * jobRot[hs];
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

        private void UpdateCapsulesFromJob(Matrix4x4 w2l)
        {
            if (!collisionsEnabled) return;
            int k = 0;
            Vector3 hipsP = w2l.MultiplyPoint3x4(jobCapPos[0]), chestP = w2l.MultiplyPoint3x4(jobCapPos[1]), neckP = w2l.MultiplyPoint3x4(jobCapPos[2]);
            AddCapsule(ref k, hipsP, chestP, 0.195f);
            AddCapsule(ref k, chestP, neckP, 0.155f);
            for (int s = 0; s < 2; s++)
            {
                int o = s == 0 ? 3 : 10;
                Vector3 sh = w2l.MultiplyPoint3x4(jobCapPos[o]), el = w2l.MultiplyPoint3x4(jobCapPos[o + 1]), wr = w2l.MultiplyPoint3x4(jobCapPos[o + 2]);
                AddCapsule(ref k, sh, el, 0.095f);
                AddCapsule(ref k, el, wr, 0.090f);
                Vector3 dir = wr - el; if (dir.sqrMagnitude > 1e-8f) dir.Normalize(); else dir = Vector3.forward;
                AddCapsule(ref k, wr, wr + dir * 0.085f, 0.060f);
                AddCapsule(ref k, w2l.MultiplyPoint3x4(jobCapPos[o + 3]), w2l.MultiplyPoint3x4(jobCapPos[o + 4]), 0.105f);
                AddCapsule(ref k, w2l.MultiplyPoint3x4(jobCapPos[o + 4]), w2l.MultiplyPoint3x4(jobCapPos[o + 5]), 0.095f);
                AddCapsule(ref k, w2l.MultiplyPoint3x4(jobCapPos[o + 5]), w2l.MultiplyPoint3x4(jobCapPos[o + 6]), 0.095f);
            }
        }

        // Pure CPU solver step. Uses only snapshot data and worker-owned state; never calls Unity scene APIs.
        private void SolveJob()
        {
            float frameDt = Mathf.Clamp(jobDt, 0.001f, 0.04f);
            Matrix4x4 l2w = jobL2W, w2l = jobW2L; Quaternion refRot = jobRefRot, invRefRot = Quaternion.Inverse(refRot); Quaternion headRot = jobHeadRot;
            Vector3 headLocalNow = w2l.MultiplyPoint3x4(jobHeadPos);
            bool didReset = false;
            if (jobReset || !hasState || (headLocalNow - lastSimHeadPos).sqrMagnitude > 2.25f)
            {
                ResetStateToRigidFromJob(w2l, invRefRot, headLocalNow);
                didReset = true;
            }
            UpdatePinnedBonesFromJob(w2l, invRefRot);
            UpdateCapsulesFromJob(w2l);
            Vector3 fwd = headRot * Vector3.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.01f)
            {
                Vector3 targetWind = fwd.normalized;
                float windBlend = 1f - Mathf.Exp(-1.2f * frameDt);
                if (windForward.sqrMagnitude < 0.25f) windForward = targetWind;
                else { windForward = Vector3.Slerp(windForward, targetWind, windBlend); if (windForward.sqrMagnitude > 1e-6f) windForward.Normalize(); }
            }
            Vector3 backW = -windForward;
            Vector3 sideW = Vector3.Cross(Vector3.up, windForward);
            if (sideW.sqrMagnitude > 1e-6f) sideW.Normalize(); else sideW = Vector3.right;
            Vector3 back = invRefRot * backW;
            Vector3 sideDir = invRefRot * sideW;
            Vector3 upLocal = invRefRot * Vector3.up;
            Vector3 downLocal = invRefRot * Vector3.down;
            Vector3 upToLocal = w2l.MultiplyVector(Vector3.up);
            float upright = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.80f, jobChestUpY));
            float floorBase = jobFloorBase;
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
                // 1) Verlet integration: gravity + wind + drag, inertia from moving pinned roots.
                for (int k = 0; k < dynamicOrder.Length; k++)
                {
                    int i = dynamicOrder[k];
                    if (isTail[i])
                    {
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
                    float rootWind = restPos[r].z > 0.03f ? 0.45f : 1f;
                    float windScale = upright * rootWind * (0.8f + 0.2f * md);
                    Vector3 acc = downLocal * (-Gravity) + (back * (WindBack * gust) + sideDir * (WindSide * side) + upLocal * lift) * windScale;
                    Vector3 old = curPos[i];
                    prevPos[i] = old;
                    curPos[i] = old + vel + acc * h2;
                }
                // 2) Distance constraints + analytic capsule / ground contacts.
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
            // 3) Joint positions -> pelvis-local bone rotations.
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
                Vector3 refWorld = parentR * restv;
                Vector3 curvWorld = l2w.MultiplyVector(curv);
                Quaternion rel = SafeFromTo(refWorld, curvWorld);
                simRot[i] = rel * parentR;
            }
            // 4) Export solved pose in pelvis-local coordinates (main thread maps it through the CURRENT pelvis transform).
            for (int k = 0; k < hairOrder.Length; k++)
            {
                int i = hairOrder[k];
                jobOutPos[k] = isDynamic[i] ? curPos[i] : pinnedPos[i];
                jobOutRotLocal[k] = invRefRot * simRot[i];
            }
            jobResetApplied = didReset;
            jobEmitFirstFrame = false;
            if (!workerLoggedFirstFrame)
            {
                workerLoggedFirstFrame = true; jobEmitFirstFrame = true;
                Vector3 tip = curPos[dynamicOrder.Length > 0 ? dynamicOrder[dynamicOrder.Length - 1] : hairOrder[0]];
                jobLogTipLocal = tip; jobLogTipWorld = l2w.MultiplyPoint3x4(tip);
                jobLogFloorBase = floorBase; jobLogFloorLimit = floorLimit; jobLogUpright = upright; jobLogSub = sub; jobLogH = h;
            }
        }
    }
}
