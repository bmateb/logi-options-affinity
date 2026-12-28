// Runs inside Affinity. The plugin sends this file followed by a call to run(name, ticks).
// It answers with one logged line: a marker, then {"value": ...} or {"error": "..."}.
'use strict';

const MARKER = '@@logi@@';

const { Document } = require('/document.js');
const { DocumentCommand, NodeChildType, NodeMoveType } = require('/commands.js');
const { Transform } = require('/geometry.js');
const { Selection } = require('/selections.js');
const { BlendMode } = require('affinity:common');
const nodes = require('/nodes.js');
const { NodeApi, VisibilityInterfaceApi, EditabilityInterfaceApi, LineStyleInterfaceApi } = require('affinity:dom');
const { LineStyleApi, LineStyleDescriptorApi } = require('affinity:linestyles');

// ---- Shared helpers -------------------------------------------------------------------------------

// Problems the user can fix. Anything else that goes wrong is reported as it came.
function fail(message) {
  const error = new Error(message);
  error.isForUser = true;
  throw error;
}

function currentDocument() {
  return Document.current || fail('Open a document first.');
}

function selectedNodes(doc) {
  const selected = [...doc.selection.nodes];
  return selected.length ? selected : fail('Select a layer first.');
}

const readOpacity = node => VisibilityInterfaceApi.getGlobalOpacity(NodeApi.getVisibilityInterface(node.handle));
const readEditable = node => EditabilityInterfaceApi.isEditable(NodeApi.getEditabilityInterface(node.handle));
const readStrokeWidth = node => LineStyleApi.getWeight(
  LineStyleDescriptorApi.getLineStyle(LineStyleInterfaceApi.getCurrentLineStyleDescriptor(LineStyleInterfaceApi.fromNode(node.handle))));

function apply(doc, command) {
  doc.executeCommand(command, false);
}

const clamp = (value, min, max) => Math.min(max, Math.max(min, value));
const percent = value => `${Math.round(value * 100)}%`;
const signedPercent = value => `${value > 0 ? '+' : ''}${Math.round(value * 100)}%`;
const degrees = value => `${Math.round(value * 180 / Math.PI)}°`;

// Lands on multiples of the step, so repeated turns do not collect rounding errors.
const stepped = (value, ticks, step, min, max) => clamp(Math.round((value + ticks * step) / step) * step, min, max);

function selectionBox(doc) {
  const boxes = selectedNodes(doc).map(node => node.spreadBaseBox);
  const left = Math.min(...boxes.map(b => b.x));
  const top = Math.min(...boxes.map(b => b.y));
  const right = Math.max(...boxes.map(b => b.x + b.width));
  const bottom = Math.max(...boxes.map(b => b.y + b.height));
  return { centreX: (left + right) / 2, centreY: (top + bottom) / 2 };
}

function transformAroundCentre(transform) {
  const doc = currentDocument();
  const { centreX, centreY } = selectionBox(doc);
  const around = Transform.createTranslate(centreX, centreY)
    .multiply(transform)
    .multiply(Transform.createTranslate(-centreX, -centreY));
  apply(doc, DocumentCommand.createTransform(doc.selection, around));
}

function move(x, y) {
  const doc = currentDocument();
  selectedNodes(doc);
  apply(doc, DocumentCommand.createTransform(doc.selection, Transform.createTranslate(x, y)));
}

// Runs a DocumentCommand factory that only needs the selection.
const onSelection = factory => () => {
  const doc = currentDocument();
  selectedNodes(doc);
  apply(doc, DocumentCommand[factory](doc.selection));
};

// Runs a DocumentCommand factory with fixed arguments and no selection.
const onDocument = (factory, ...args) => () => apply(currentDocument(), DocumentCommand[factory](...args));

// ---- Adjustment and live filter layers ------------------------------------------------------------

// A stem is a full name such as "ExposureAdjustment" or "ClarityFilter".
const isAdjustment = (node, stem) => node.constructor.name === `${stem}RasterNode`;
const isAnyAdjustment = node => /(Adjustment|Filter)RasterNode$/.test(node.constructor.name);

// The adjustment a dial should edit: the selected one, else one on the selected layer (or beside the
// selected adjustment), else, with nothing selected, the topmost one in the document.
function findAdjustment(doc, stem) {
  const selected = doc.selection.firstNode;
  if (!selected) {
    return { existing: [...doc.layers].reverse().find(node => isAdjustment(node, stem)), host: null };
  }
  if (isAdjustment(selected, stem)) {
    return { existing: selected, host: null };
  }

  let host = selected;
  if (isAnyAdjustment(selected)) {
    host = selected.parent && !selected.parent.isSpreadNode ? selected.parent : null;
  }
  const candidates = host ? [...host.children] : [...doc.layers];
  return { existing: candidates.reverse().find(node => isAdjustment(node, stem)), host };
}

// Simple adjustments and all of their fields.
const FIELDS = {
  ExposureAdjustment: ['exposure'],
  BrightnessContrastAdjustment: ['brightness', 'contrast', 'isLinear'],
  ShadowsHighlightsAdjustment: ['shadows', 'highlights'],
  WhiteBalanceAdjustment: ['whiteBalance', 'tint'],
  VibranceAdjustment: ['vibrance', 'saturation'],
  GaussianBlurFilter: ['radius'],
  ClarityFilter: ['strength'],
  UnsharpMaskFilter: ['radius', 'factor', 'threshold'],
  VignetteFilter: ['exposure', 'hardness', 'shape', 'scale'],
  AddNoiseFilter: ['intensity', 'noiseType', 'isMonochromatic'],
};

// Values a new layer needs before its dial has a visible effect.
const STARTING_VALUES = {
  UnsharpMaskFilter: { radius: 2 },
  VignetteFilter: { hardness: 0.5, shape: 1, scale: 1 },
};

// Parameters to edit. The SDK has no way to clone them, so simple ones are copied field by field; Levels
// and HSL also hold per-channel settings, and are edited as Affinity returns them so none get lost.
function editableParameters(stem, existing) {
  if (existing && !FIELDS[stem]) {
    return existing.parameters;
  }
  const parameters = nodes[`${stem}Parameters`].create();
  if (existing) {
    const current = existing.parameters;
    for (const key of FIELDS[stem]) parameters[key] = current[key];
  } else {
    for (const [key, value] of Object.entries(STARTING_VALUES[stem] || {})) parameters[key] = value;
  }
  return parameters;
}

function adjustmentDial({ stem, field, step, min, max, format = signedPercent, neutral = 0 }) {
  const write = (doc, choose) => {
    const { existing, host } = findAdjustment(doc, stem);
    const parameters = editableParameters(stem, existing);
    const target = field(parameters);
    const value = choose(target.object[target.key]);
    target.object[target.key] = value;

    if (existing) {
      apply(doc, DocumentCommand[`createSet${stem}Parameters`](Selection.create(doc, existing), parameters));
    } else {
      const definition = nodes[`${stem}RasterNodeDefinition`];
      const created = stem === 'LevelsAdjustment' ? definition.create(parameters, doc.colourProfile.colourSpace) : definition.create(parameters);
      doc.addNode(created, host, NodeChildType.Main);
    }
    return format(value);
  };

  return {
    turn: ticks => write(currentDocument(), value => stepped(value, ticks, step, min, max)),
    reset: () => {
      const doc = currentDocument();
      return findAdjustment(doc, stem).existing ? write(doc, () => neutral) : format(neutral);
    },
  };
}

// Adds an adjustment or live filter with Affinity's own starting values, to be edited in Affinity.
const addLayer = stem => () => {
  const doc = currentDocument();
  const definition = nodes[`${stem}RasterNodeDefinition`];
  const selected = doc.selection.firstNode;
  // On top of a selected adjustment means beside it, not inside it.
  const host = selected && isAnyAdjustment(selected) ? (selected.parent && !selected.parent.isSpreadNode ? selected.parent : null) : selected;
  const created = stem === 'InvertAdjustment' ? definition.create() : definition.createDefault(doc);
  doc.addNode(created, host || null, NodeChildType.Main);
};

const own = key => parameters => ({ object: parameters, key });
const simple = (stem, key, min = -1, max = 1) => adjustmentDial({ stem, field: own(key), step: 0.01, min, max });

// ---- Dials ----------------------------------------------------------------------------------------

function setOpacity(value) {
  const doc = currentDocument();
  selectedNodes(doc);
  apply(doc, DocumentCommand.createSetOpacity(doc.selection, value));
  return percent(value);
}

function setStrokeWidth(choose) {
  const doc = currentDocument();
  const node = selectedNodes(doc).find(n => n.isVectorNode || n.isTextNode) || fail('Select a shape, curve or text first.');
  const value = choose(readStrokeWidth(node));
  doc.setLineWeight(value, doc.selection);
  return String(Number(value.toFixed(1)));
}

const blendModes = BlendMode.keys.filter(key => key !== 'Erase');

function setBlendMode(choose) {
  const doc = currentDocument();
  const current = blendModes.findIndex(key => BlendMode[key] === selectedNodes(doc)[0].blendMode);
  const name = blendModes[clamp(choose(Math.max(current, 0)), 0, blendModes.length - 1)];
  apply(doc, DocumentCommand.createSetBlendMode(doc.selection, BlendMode[name]));
  return name.replace(/([a-z])([A-Z])/g, '$1 $2');
}

const dials = {
  opacity: {
    turn: ticks => setOpacity(stepped(readOpacity(selectedNodes(currentDocument())[0]), ticks, 0.01, 0, 1)),
    reset: () => setOpacity(1),
  },
  blendMode: {
    turn: ticks => setBlendMode(index => index + ticks),
    reset: () => setBlendMode(() => blendModes.indexOf('Normal')),
  },
  strokeWidth: {
    turn: ticks => setStrokeWidth(value => stepped(value, ticks, 0.5, 0, 1000)),
    reset: () => setStrokeWidth(() => 1),
  },
  moveX: { turn: ticks => move(ticks, 0) },
  moveY: { turn: ticks => move(0, ticks) },
  rotate: { turn: ticks => transformAroundCentre(Transform.createRotate(ticks * Math.PI / 180)) },
  scale: {
    turn: ticks => {
      const factor = Math.pow(1.01, ticks);
      transformAroundCentre(Transform.createScale(factor, factor));
    },
  },
  selectLayer: {
    turn: ticks => {
      const doc = currentDocument();
      let node = doc.selection.firstNode;
      if (!node) {
        node = [...doc.layers].pop() || fail('This document has no layers.');
      } else {
        for (let i = 0; i < Math.abs(ticks); i++) {
          // Siblings run from back to front, and turning right moves up the Layers panel.
          node = (ticks > 0 ? node.nextSibling : node.previousSibling) || node;
        }
      }
      doc.selection = Selection.create(doc, node);
      return node.userDescription || node.description || 'Layer';
    },
  },
  history: {
    turn: ticks => {
      const doc = currentDocument();
      for (let i = 0; i < Math.abs(ticks); i++) {
        if (ticks < 0 && doc.canUndo) doc.undo();
        if (ticks > 0 && doc.canRedo) doc.redo();
      }
      return doc.undoDescription || 'Start';
    },
  },

  exposure: adjustmentDial({
    stem: 'ExposureAdjustment', field: own('exposure'), step: 0.05, min: -20, max: 20,
    format: value => `${value > 0 ? '+' : ''}${value.toFixed(2)}`,
  }),
  brightness: simple('BrightnessContrastAdjustment', 'brightness'),
  contrast: simple('BrightnessContrastAdjustment', 'contrast'),
  shadows: simple('ShadowsHighlightsAdjustment', 'shadows', -2, 2),
  highlights: simple('ShadowsHighlightsAdjustment', 'highlights', -2, 2),
  temperature: simple('WhiteBalanceAdjustment', 'whiteBalance'),
  tint: simple('WhiteBalanceAdjustment', 'tint'),
  vibrance: simple('VibranceAdjustment', 'vibrance'),
  saturation: simple('VibranceAdjustment', 'saturation'),
  hue: adjustmentDial({
    stem: 'HSLShiftAdjustment', field: p => ({ object: p.masterParameters, key: 'hueShift' }),
    step: Math.PI / 180, min: -Math.PI, max: Math.PI, format: degrees,
  }),
  levelsBlack: adjustmentDial({
    stem: 'LevelsAdjustment', field: p => ({ object: p.masterParameters, key: 'blackLevel' }), step: 0.01, min: 0, max: 1, format: percent,
  }),
  levelsWhite: adjustmentDial({
    stem: 'LevelsAdjustment', field: p => ({ object: p.masterParameters, key: 'whiteLevel' }), step: 0.01, min: 0, max: 1, format: percent, neutral: 1,
  }),
  levelsGamma: adjustmentDial({
    stem: 'LevelsAdjustment', field: p => ({ object: p.masterParameters, key: 'gamma' }), step: 0.01, min: 0.01, max: 2,
    format: value => value.toFixed(2), neutral: 1,
  }),

  gaussianBlur: adjustmentDial({
    stem: 'GaussianBlurFilter', field: own('radius'), step: 0.5, min: 0, max: 1024, format: value => `${value.toFixed(1)} px`,
  }),
  clarity: simple('ClarityFilter', 'strength'),
  sharpen: adjustmentDial({ stem: 'UnsharpMaskFilter', field: own('factor'), step: 0.05, min: 0, max: 4, format: value => value.toFixed(2) }),
  vignette: adjustmentDial({ stem: 'VignetteFilter', field: own('exposure'), step: 0.05, min: -4, max: 4, format: value => value.toFixed(2) }),
  noise: adjustmentDial({ stem: 'AddNoiseFilter', field: own('intensity'), step: 0.01, min: 0, max: 1, format: percent }),

  growSelection: {
    turn: ticks => {
      apply(currentDocument(), DocumentCommand.createGrowShrinkRasterSelection(ticks, true));
      return `${ticks > 0 ? '+' : ''}${ticks} px`;
    },
  },
  page: { turn: ticks => goToSpread(index => index + ticks) },
};

function goToSpread(choose) {
  const doc = currentDocument();
  const spreads = [...doc.spreads];
  const current = spreads.findIndex(spread => NodeApi.isSameNode(spread.handle, doc.currentSpread.handle));
  const index = clamp(choose(Math.max(current, 0)), 0, spreads.length - 1);
  if (index !== current) apply(doc, DocumentCommand.createSetCurrentSpread(spreads[index]));
  return `${index + 1} / ${spreads.length}`;
}

// ---- Buttons --------------------------------------------------------------------------------------

// Moves the selected layers one step up or down among their neighbours.
function reorder(forward) {
  const doc = currentDocument();
  const node = selectedNodes(doc)[0];
  const neighbour = forward ? node.nextSibling : node.previousSibling;
  if (neighbour) {
    const where = forward ? NodeMoveType.After : NodeMoveType.Before;
    apply(doc, DocumentCommand.createMoveNodes(doc.selection, neighbour, where, NodeChildType.Main));
  }
}

// Moves the selected layers in front of or behind all their neighbours.
function moveToEnd(front) {
  const doc = currentDocument();
  let end = selectedNodes(doc)[0];
  const next = node => (front ? node.nextSibling : node.previousSibling);
  if (!next(end)) return;
  while (next(end)) end = next(end);
  apply(doc, DocumentCommand.createMoveNodes(doc.selection, end, front ? NodeMoveType.After : NodeMoveType.Before, NodeChildType.Main));
}

function align(horizontal, vertical) {
  const { GroupTransformData, GroupTransformType, GroupTransformAnchor } = require('affinity:commands');
  const doc = currentDocument();
  const count = selectedNodes(doc).length;
  const axis = type => {
    if (!type) return null;
    const data = new GroupTransformData();
    data.type = GroupTransformType[type];
    // One layer can only be aligned to the page; several are aligned to each other.
    data.anchor = count > 1 ? GroupTransformAnchor.LogicalEdge : GroupTransformAnchor.Page;
    return data;
  };
  doc.applyGroupTransform(axis(horizontal), axis(vertical), doc.selection);
}

const rasterAuto = method => () => {
  const doc = currentDocument();
  doc[method](Selection.create(doc, selectedNodes(doc)[0]));
};

const setBlend = name => () => {
  const doc = currentDocument();
  selectedNodes(doc);
  apply(doc, DocumentCommand.createSetBlendMode(doc.selection, BlendMode[name]));
};

const strokeAlignment = name => () => {
  const { StrokeAlignment } = require('/linestyle.js');
  const doc = currentDocument();
  selectedNodes(doc);
  doc.setStrokeAlignment(StrokeAlignment[name], doc.selection);
};

// Runs a Document method on the first selected layer.
const onLayer = (method, ...args) => () => {
  const doc = currentDocument();
  doc[method](Selection.create(doc, selectedNodes(doc)[0]), ...args);
};

// Canva's photo tools find the layer themselves, and need exactly one.
const photoTool = method => () => {
  const doc = currentDocument();
  if (selectedNodes(doc).length > 1) fail('Select just one layer.');
  doc[method]();
};

const ADJUSTMENTS = ['Levels', 'Curves', 'Exposure', 'BrightnessContrast', 'ShadowsHighlights', 'HSLShift', 'Vibrance', 'WhiteBalance',
  'ColourBalance', 'SelectiveColour', 'BlackAndWhite', 'Recolour', 'SplitToning', 'Posterise', 'Threshold', 'Invert', 'Normals',
  'ToneCompression', 'ToneStretch'];
const FILTERS = ['GaussianBlur', 'BoxBlur', 'MotionBlur', 'RadialBlur', 'LensBlur', 'FieldBlur', 'DepthOfField', 'BilateralBlur',
  'MedianBlur', 'MaximumBlur', 'MinimumBlur', 'DiffuseGlow', 'Bloom', 'UnsharpMask', 'Clarity', 'HighPass', 'Denoise', 'AddNoise',
  'Diffuse', 'DustAndScratch', 'Defringe', 'Ripple', 'Twirl', 'Spherical', 'PinchPunch', 'Pixelate', 'Halftone', 'Voronoi', 'Vignette',
  'ShadowsHighlights'];
const BLEND_MODES = ['Normal', 'Darken', 'Multiply', 'ColourBurn', 'LinearBurn', 'Lighten', 'Screen', 'ColourDodge', 'Add', 'Overlay',
  'SoftLight', 'HardLight', 'VividLight', 'LinearLight', 'PinLight', 'HardMix', 'Difference', 'Exclusion', 'Hue', 'Saturation', 'Colour',
  'Luminosity', 'Pigment'];

const commands = {
  ...Object.fromEntries(ADJUSTMENTS.map(name => [`adjust${name}`, addLayer(`${name}Adjustment`)])),
  ...Object.fromEntries(FILTERS.map(name => [`filter${name}`, addLayer(`${name}Filter`)])),
  ...Object.fromEntries(BLEND_MODES.map(name => [`blend${name}`, setBlend(name)])),

  undo: () => { const doc = currentDocument(); if (doc.canUndo) doc.undo(); },
  redo: () => { const doc = currentDocument(); if (doc.canRedo) doc.redo(); },
  snapshot: () => {
    const doc = currentDocument();
    apply(doc, DocumentCommand.createAddDocumentSnapshot(`Console ${new Date().toLocaleTimeString()}`));
  },

  duplicate: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    apply(doc, DocumentCommand.createTransform(doc.selection, new Transform(), { duplicateNodes: true }));
  },
  group: onSelection('createGroupNodes'),
  ungroup: onSelection('createUngroupNodes'),
  toggleVisible: () => {
    const doc = currentDocument();
    const show = !selectedNodes(doc)[0].isVisible;
    doc.setVisible(show, doc.selection);
  },
  toggleLock: () => {
    const doc = currentDocument();
    const editable = !readEditable(selectedNodes(doc)[0]);
    apply(doc, DocumentCommand.createSetEditable(doc.selection, editable));
  },
  bringForward: () => reorder(true),
  sendBackward: () => reorder(false),
  mask: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    doc.addMask(doc.selection, false, NodeChildType.Enclosure);
  },
  emptyMask: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    doc.addEmptyMask(doc.selection, false, NodeChildType.Enclosure);
  },
  mergeVisible: () => currentDocument().mergeVisible(),
  mergeDown: () => currentDocument().mergeDown(),
  mergeSelected: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    apply(doc, DocumentCommand.createMergeSelected());
  },
  flatten: onDocument('createFlatten'),
  rasterise: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    apply(doc, DocumentCommand.createRasteriseObjects(doc.selection, false, false));
  },
  deleteLayer: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    // true: delete the layer itself, not just the pixels inside a pixel selection.
    apply(doc, DocumentCommand.createDeleteSelection(doc.selection, true));
  },
  selectAllLayers: onDocument('createSelectAll', false),
  showAll: onDocument('createShowAll'),
  unlockAll: onDocument('createUnlockAll'),
  ungroupAll: onSelection('createUngroupAllNodes'),
  bringToFront: () => moveToEnd(true),
  sendToBack: () => moveToEnd(false),

  flipHorizontal: () => transformAroundCentre(Transform.createScale(-1, 1)),
  flipVertical: () => transformAroundCentre(Transform.createScale(1, -1)),
  rotateLeft: () => transformAroundCentre(Transform.createRotate(-Math.PI / 2)),
  rotateRight: () => transformAroundCentre(Transform.createRotate(Math.PI / 2)),
  flipCanvasHorizontal: onDocument('createFlipCanvas', true),
  flipCanvasVertical: onDocument('createFlipCanvas', false),
  alignLeft: () => align('Min', null),
  alignCentre: () => align('Mid', null),
  alignRight: () => align('Max', null),
  alignTop: () => align(null, 'Min'),
  alignMiddle: () => align(null, 'Mid'),
  alignBottom: () => align(null, 'Max'),

  union: onSelection('createBoolOpUnion'),
  subtract: onSelection('createBoolOpSubtract'),
  intersect: onSelection('createBoolOpIntersect'),
  xor: onSelection('createBoolOpXor'),
  divide: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    doc.divideShapes(doc.selection, true);
  },
  convertToCurves: onSelection('createConvertToCurves'),
  joinCurves: () => {
    const doc = currentDocument();
    selectedNodes(doc);
    apply(doc, DocumentCommand.createJoinCurves(doc.selection, false));
  },
  breakCurves: onSelection('createBreakCurves'),
  smoothCurves: onSelection('createSmoothCurves'),
  reverseCurves: onSelection('createReverseCurves'),
  mergeCurves: onSelection('createMergeCurves'),
  separateCurves: onSelection('createSeparateCurves'),
  strokeInside: strokeAlignment('Inside'),
  strokeCentre: strokeAlignment('Centre'),
  strokeOutside: strokeAlignment('Outside'),

  pixelsAll: onDocument('createRasterSelectAll'),
  pixelsDeselect: onDocument('createRasterDeselect'),
  pixelsReselect: onDocument('createRasterReselect'),
  pixelsInvert: onDocument('createRasterInvertSelection'),
  pixelsFromLayer: () => {
    const { RasterSelectionLogicalOperation } = require('/commands.js');
    const doc = currentDocument();
    doc.setRasterSelectionFromObject(selectedNodes(doc)[0], false, RasterSelectionLogicalOperation.New);
  },
  pixelsFeather: onDocument('createFeatherRasterSelection', 5),
  pixelsSmooth: onDocument('createSmoothRasterSelection', 5),
  pixelsReds: onDocument('createRasterSelectReds'),
  pixelsGreens: onDocument('createRasterSelectGreens'),
  pixelsBlues: onDocument('createRasterSelectBlues'),
  pixelsShadows: onDocument('createRasterSelectShadows'),
  pixelsMidtones: onDocument('createRasterSelectMidtones'),
  pixelsHighlights: onDocument('createRasterSelectHighlights'),
  pixelsTransparent: onDocument('createRasterSelectTransparent'),
  pixelsOpaque: onDocument('createRasterSelectOpaque'),

  selectSubject: photoTool('selectSubject'),
  removeBackground: photoTool('removeBackground'),
  colourise: photoTool('colourise'),
  reduceNoise: onLayer('rasterMLDenoise', 0.5, 0.5),
  reduceShake: onLayer('rasterMotionBlurReduction', 0.5),
  edgeDetect: onSelection('createRasterEdgeDetect'),

  previousPage: () => { goToSpread(index => index - 1); },
  nextPage: () => { goToSpread(index => index + 1); },

  macroRecord: onDocument('createStartRecordingMacro'),
  macroStop: onDocument('createStopRecordingMacro'),
  macroPlay: onDocument('createReplayMacro'),

  autoLevels: rasterAuto('rasterAutoLevels'),
  autoContrast: rasterAuto('rasterAutoContrast'),
  autoColours: rasterAuto('rasterAutoColours'),
  autoWhiteBalance: rasterAuto('rasterAutoWhiteBalance'),
};

// ---- Entry point ----------------------------------------------------------------------------------

// ticks: a number turns a dial, 'reset' presses it, null runs a button.
function run(name, ticks) {
  let answer;
  try {
    const action = ticks === null ? commands[name] : ticks === 'reset' ? dials[name].reset : () => dials[name].turn(ticks);
    const value = action();
    answer = { value: typeof value === 'string' ? value : null };
  } catch (error) {
    answer = { error: error.isForUser ? error.message : `${name}: ${error.message || error}` };
  }
  console.log(MARKER + JSON.stringify(answer));
}
