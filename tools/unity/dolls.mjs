// The real physics behind `mini.dll dolls`: PhysX, the engine that Unity uses, for the bodies that fall. Started by mini/Dolls.cs, which
// sends one line of JSON for each step. node dolls.mjs <folder with physx-js-webidl>
import fs from 'node:fs'
import path from 'node:path'
import readline from 'node:readline'
import { pathToFileURL } from 'node:url'
// it was made for browsers: look like one while it loads
const folder = path.join(process.argv[2], 'physx-js-webidl'), real = globalThis.process, load = globalThis.fetch
globalThis.window = globalThis
globalThis.fetch = async () => new Response(fs.readFileSync(path.join(folder, 'physx-js-webidl.wasm')), { headers: { 'Content-Type': 'application/wasm' } })
const { default: PhysX } = await import(pathToFileURL(path.join(folder, 'physx-js-webidl.mjs')))
Object.defineProperty(globalThis, 'process', { value: undefined, configurable: true, writable: true })
const P = await PhysX()
Object.assign(globalThis, { process: real, fetch: load })
const T = P.PxTopLevelFunctions.prototype, version = P.PHYSICS_VERSION ?? T.PHYSICS_VERSION
const foundation = T.CreateFoundation(version, new P.PxDefaultAllocator(), new P.PxDefaultErrorCallback())
const scale = new P.PxTolerancesScale(), physics = T.CreatePhysics(version, foundation, scale)
T.InitExtensions(physics)
const vec = a => new P.PxVec3(a[0], a[1], a[2])
const pose = a => new P.PxTransform(vec(a), new P.PxQuat(a[3], a[4], a[5], a[6]))
// the same numbers as in unity/ProjectSettings/DynamicsManager.asset
const about = new P.PxSceneDesc(scale)
about.gravity = vec([0, -9.81, 0])
about.cpuDispatcher = T.DefaultCpuDispatcherCreate(0)
about.filterShader = T.DefaultFilterShader()
about.solverType = P.PxSolverTypeEnum.ePGS
about.bounceThresholdVelocity = 2
const scene = physics.createScene(about)
const cooking = new P.PxCookingParams(scale), looks = new P.PxShapeFlags(P.PxShapeFlagEnum.eSIMULATION_SHAPE)
const rub = physics.createMaterial(0.6, 0.6, 0)

function points(of, desc) {
  const all = new P.PxArray_PxVec3(of.length / 3)
  for (let i = 0; i < of.length; i += 3) all.set(i / 3, vec(of.slice(i, i + 3)))
  desc.count = of.length / 3
  desc.stride = 12
  desc.data = all.begin()
}
function hull(of) {
  const desc = new P.PxConvexMeshDesc()
  desc.flags = new P.PxConvexFlags(P.PxConvexFlagEnum.eCOMPUTE_CONVEX)
  points(of, desc.points)
  return new P.PxConvexMeshGeometry(T.CreateConvexMesh(cooking, desc))
}
function attach(actor, geometry, at, group, hits) {
  const s = physics.createShape(geometry, rub, true, looks)
  s.setLocalPose(pose(at))
  s.setSimulationFilterData(new P.PxFilterData(group, hits, 0, 0))
  s.setContactOffset(0.01)
  s.setRestOffset(0)
  actor.attachShape(s)
}
const bodies = new Map(), how = [P.PxForceModeEnum.eFORCE, P.PxForceModeEnum.eIMPULSE, P.PxForceModeEnum.eVELOCITY_CHANGE, P.PxForceModeEnum.eACCELERATION]

readline.createInterface({ input: process.stdin }).on('line', line => {
  const m = JSON.parse(line)
  for (const w of m.world) {
    const a = physics.createRigidStatic(pose(w.at))
    attach(a, w.box ? new P.PxBoxGeometry(...w.box) : hull(w.points), w.box ? w.off : [0, 0, 0, 0, 0, 0, 1], 1, 2)
    scene.addActor(a)
  }
  for (const b of m.fresh) {
    const a = physics.createRigidDynamic(pose(b.at))
    for (const s of b.shapes) attach(a, hull(s.points), s.at, 2, 1)
    P.PxRigidBodyExt.prototype.setMassAndUpdateInertia(a, b.mass)
    a.setSolverIterationCounts(b.rounds, 1)
    a.setMaxAngularVelocity(b.most)
    a.setMaxDepenetrationVelocity(10)
    a.setSleepThreshold(0.005)
    if (b.ahead) a.setRigidBodyFlag(P.PxRigidBodyFlagEnum.eENABLE_SPECULATIVE_CCD, true)
    scene.addActor(a)
    bodies.set(b.id, { a, com: a.getCMassLocalPose().p, joints: [] })
  }
  for (const j of m.joints) {
    const one = bodies.get(j.on), two = bodies.get(j.to)
    let made
    if (j.hinge) {
      made = T.RevoluteJointCreate(physics, two.a, pose(j.there), one.a, pose(j.here))
      made.setLimit(new P.PxJointAngularLimitPair(-j.hinge, j.hinge))
      made.setRevoluteJointFlag(P.PxRevoluteJointFlagEnum.eLIMIT_ENABLED, true)
    } else {
      made = T.D6JointCreate(physics, two.a, pose(j.there), one.a, pose(j.here))
      const A = P.PxD6AxisEnum, M = P.PxD6MotionEnum
      for (const x of [A.eTWIST, A.eSWING1, A.eSWING2]) made.setMotion(x, M.eLIMITED)
      made.setTwistLimit(new P.PxJointAngularLimitPair(-j.twist, j.twist))
      made.setSwingLimit(new P.PxJointLimitCone(j.swing, j.swing))
    }
    one.joints.push(made)
    two.joints.push(made)
  }
  for (const id of m.gone) {
    const b = bodies.get(id)
    for (const j of b.joints) if (!j.over) { j.over = true; j.release() }
    b.a.release()
    bodies.delete(id)
  }
  for (const b of m.now) {
    const { a } = bodies.get(b.id)
    a.setLinearDamping(b.slow)
    a.setAngularDamping(b.stiff)
    if (b.at) a.setGlobalPose(pose(b.at))
    if (b.v) { a.setLinearVelocity(vec(b.v)); a.setAngularVelocity(vec(b.w)) }
    for (const p of b.pushes) p.at ? P.PxRigidBodyExt.prototype.addForceAtPos(a, vec(p.f), vec(p.at), how[p.how]) : p.turn ? a.addTorque(vec(p.f), how[p.how]) : a.addForce(vec(p.f), how[p.how])
  }
  scene.simulate(m.dt)
  scene.fetchResults(true)
  console.log(JSON.stringify([...bodies].map(([id, { a, com }]) => {
    const { p, q } = a.getGlobalPose(), at = [p.x, p.y, p.z, q.x, q.y, q.z, q.w], v = a.getLinearVelocity(), lin = [v.x, v.y, v.z], w = a.getAngularVelocity()
    return { id, at, v: lin, w: [w.x, w.y, w.z], com: [com.x, com.y, com.z], sleeps: a.isSleeping() }
  })))
})
