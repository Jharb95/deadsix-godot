(()=>{
'use strict';
// Dead Six local handling preview. Adapted from Jharb95/deadsix-godot @26ca629
// CarDrive.cs and tools/unity/mini/World.cs (RealStep). SI units. The road is
// an infinite y=0 plane. This is a separate simulator, not the Unity runtime.
const T=Vendor.THREE;

const { min, max, abs, sqrt, sin, cos, sign, atan2, PI } = Math;
const DEG = 180 / PI, G = 9.81, LOCK = 36, BEST = 9, WORST = 22.5;
const GEARS = [0.23, 0.39, 0.57, 0.78, 1];
const clamp = (n, a, b) => max(a, min(n, b));
const ramp = (lo, hi, n) => clamp((n - lo) / (hi - lo), 0, 1);
const move = (a, b, by) => a + clamp(b - a, -by, by);
const v3 = (x=0, y=0, z=0) => new T.Vector3(x,y,z);
const VERTICAL = v3(0,1,0);

window.CarSim = class CarSim {
  constructor(kind) {
    const {mass, width, height, length, track, radius, frontZ, rearZ} = kind;
    this.kind = kind;
    this.base = frontZ - rearZ;
    const middle = (frontZ + rearZ) * 0.5 + this.base * (kind.front > 0 ? 0.06 : 0.03);
    this.localCenter = v3(0, 0.44, middle);
    this.inertia = v3(height**2 + length**2, 1.15 * (width**2 + length**2),
        1.5 * (width**2 + height**2)).multiplyScalar(mass / 12);
    this.wheels = Array.from({length: 4}, (_,i) => ({
      front: i < 2,
      rest: v3((i%2 ? 0.5 : -0.5) * track, radius, i < 2 ? frontZ : rearZ),
      radius, share: (i < 2 ? middle - rearZ : frontZ - middle) / this.base / 2,
      at: v3(), arm: v3(), velocity: v3()
    }));
    this.q = new T.Quaternion();
    this.pos = v3(); this.vel = v3(); this.omega = v3();
    this.center = v3(); this.fwd = v3(); this.right = v3(); this.up = v3();
    this.force = v3(); this.torque = v3(); this.assist = v3();
    this.tmp = v3(); this.tmp2 = v3(); this.tmpQ = new T.Quaternion();
    this.reset();
  }

  reset() {
    this.pos.set(0,0,0); this.vel.set(0,0,0); this.omega.set(0,0,0);
    this.q.identity(); this.axes(); this.center.copy(this.localCenter);
    this.turnInput = this.turned = this.speed = this.roll = this.revs = this.push = 0;
    this.gear = this.shifting = this.slip = this.yawRate = 0;
    this.down = 4; this.braking = this.burning = this.handbrake = false;
    for (const w of this.wheels) {
      w.spin = w.slides = w.up = 0;
      w.down = true; w.press = w.share * this.kind.mass * G;
      w.at.copy(w.rest).setY(0);
    }
    return this;
  }

  axes() {
    this.fwd.set(0,0,1).applyQuaternion(this.q);
    this.up.set(0,1,0).applyQuaternion(this.q);
    this.right.set(1,0,0).applyQuaternion(this.q);
  }

  // Five rays per tire, following the arc of the tread. They all hit a flat
  // road, so distance along the spring is height divided by up.y.
  contacts() {
    this.down = 0;
    const {up, kind, fwd, right} = this;
    for (const w of this.wheels) {
      const a = (w.front ? this.turned : 0) / DEG;
      const ahead = this.tmp.copy(fwd).multiplyScalar(cos(a)).addScaledVector(right, sin(a));
      const hub = this.tmp2.copy(w.rest).applyQuaternion(this.q).add(this.pos);
      w.up = -kind.droop; w.down = false;
      if (up.y < 0.35) continue;
      for (let i=-2; i<=2; i++) {
        const off = i * 0.4 * w.radius;
        const dist = (hub.y + ahead.y * off) / up.y;
        const rise = sqrt(w.radius*w.radius - off*off) - dist;
        if (dist < -0.35 || rise <= w.up) continue;
        w.up = rise; w.down = true;
        w.at.copy(hub).addScaledVector(ahead, off).addScaledVector(up, -dist);
      }
      if (w.down) this.down++;
      w.arm.subVectors(w.at, this.center);
      w.velocity.crossVectors(this.omega, w.arm).add(this.vel);
    }
  }

  springs(dt, tuning) {
    const {mass, droop} = this.kind;
    for (let i=0; i<4; i++) {
      const w = this.wheels[i];
      w.press = 0;
      if (!w.down) continue;
      const m = w.share * mass, stiff = m * G / droop;
      const closing = -w.velocity.y, stop = max(0, w.up - 0.07);
      const damper = (stop > 0 ? 1.1 : closing > 0 ? 0.32 : 0.5)
        * 2 * sqrt(stiff * m) * closing * (tuning.damping ?? 1);
      const limit = m * abs(closing) * 0.6 / dt;
      const bar = (w.up - this.wheels[i ^ 1].up) * stiff * 0.15 * (tuning.bar ?? 1);
      const hard = 2.2 + 9.8 * ramp(1.2, 4.5, closing);
      w.press = clamp(stiff * (w.up + droop + 7 * stop) +
        clamp(damper, -limit, limit) + bar, 0, m * G * hard);
      this.force.y += w.press;
      this.torque.x -= w.arm.z * w.press;
      this.torque.z += w.arm.x * w.press;
    }
  }

  steering(steer, grip, dt, response) {
    // Speed up the rack and the driver's input together. Let the extra
    // response fade on fast straights without adding steering lock.
    const boost = 1 + response * (0.40 - 0.25 * ramp(22, 42, abs(this.speed)));
    const rate = abs(steer) < 0.1 || steer * this.turnInput < 0 ? 6 : 3.6;
    this.turnInput = move(this.turnInput, steer, dt * rate * boost);
    let most = min(LOCK, Math.atan(this.base * grip * G / max(1, this.speed**2)) *
      DEG + BEST * (this.handbrake ? 1.4 : 0.75));
    const drift = this.speed > 4 ? atan2(this.vel.dot(this.right), this.speed) * DEG : 0;
    if (abs(drift) > 6 && drift * this.turnInput > 0)
      most = min(LOCK, max(most, abs(drift) + BEST));
    const caster = abs(drift) > 3 && this.down > 0 ?
      clamp(drift, -LOCK, LOCK) * 0.55 * (1 - abs(this.turnInput) * 0.6) : 0;
    this.turned = move(this.turned, clamp(this.turnInput * most + caster, -LOCK, LOCK), dt * 190 * boost);
  }

  engine(gas, rolls, dt, response) {
    const k = this.kind;
    if (this.burning) { this.gear = min(this.gear, 1); this.shifting = 0; }
    const top = GEARS[this.gear] * k.topSpeed;
    const target = min(1, abs(rolls) / (gas < 0 && rolls < 1 ? 11 * 1.4 : top));
    this.revs += (target - this.revs) * (1 - Math.exp(-14 * dt));
    this.shifting -= dt;
    if (this.shifting <= 0 && rolls > top * 0.96 &&
        this.gear < (this.burning ? 1 : GEARS.length-1) && gas > 0) {
      this.gear++; this.shifting = this.burning ? 0 : 0.16 - response * 0.06;
    } else if (this.shifting <= 0 && this.gear > 0 &&
        rolls < GEARS[this.gear-1] * k.topSpeed * (gas > 0.5 ? 0.8 : 0.6)) this.gear--;
    this.push = this.shifting > 0 ? 0.1 : abs(gas);
    if (gas < 0) return rolls < -11 ? 0 : gas * k.mass * 4.2;
    if (rolls > top) return 0;
    const strength = 0.8 + 0.2 * sin(clamp(rolls / top, 0, 1) * PI);
    // Stock multiplies pedal travel by itself. Blend toward a linear pedal
    // between gear changes, so part throttle also feels more responsive.
    const pedal = this.shifting > 0 ? this.push : this.push + response * 0.45 * (1 - this.push);
    return gas * pedal * strength * k.power * 0.92 / top * (1 + response * 0.16);
  }

  tires(gas, both, grip, dt, response) {
    let drive = 0, brake = 0;
    if (this.burning) drive = 1;
    else if (both) brake = 1;
    else if ((gas > 0 && this.speed < -1) || (gas < 0 && this.speed > 1)) brake = abs(gas);
    else drive = gas;
    this.braking = brake > 0 || this.handbrake || this.burning;
    const front = this.burning ? 0 : this.kind.front;
    let rolls = 0;
    for (const w of this.wheels) rolls += w.spin * w.radius * (w.front ? front : 1-front) * 0.5;
    const pull = this.engine(drive, rolls, dt, this.burning ? 0 : response) * (this.burning ? 1.3 : 1);
    for (const w of this.wheels) {
      const part = (w.front ? front : 1-front) * 0.5;
      const weight = w.share * this.kind.mass * G;
      const hold = grip * (w.front ? this.handbrake ? 1.22 : 1 : this.kind.rear);
      let stop = brake * hold * weight * w.radius * (w.front ? 1.15 : 0.8) * (1 + response * 0.08);
      if (drive === 0) stop += this.kind.mass * G * 0.05 * part * w.radius;
      if ((this.handbrake && !w.front) || (this.burning && w.front))
        stop += hold * weight * w.radius * 1.8;
      this.tire(w, pull * part * w.radius, stop, hold, dt);
    }
  }

  tire(w, torque, stop, hold, dt) {
    const heavy = this.kind.front > 0 || !w.front ? 1.8 : 1.1;
    const free = w.spin + torque * dt / heavy, r = w.radius;
    let can = stop * dt / heavy, spin = move(free, 0, can);
    can = max(0, can - abs(free - spin));
    if (!w.down || w.press <= 0) {
      w.spin = clamp(spin * (1 - 0.15 * dt), -160, 220);
      w.slides = 0;
      return;
    }
    const a = (w.front ? this.turned : 0) / DEG;
    const ahead = this.tmp.copy(this.fwd).multiplyScalar(cos(a))
      .addScaledVector(this.right, sin(a)).setY(0).normalize();
    const along = w.velocity.dot(ahead);
    const across = w.velocity.x * ahead.z - w.velocity.z * ahead.x;
    const mass = w.press/G, grip = hold * min(w.press, w.share * this.kind.mass * G * 2.6);
    const slide = atan2(abs(across), max(abs(along), 2.5)) * DEG;
    const good = slide < BEST ? sin(slide / BEST * PI / 2) : 1 - 0.2 * ramp(BEST, WORST, slide);
    if (torque !== 0 && !this.handbrake && !this.burning) {
      const left = sqrt(1 - 0.85 * good * good) * grip * r;
      spin += (clamp(torque, -left, left) - torque) * dt / heavy;
    }
    let side = -min(good * grip, mass * abs(across) * 0.7 / dt) * sign(across);
    if (along*along + across*across < 1.44) side = -mass * across * 0.5 / dt;
    let push = heavy * (spin - along / r) / (dt * r);
    if (spin === 0 && can > 0) push = clamp(-mass * along * 0.5 / dt, -stop / r, stop / r);
    const both = Math.hypot(push,side);
    if (both > grip) {
      const ratio = grip * (both > grip * 1.25 ? 0.8 : 1) / both;
      push *= ratio; side *= ratio;
    }
    w.spin = clamp(move(spin - push * r * dt / heavy, 0, can), -160, 220);
    w.slides = Math.hypot(w.spin * r - along, across);
    if (this.burning && !w.front) push *= 0.45;
    const fx = ahead.x * push + ahead.z * side, fz = ahead.z * push - ahead.x * side;
    this.force.x += fx; this.force.z += fz;
    const arm = this.tmp2.copy(w.arm).addScaledVector(this.up, -w.arm.dot(this.up) * 0.12);
    this.torque.x += arm.y * fz;
    this.torque.y += arm.z * fx - arm.x * fz;
    this.torque.z -= arm.y * fx;
  }

  assists(speed) {
    const {up, fwd, omega, turnInput} = this;
    const spin = omega.dot(up);
    if (this.down >= 2 && !this.handbrake && this.speed >= 5) {
      const drift = atan2(this.vel.dot(this.right), this.speed) * DEG;
      if (spin * drift < 0) this.assist.addScaledVector(up, -spin * ramp(BEST, 35, abs(drift)) * 7);
    }
    if (this.down >= 2 && (this.handbrake || this.burning)) {
      const want = turnInput * 1.9 * (this.burning ? 1 :
        ramp(2,8,speed) * ramp(-0.5,0.5,this.speed / max(0.00001,speed)));
      if (abs(turnInput) > 0.1 && (want - spin) * want > 0)
        this.assist.addScaledVector(up, (want - spin) * 4.5);
    }
    if (up.y < 0.35) return;
    // Signed angle from chassis up to level, around the car's forward axis.
    const lean = atan2(-this.right.y, up.y);
    const over = sign(lean) * max(0, abs(lean) - 7 / DEG);
    const rollRate = omega.dot(fwd);
    const slow = over !== 0 ? rollRate : sign(rollRate) * max(0, abs(rollRate) - 1.4);
    this.assist.addScaledVector(fwd, clamp(over * 50 - slow * 8, -60, 60));
  }

  // One 20 ms tick. As in the repository's mini solver, resolve accumulated
  // forces about the center of mass in local inertia axes, then update pose.
  step(input = {}, tuning = {}, dt = 0.02) {
    const {kind, pos, q, vel, omega, center, tmp, tmpQ} = this;
    this.axes();
    center.copy(this.localCenter).applyQuaternion(q).add(pos);
    this.speed = vel.dot(this.fwd);
    const speed = vel.length();
    this.contacts();
    this.handbrake = !!input.handbrake;
    this.burning = !!input.both && this.down >= 2 && abs(this.speed) < 7;
    const grip = kind.grip * (tuning.grip ?? 1);
    const response = clamp(tuning.response ?? 0, 0, 1.25);
    // Tuned preserves tight turns, then eases the input over 45–90 km/h.
    // Other presets use their existing constant input scale at every speed.
    const stick = input.steer || 0;
    const scale = tuning.fastSteering == null ? (tuning.steering ?? 1)
      : 1 + (tuning.fastSteering - 1) * ramp(12.5, 25, abs(this.speed)) * (0.4 + 0.6 * abs(stick));
    this.steering(clamp(stick * scale, -1, 1), grip, dt, response);
    this.force.set(0,-G * kind.mass,0); this.torque.set(0,0,0); this.assist.set(0,0,0);
    this.springs(dt, tuning);
    this.tires(clamp(input.gas || 0, -1, 1), input.both, grip, dt, response);
    this.assists(speed);
    this.force.addScaledVector(vel, -speed * 0.40);
    if (this.down > 0) this.force.addScaledVector(this.up, -speed * speed * 0.35);
    vel.addScaledVector(this.force, dt / kind.mass);
    tmp.copy(this.torque).applyQuaternion(tmpQ.copy(q).invert()).divide(this.inertia)
      .applyQuaternion(q).add(this.assist);
    omega.addScaledVector(tmp, dt).clampLength(0, 9);
    center.addScaledVector(vel, dt);
    if (omega.lengthSq() > 1e-12)
      q.premultiply(tmpQ.setFromAxisAngle(tmp.copy(omega).normalize(), omega.length() * dt)).normalize();
    pos.subVectors(center, tmp.copy(this.localCenter).applyQuaternion(q));
    this.axes();
    this.speed = vel.dot(this.fwd);
    this.roll = Math.asin(clamp(this.right.y, -1, 1)) * DEG;
    this.slip = atan2(vel.dot(this.right), max(abs(this.speed), 0.1)) * DEG;
    this.yawRate = omega.dot(VERTICAL) * DEG;
    return this;
  }
}

})();
