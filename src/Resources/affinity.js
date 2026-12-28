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

// ---- Adjustment layers ----------------------------------------------------------------------------

const isAdjustment = (node, stem) => node.constructor.name === `${stem}AdjustmentRasterNode`;
const isAnyAdjustment = node => /AdjustmentRasterNode$/.test(node.constructor.name);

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
  Exposure: ['exposure'],
  BrightnessContrast: ['brightness', 'contrast', 'isLinear'],
  ShadowsHighlights: ['shadows', 'highlights'],
  WhiteBalance: ['whiteBalance', 'tint'],
  Vibrance: ['vibrance', 'saturation'],
};

// Parameters to edit. The SDK has no way to clone them, so simple ones are copied field by field; Levels
// and HSL also hold per-channel settings, and are edited as Affinity returns them so none get lost.
function editableParameters(stem, existing) {
  if (existing && !FIELDS[stem]) {
    return existing.parameters;
  }
  const parameters = nodes[`${stem}AdjustmentParameters`].create();
  if (existing) {
    const current = existing.parameters;
    for (const key of FIELDS[stem]) parameters[key] = current[key];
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
      apply(doc, DocumentCommand[`createSet${stem}AdjustmentParameters`](Selection.create(doc, existing), parameters));
    } else {
      const definition = nodes[`${stem}AdjustmentRasterNodeDefinition`];
      const created = stem === 'Levels' ? definition.create(parameters, doc.colourProfile.colourSpace) : definition.create(parameters);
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
    stem: 'Exposure', field: own('exposure'), step: 0.05, min: -20, max: 20,
    format: value => `${value > 0 ? '+' : ''}${value.toFixed(2)}`,
  }),
  brightness: simple('BrightnessContrast', 'brightness'),
  contrast: simple('BrightnessContrast', 'contrast'),
  shadows: simple('ShadowsHighlights', 'shadows', -2, 2),
  highlights: simple('ShadowsHighlights', 'highlights', -2, 2),
  temperature: simple('WhiteBalance', 'whiteBalance'),
  tint: simple('WhiteBalance', 'tint'),
  vibrance: simple('Vibrance', 'vibrance'),
  saturation: simple('Vibrance', 'saturation'),
  hue: adjustmentDial({
    stem: 'HSLShift', field: p => ({ object: p.masterParameters, key: 'hueShift' }),
    step: Math.PI / 180, min: -Math.PI, max: Math.PI, format: degrees,
  }),
  levelsBlack: adjustmentDial({
    stem: 'Levels', field: p => ({ object: p.masterParameters, key: 'blackLevel' }), step: 0.01, min: 0, max: 1, format: percent,
  }),
  levelsWhite: adjustmentDial({
    stem: 'Levels', field: p => ({ object: p.masterParameters, key: 'whiteLevel' }), step: 0.01, min: 0, max: 1, format: percent, neutral: 1,
  }),
  levelsGamma: adjustmentDial({
    stem: 'Levels', field: p => ({ object: p.masterParameters, key: 'gamma' }), step: 0.01, min: 0.01, max: 2,
    format: value => value.toFixed(2), neutral: 1,
  }),
};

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

const commands = {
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

  flipHorizontal: () => transformAroundCentre(Transform.createScale(-1, 1)),
  flipVertical: () => transformAroundCentre(Transform.createScale(1, -1)),
  rotateLeft: () => transformAroundCentre(Transform.createRotate(-Math.PI / 2)),
  rotateRight: () => transformAroundCentre(Transform.createRotate(Math.PI / 2)),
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
