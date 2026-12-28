// Runs src/Resources/affinity.js against a small stand-in for Affinity's SDK.
// The stand-in throws on anything it does not know, and follows https://sdk.affinity.studio (3.3.4).
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8');
const library = read('../src/Resources/affinity.js');

const strict = (name, target) => new Proxy(target, {
  get(t, key) {
    if (typeof key === 'symbol' || key in t) return t[key];
    throw new Error(`${name}.${String(key)} does not exist`);
  },
});
const enumOf = (...keys) => Object.assign(Object.fromEntries(keys.map((k, i) => [k, i])), { keys });

class Transform {
  constructor(m = [1, 0, 0, 0, 1, 0]) { this.m = m; }
  static createTranslate(x, y) { return new Transform([1, 0, x, 0, 1, y]); }
  static createScale(x, y) { return new Transform([x, 0, 0, 0, y, 0]); }
  static createRotate(a) { return new Transform([Math.cos(a), -Math.sin(a), 0, Math.sin(a), Math.cos(a), 0]); }
  multiply({ m: b }) {
    const a = this.m;
    return new Transform([
      a[0] * b[0] + a[1] * b[3], a[0] * b[1] + a[1] * b[4], a[0] * b[2] + a[1] * b[5] + a[2],
      a[3] * b[0] + a[4] * b[3], a[3] * b[1] + a[4] * b[4], a[3] * b[2] + a[4] * b[5] + a[5]]);
  }
  at(x, y) { return [this.m[0] * x + this.m[1] * y + this.m[2], this.m[3] * x + this.m[4] * y + this.m[5]]; }
}

// Layers whose parameters the dials read and write.
const PARAMETERS = {
  ExposureAdjustment: () => ({ exposure: 0 }),
  BrightnessContrastAdjustment: () => ({ brightness: 0, contrast: 0, isLinear: false }),
  ShadowsHighlightsAdjustment: () => ({ shadows: 0, highlights: 0 }),
  WhiteBalanceAdjustment: () => ({ whiteBalance: 0, tint: 0 }),
  VibranceAdjustment: () => ({ vibrance: 0, saturation: 0 }),
  HSLShiftAdjustment: () => ({ masterParameters: { hueShift: 0 } }),
  LevelsAdjustment: () => ({ masterParameters: { blackLevel: 0, whiteLevel: 1, gamma: 1 } }),
  GaussianBlurFilter: () => ({ radius: 0 }),
  ClarityFilter: () => ({ strength: 0 }),
  UnsharpMaskFilter: () => ({ radius: 0, threshold: 0, factor: 0 }),
  VignetteFilter: () => ({ exposure: 0, hardness: 0, shape: 0, scale: 0 }),
  AddNoiseFilter: () => ({ intensity: 0, noiseType: 0, isMonochromatic: false }),
};

// Every adjustment and live filter in the SDK.
const STEMS = [
  ...['BlackAndWhite', 'BrightnessContrast', 'ColourBalance', 'Curves', 'Exposure', 'HSLShift', 'Invert', 'Levels', 'Normals', 'Posterise',
    'Recolour', 'SelectiveColour', 'ShadowsHighlights', 'SplitToning', 'Threshold', 'ToneCompression', 'ToneStretch', 'Vibrance',
    'WhiteBalance'].map(name => `${name}Adjustment`),
  ...['AddNoise', 'BilateralBlur', 'Bloom', 'BoxBlur', 'Clarity', 'Defringe', 'Denoise', 'DepthOfField', 'Diffuse', 'DiffuseGlow',
    'DustAndScratch', 'FieldBlur', 'GaussianBlur', 'Halftone', 'HighPass', 'LensBlur', 'MaximumBlur', 'MedianBlur', 'MinimumBlur',
    'MotionBlur', 'PinchPunch', 'Pixelate', 'RadialBlur', 'Ripple', 'ShadowsHighlights', 'Spherical', 'Twirl', 'UnsharpMask', 'Vignette',
    'Voronoi'].map(name => `${name}Filter`),
];

function affinity({ layers = 1, select = 0 } = {}) {
  const log = [];
  const makeNode = (parent, className = 'RasterNode', extra = {}) => {
    const node = {
      children: [], parent, isSpreadNode: false, isVectorNode: true, isTextNode: false, isVisible: true, blendMode: 0,
      userDescription: '', description: 'Layer', spreadBaseBox: { x: 10, y: 20, width: 100, height: 50 },
      state: { opacity: 1, editable: true, weight: 1 },
      get handle() { return node; },
      get nextSibling() { return parent.children[parent.children.indexOf(node) + 1] ?? null; },
      get previousSibling() { return parent.children[parent.children.indexOf(node) - 1] ?? null; },
      constructor: { name: className }, ...extra,
    };
    return strict('Node', Object.defineProperties(node, {}));
  };

  const spread = { isSpreadNode: true, children: [], handle: 'first' };
  for (let i = 0; i < layers; i++) spread.children.push(makeNode(spread));
  // Compare by the proxies stored in children.
  spread.children.forEach((n, i) => Object.defineProperties(n, {
    nextSibling: { get: () => spread.children[i + 1] ?? null },
    previousSibling: { get: () => spread.children[i - 1] ?? null },
  }));

  const Selection = { create: (_, items) => { const nodes = [items].flat(); return { nodes, firstNode: nodes[0] ?? null }; } };
  const command = (name, run) => (...args) => ({ name, args, run: () => run?.(...args) });
  const DocumentCommand = {
    createSetOpacity: command('opacity', (s, v) => s.nodes.forEach(n => { n.state.opacity = v; })),
    createSetBlendMode: command('blendMode', (s, v) => s.nodes.forEach(n => { n.blendMode = v; })),
    createSetEditable: command('editable', (s, v) => s.nodes.forEach(n => { n.state.editable = v; })),
    createTransform: command('transform'), createMoveNodes: command('moveNodes'),
    createSetCurrentSpread: command('spread', s => { document.currentSpread = s; }), createAddDocumentSnapshot: command('snapshot'),
  };
  for (const f of ['GroupNodes', 'UngroupNodes', 'BoolOpUnion', 'BoolOpSubtract', 'BoolOpIntersect', 'BoolOpXor', 'ConvertToCurves',
    'UngroupAllNodes', 'MergeSelected', 'Flatten', 'RasteriseObjects', 'DeleteSelection', 'SelectAll', 'ShowAll', 'UnlockAll', 'FlipCanvas',
    'JoinCurves', 'BreakCurves', 'SmoothCurves', 'ReverseCurves', 'MergeCurves', 'SeparateCurves',
    'RasterSelectAll', 'RasterDeselect', 'RasterReselect', 'RasterInvertSelection', 'FeatherRasterSelection', 'SmoothRasterSelection',
    'GrowShrinkRasterSelection', 'RasterSelectReds', 'RasterSelectGreens', 'RasterSelectBlues', 'RasterSelectShadows',
    'RasterSelectMidtones', 'RasterSelectHighlights', 'RasterSelectTransparent', 'RasterSelectOpaque', 'RasterEdgeDetect',
    'StartRecordingMacro', 'StopRecordingMacro', 'ReplayMacro']) {
    DocumentCommand[`create${f}`] = command(f);
  }

  const nodeModule = {};
  for (const stem of STEMS) {
    const parameters = () => strict(`${stem}Parameters`, PARAMETERS[stem]?.() ?? {});
    nodeModule[`${stem}Parameters`] = { create: parameters };
    nodeModule[`${stem}RasterNodeDefinition`] = strict(`${stem}RasterNodeDefinition`, {
      create: (given, space) => {
        if (stem === 'LevelsAdjustment') assert.equal(space, 'RGB');
        return { stem, parameters: given };
      },
      ...(stem !== 'InvertAdjustment' && {
        createDefault: doc => { assert.equal(doc, Document.current); return { stem, parameters: parameters() }; },
      }),
    });
    DocumentCommand[`createSet${stem}Parameters`] = command(stem, (s, p) => { s.nodes[0].parameters = p; });
  }

  const document = {
    selection: Selection.create(null, select === null ? [] : [spread.children[select]]),
    spreads: [spread, { isSpreadNode: true, handle: 'second' }], currentSpread: spread,
    layers: spread.children, colourProfile: { colourSpace: 'RGB' }, canUndo: true, canRedo: false, undoDescription: 'Move',
    executeCommand: (c, preview) => { assert.equal(preview, false); log.push(c); c.run(); },
    addNode: (definition, host) => {
      const parent = host ?? spread;
      const node = makeNode(parent, `${definition.stem}RasterNode`, { parameters: definition.parameters });
      parent.children.push(node);
      document.selection = Selection.create(null, node);
      log.push({ name: 'addNode', args: [definition, host] });
    },
  };
  for (const m of ['undo', 'redo', 'setVisible', 'setLineWeight', 'divideShapes', 'addMask', 'addEmptyMask', 'mergeVisible', 'mergeDown',
    'applyGroupTransform', 'rasterAutoLevels', 'rasterAutoContrast', 'rasterAutoColours', 'rasterAutoWhiteBalance',
    'setStrokeAlignment', 'setRasterSelectionFromObject', 'selectSubject', 'removeBackground', 'colourise', 'rasterMLDenoise',
    'rasterMotionBlurReduction']) {
    document[m] = (...args) => log.push({ name: m, args });
  }

  const Document = { current: strict('Document', document) };
  const modules = {
    '/document.js': { Document },
    '/commands.js': { DocumentCommand: strict('DocumentCommand', DocumentCommand), NodeChildType: enumOf('Main', 'Enclosure'), NodeMoveType: enumOf('Before', 'After', 'Inside'), RasterSelectionLogicalOperation: enumOf('New', 'Add', 'Subtract', 'Intersect') },
    '/geometry.js': { Transform }, '/selections.js': { Selection }, '/nodes.js': strict('nodes', nodeModule),
    'affinity:common': { BlendMode: strict('BlendMode', enumOf('Normal', 'Pigment', 'Darken', 'DarkerColour', 'Multiply', 'ColourBurn', 'LinearBurn',
      'Lighten', 'LighterColour', 'Screen', 'ColourDodge', 'Add', 'Overlay', 'SoftLight', 'HardLight', 'VividLight', 'PinLight', 'LinearLight',
      'HardMix', 'Difference', 'Exclusion', 'Subtract', 'Divide', 'Hue', 'Saturation', 'Luminosity', 'Colour', 'Average', 'Negation',
      'Reflect', 'Glow', 'ContrastInvert', 'Erase')) },
    '/linestyle.js': { StrokeAlignment: strict('StrokeAlignment', enumOf('Centre', 'Inside', 'Outside')) },
    'affinity:commands': {
      GroupTransformData: class {}, GroupTransformType: enumOf('None', 'Min', 'Mid', 'Max'),
      GroupTransformAnchor: enumOf('LogicalEdge', 'Spread', 'SpreadMargins', 'FirstSelected', 'LastSelected', 'Page', 'PageMargins'),
    },
    'affinity:dom': {
      NodeApi: { isSameNode: (a, b) => a === b, getVisibilityInterface: n => n, getEditabilityInterface: n => n },
      VisibilityInterfaceApi: { getGlobalOpacity: n => n.state.opacity }, EditabilityInterfaceApi: { isEditable: n => n.state.editable },
      LineStyleInterfaceApi: { fromNode: n => n, getCurrentLineStyleDescriptor: n => n },
    },
    'affinity:linestyles': { LineStyleDescriptorApi: { getLineStyle: n => n }, LineStyleApi: { getWeight: n => n.state.weight } },
  };

  return {
    log, document, Document, spread, Selection,
    run(name, ticks = null) {
      let output;
      const context = { require: m => modules[m] ?? assert.fail(`no module ${m}`), console: { log: line => { output = line; } } };
      vm.runInNewContext(`${library}\nrun(${JSON.stringify(name)}, ${JSON.stringify(ticks)});`, context);
      assert.ok(output.startsWith('@@logi@@'));
      return JSON.parse(output.slice('@@logi@@'.length));
    },
  };
}

const catalog = read('../src/Affinity/Catalog.cs');
const [dialSection, commandSection] = catalog.split('IReadOnlyList<AffinityAction> Commands');
const ids = text => [...text.matchAll(/new\("(\w+)"/g)].map(m => m[1]);
const withoutReset = [...catalog.match(/HashSet<String> \{(.*?)\}/)[1].matchAll(/"(\w+)"/g)].map(m => m[1]);

for (const id of ids(commandSection)) {
  test(`button ${id} works`, () => {
    const app = affinity({ layers: 3, select: 1 });
    assert.deepEqual(app.run(id), { value: null });
  });
}

for (const id of ids(dialSection)) {
  test(`dial ${id} turns both ways and resets`, () => {
    const app = affinity({ layers: 3, select: 1 });
    assert.equal(app.run(id, 2).error, undefined);
    assert.equal(app.run(id, -3).error, undefined);
    if (!withoutReset.includes(id)) assert.equal(app.run(id, 'reset').error, undefined);
  });
}

test('explains a missing document or selection', () => {
  assert.deepEqual(affinity({ select: null }).run('opacity', 1), { error: 'Select a layer first.' });
  const app = affinity();
  app.Document.current = null;
  assert.deepEqual(app.run('group'), { error: 'Open a document first.' });
});

test('opacity steps in whole percents and stops at the ends', () => {
  const app = affinity();
  assert.equal(app.run('opacity', -7).value, '93%');
  assert.equal(app.run('opacity', 500).value, '100%');
  assert.equal(app.run('opacity', -500).value, '0%');
});

test('adjustment dials share one layer per adjustment and keep its other values', () => {
  const app = affinity();
  const layer = app.document.selection.firstNode;
  assert.equal(app.run('brightness', 10).value, '+10%');
  assert.equal(app.run('contrast', -5).value, '-5%');
  assert.equal(app.run('exposure', 2).value, '+0.10');
  assert.equal(app.run('brightness', 10).value, '+20%');

  assert.deepEqual(layer.children.map(n => n.constructor.name), ['BrightnessContrastAdjustmentRasterNode', 'ExposureAdjustmentRasterNode']);
  assert.deepEqual({ ...layer.children[0].parameters }, { brightness: 0.2, contrast: -0.05, isLinear: false });
});

test('resetting an adjustment that is not there does not add one', () => {
  const app = affinity();
  assert.equal(app.run('exposure', 'reset').value, '0.00');
  assert.equal(app.log.length, 0);
});

test('with nothing selected, adjustments go on top of the document and are reused', () => {
  const app = affinity({ select: null });
  app.run('exposure', 1);
  app.document.selection = app.Selection.create(null, []);
  assert.equal(app.run('exposure', 1).value, '+0.10');
  assert.equal(app.spread.children.length, 2);
});

test('rotate and scale keep the centre of the selection in place', () => {
  const app = affinity();
  for (const [dial, ticks] of [['rotate', 30], ['scale', 5]]) {
    app.run(dial, ticks);
    const [x, y] = app.log.at(-1).args[1].at(60, 45);
    assert.ok(Math.abs(x - 60) < 1e-9 && Math.abs(y - 45) < 1e-9);
  }
});

test('layer dial moves up the panel when turned right and stops at the top', () => {
  const app = affinity({ layers: 3, select: 0 });
  app.run('selectLayer', 1);
  assert.equal(app.document.selection.firstNode, app.spread.children[1]);
  app.run('selectLayer', 9);
  assert.equal(app.document.selection.firstNode, app.spread.children[2]);
});

test('bring to front goes past every layer above, and does nothing at the top', () => {
  const app = affinity({ layers: 4, select: 1 });
  app.run('bringToFront');
  assert.equal(app.log.at(-1).args[1], app.spread.children[3]);
  const top = affinity({ layers: 4, select: 3 });
  top.run('bringToFront');
  assert.equal(top.log.length, 0);
});

test('page buttons stop at the first and last page', () => {
  const app = affinity();
  app.run('previousPage');
  assert.equal(app.log.length, 0);
  app.run('nextPage');
  assert.equal(app.document.currentSpread.handle, 'second');
  assert.equal(app.run('page', 5).value, '2 / 2');
});

test('added layers go on the selected layer, and beside a selected adjustment', () => {
  const app = affinity();
  const layer = app.document.selection.firstNode;
  app.run('adjustCurves');
  app.run('filterTwirl');
  assert.deepEqual(layer.children.map(n => n.constructor.name), ['CurvesAdjustmentRasterNode', 'TwirlFilterRasterNode']);
});

test('photo tools want exactly one layer', () => {
  const app = affinity({ layers: 2 });
  app.document.selection = app.Selection.create(null, app.spread.children);
  assert.deepEqual(app.run('removeBackground'), { error: 'Select just one layer.' });
});

test('a new vignette or sharpen layer starts with values that show', () => {
  const app = affinity();
  app.run('vignette', -4);
  app.run('sharpen', 4);
  const [vignette, sharpen] = app.document.layers[0].children;
  assert.deepEqual({ ...vignette.parameters }, { exposure: -0.2, hardness: 0.5, shape: 1, scale: 1 });
  assert.deepEqual({ ...sharpen.parameters }, { radius: 2, threshold: 0, factor: 0.2 });
});
