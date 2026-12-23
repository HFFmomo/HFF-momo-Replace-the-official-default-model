HFFMomo Extension 1.0.5 for YxMod x64 extension host API v1
-------------------------------------------------------------------
This package is installed automatically by the YxMod extension host into
<game>/HFFMomo/Extensions/hffmomo/versions/<version>_<sha8>/.
No BepInEx, no manual model installation and no file replacement in the game
installation are required.

What it does on first start
 * Applies the HFFMomo runtime patches (local full-body models, UI binding,
   multiplayer fallback, appearance serialization).
 * Starts expression/gesture network sync on a private Steam P2P channel.
 * Runs Deploy-HFFMomoModels.ps1 -Models all, which reads the remote model
   catalog and installs missing or updated models into
   Human_Data/Workshop/Models/<id>/. Installed files are hash-verified and
   skipped on later starts. Updates are staged and rolled back on failure.

Updates
HFFMomo models and this extension are updated independently of YxMod. The
host checks the HFFMomo repository at startup and activates a newly staged
version on the next launch. Roll back by editing state.json or deleting the
newest versions folder (an older valid version is kept).

Included components: HFFMomo.Extension.dll, Deploy-HFFMomoModels.ps1 and
unmodified HarmonyX / MonoMod / Mono.Cecil runtime dependencies.

Version 1.0.5
  * Feibi material fix (model catalog revision 11): the mirrored VRM geometry had reversed triangle
    winding, which made every face a back-face; combined with Cull Off this caused wrong normal
    flipping and the washed-out / translucent look. Triangles are now wound outward: 13 solid
    materials use Cull Back (single-sided, opaque), only the two thin hair sheets stay double-sided.
  * Hair float heading fix for Feibi and Jinmei: the behind direction is now taken from the actual
    torso lean (horizontal chest-minus-hips displacement), with a roll-tolerant rotation fallback when
    upright, instead of a projected forward vector that degenerates to a sideways/right bias when
    bowed or prone. Both models now trail straight behind the back at any yaw/roll.
  * Jinmei rear-hair bent float is much flatter and calmer: lift reduced from 0.28 to 0.12 (~7 deg)
    and damping raised from 15 to 22, so hair no longer spikes upward while bowing.

Version 1.0.4
  * Added Q版菲比 (Feibi, model author 木子恶魔) support: FeibiBody is driven by RamuneDriver
    with the standard 16 ragdoll segments; an independent FeibiHair SMR holds the rear hair as
    ONE continuous sheet (2,845 verts / 5,432 tris, material 'hair', 87-bone shared skeleton).
  * Added FeibiHairDriver: the single 4-joint rear-hair chain attach_HouHair_0..3 (root pinned,
    3 dynamic joints) is simulated as one stiff ribbon on a dedicated background CPU thread
    (HFFMomo-FeibiHairSolver, snapshot mailbox, one-frame latency, worker=True). No strand
    splitting and no independent gravity droop: upright it hangs straight down along the torso;
    as the chest bends forward the whole sheet blends to horizontal-behind + slight upward lift
    (about 15 degrees at full bend) with light damped sway, so it floats parallel behind the back
    instead of falling into the body. Feibi has no facial blendshape driver (source morphs unused).
  * Feibi model itself is scaled so the head top (excluding hat) is 1.60 m, about 4.8 cm above the
    official 1.552 m body; arm sleeves are stretched piecewise (arm 2.27x, hand 0.75x) so the
    fingertip span is +-0.96 m (official +-0.9843 m, slightly shorter), shoulder-to-wrist ~0.691 m.
    Materials follow Kipfel exposure: dim 0.88, fill and self-illumination x0.10, double-sided opaque.
  * Jinmei update (model catalog revision 10): the baked overall scale now aligns the true head top
    EXCLUDING the ahoge to the official 1.555 m (cat-ear tips = 1.555 m; ahoge tip ~1.630 m, runtime
    localScale stays 1.35); fingertip span stays at +-0.7382 m (the requested 75% arm length).
  * JinmeiHairDriver bent-float guide: upright hair/tail keep the Verlet wind+gravity behaviour; when
    the torso bends forward / goes prone (chest-up Y falls 0.92 -> 0.20) the three rear-hair chains
    blend to a Feibi-style common float direction behind the back with slight upward lift, damped
    spring steering on the same background CPU worker (worker=True), so they float together instead
    of scattering/hanging down into the body. Tail simulation is unchanged.

Version 1.0.3
  * Q版gimine (Jinmei) hair is now an independent skinned part (JinmeiHair, 15,353 verts / 14,867 tris)
    sharing the tripo material and the same 49-bone skeleton as JinmeiBody.
  * Added JinmeiHairDriver: hair (3 chains, 6 dynamic bones) and tail (9 dynamic bones) run on a
    background CPU thread per visible Jinmei using Verlet/wind/gravity/collision/LOD, with
    Jinmei-specific body/head/limb capsules (worker=True).
  * Added JinmeiEarDriver: baked EarFoldL / EarFoldR blendshapes give the cat ears a random quick
    fold gesture (both ears, one ear, or a short half fold) then spring upright again.
  * Jinmei arm chain shortened to 75% of the previous length; the whole rig is scaled to official
    head height (1.555 m). Materials now use Kipfel-aligned dim 0.88 and fill/emission x0.10.

Version 1.0.2
 * Kipfel hair/tail physics now runs asynchronously on a dedicated background
   CPU thread per visible Kipfel. The main thread only snapshots the rigid bones,
   applies the latest solved pose in pelvis-local space (one frame latency, still
   attached while moving), and never waits for the solver.
 * Distance / visibility LOD: beyond 18 m a Kipfel is not simulated at all; beyond
   4.5 m instances outside the main camera frustum are skipped. Skipped hair stays
   rigid with the skull and resets to a clean state when visible again.
 * Visual wind, gravity, damping, collision shapes and the tail parameters are
   unchanged from 1.0.1.

Version 1.0.1
 * Bounded substeps (max 2), capsule bounding-sphere broadphase, precomputed
   anchor-inside masks and affine ground clamp.
