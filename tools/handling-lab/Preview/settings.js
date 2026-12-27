// Unity 6000.7.1f1, main at 26ca629. Dimensions in metres. Track and axle
// offsets come from the four wheel nodes on each original glTF model.
// Test, Light and Tuned are independent. Response is a preview-only blend from
// the stock inputs (0) to the quicker road setup (1).
window.DeadSix = {
  stock: {bar:1, damping:1, grip:1, steering:1},
  test: {bar:2, damping:1.5, grip:1, steering:1},
  light: {bar:2.4, damping:1.65, grip:1.08, steering:1, response:1},
  // Flat-track benchmarks, with full low-speed steering preserved.
  tuned: {
    falke: {bar:3, damping:2, grip:1.08, fastSteering:0.76, response:1.25},
    kaze:  {bar:3, damping:2, grip:1.09, fastSteering:0.73, response:1.25},
    hoshi: {bar:3, damping:2, grip:1.09, fastSteering:0.72, response:1.20}
  },
  cars: [
    {id:'falke', name:'Falke E3', colour:0xe13a29, mass:1200, power:150000, front:0, grip:1.30, rear:0.97, droop:0.13, topSpeed:58, width:1.68, height:1.37, length:4.345, track:1.435, frontZ:1.428, rearZ:-1.137, radius:0.310},
    {id:'kaze', name:'Kaze S5', colour:0xffb822, mass:1240, power:184000, front:0, grip:1.30, rear:0.93, droop:0.11, topSpeed:60, width:1.695, height:1.285, length:4.445, track:1.444, frontZ:1.312, rearZ:-1.213, radius:0.311},
    {id:'hoshi', name:'Hoshi RS9', colour:0x2877df, mass:1410, power:206000, front:0.45, grip:1.36, rear:1, droop:0.12, topSpeed:62, width:1.77, height:1.45, length:4.49, track:1.515, frontZ:1.407, rearZ:-1.217, radius:0.318}
  ]
};
