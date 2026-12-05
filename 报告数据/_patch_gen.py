import re
p = "_gen_props_final.py"
s = open(p, encoding="utf-8").read()
# ensure metas for the 5 frames
s = s.replace("""    guids = {}
    for _, png, *_ in ENTRIES:""",
"""    guids = {}
    frame_guids = []
    for i in range(5):
        key = 'Butterfly_%d' % i
        guids[key] = ensure_meta(key)
        frame_guids.append(guids[key])
    for _, png, *_ in ENTRIES:""")
# butterfly sprite uses frame 0
s = s.replace("('Butterfly_A', 'Butterfly', 209.04, -1.77, 1.5, 5, True),", "('Butterfly_A', 'Butterfly_0', 209.04, -1.77, 2.0, 5, True),")
s = s.replace("('Butterfly_B', 'Butterfly', 220.03, 0.0, 1.5, 5, True),", "('Butterfly_B', 'Butterfly_0', 220.03, 0.0, 2.0, 5, True),")
# script fields
old = """                    '  flapSpeed: 14', '  flapAmount: 0.45',
                    '  swaySpeed: 0.9', '  swayRadius: 3', '  riseAmount: 1.2']"""
new = """                    '  frames:'] + ['  - {fileID: 21300000, guid: %s, type: 3}' % g for g in frame_guids] + [
                    '  fps: 12', '  swaySpeed: 0.7', '  swayRadius: 3', '  riseAmount: 1.2']"""
s = s.replace(old, new)
open(p, "w", encoding="utf-8", newline="\n").write(s)
print("patched generator")
