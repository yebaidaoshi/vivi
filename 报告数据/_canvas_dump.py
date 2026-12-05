# -*- coding: utf-8 -*-
"""Dump Canvas / CanvasScaler / RectTransform data from a Unity scene YAML."""
import re, sys, json

DOC_RE = re.compile(r'^--- !u!(\d+) &(-?\d+)(.*)$', re.M)
SCALER_CLASS = 142  # CanvasScaler? actually 223=Canvas, RectTransform=224
CLASS = {223: 'Canvas', 224: 'RectTransform', 222: 'CanvasRenderer'}


def split_docs(text):
    ms = list(DOC_RE.finditer(text))
    for i, m in enumerate(ms):
        s = m.start()
        e = ms[i + 1].start() if i + 1 < len(ms) else len(text)
        yield int(m.group(1)), m.group(2), text[s:e]


def get(doc, key):
    m = re.search(r'^\s*%s:\s*(.+?)\s*$' % re.escape(key), doc, re.M)
    return m.group(1) if m else None


def nums(doc, key):
    line = get(doc, key)
    if not line:
        return None
    return [float(x) for x in re.findall(r'-?\d+(?:\.\d+)?', line)]


def fileid(doc, key):
    line = get(doc, key)
    if not line:
        return None
    m = re.search(r'fileID:\s*(-?\d+)', line)
    return m.group(1) if m else None


def dump(path):
    text = open(path, 'r', encoding='utf-8', errors='replace').read()
    names, tr, canv, scal = {}, {}, {}, {}
    for cls, fid, doc in split_docs(text):
        if cls == 1:
            n = get(doc, 'm_Name')
            names[fid] = (n or '').strip('"')
        elif cls == 224:
            tr[fid] = dict(go=fileid(doc, 'm_GameObject'), father=fileid(doc, 'm_Father'),
                           pos=nums(doc, 'm_AnchoredPosition') or [0, 0],
                           size=nums(doc, 'm_SizeDelta') or [0, 0],
                           anchorMin=nums(doc, 'm_AnchorMin') or [0, 0],
                           anchorMax=nums(doc, 'm_AnchorMax') or [0, 0],
                           pivot=nums(doc, 'm_Pivot') or [0, 0],
                           scale=nums(doc, 'm_LocalScale') or [1, 1])
        elif cls == 223:
            canv[fid] = dict(go=fileid(doc, 'm_GameObject'),
                             renderMode=get(doc, 'm_RenderMode'),
                             order=get(doc, 'm_SortingOrder'))
        elif cls == 114 and 'm_UiScaleMode:' in doc:
            go = fileid(doc, 'm_GameObject')
            scal[go] = dict(mode=get(doc, 'm_UiScaleMode'),
                            ref=nums(doc, 'm_ReferenceResolution'),
                            matchW=get(doc, 'm_MatchWidthOrHeight'),
                            pixelPerfect=get(doc, 'm_PixelPerfect'),
                            refPPU=get(doc, 'm_ReferencePixelsPerUnit'))
    tr_of_go = {v['go']: k for k, v in tr.items() if v['go']}
    out = []
    for cid, c in canv.items():
        go = c['go']
        t = tr.get(tr_of_go.get(go))
        kids = []
        if t:
            for rid, rt in tr.items():
                if rt['father'] == tr_of_go.get(go):
                    kids.append(dict(name=names.get(rt['go'], ''),
                                     anchored=rt['pos'], size=rt['size'],
                                     amin=rt['anchorMin'], amax=rt['anchorMax'],
                                     pivot=rt['pivot'], scale=rt['scale']))
        out.append(dict(canvas=names.get(go, ''), sortingOrder=c['order'],
                        renderMode=c['renderMode'], scaler=scal.get(go),
                        children=kids))
    return out


if __name__ == '__main__':
    for c in dump(sys.argv[1]):
        print('CANVAS', c['canvas'], 'order=', c['sortingOrder'], 'renderMode=', c['renderMode'])
        print('  scaler', c['scaler'])
        for k in c['children']:
            print('   -', k)
