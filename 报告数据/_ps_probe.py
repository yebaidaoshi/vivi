import re,sys
sys.path.insert(0,r"D:\HE\unity\Git\GITUHUB\vivi\报告数据")
from _gen_props_prefab import load,f
docs=load(r"D:\unity\unityxiangmu\scene\Assets\_Original\Scenes\__RealScenes\BeachForestnew.unity")
names={fid:f(b,"m_Name") for fid,(c,b) in docs.items() if c=="1"}
for go,nm in names.items():
    if nm!="Butterfly (1)": continue
    for c in re.findall(r"component: \{fileID: (-?\d+)\}",docs[go][1]):
        if c not in docs: continue
        cl,b=docs[c]
        if cl=="198":  # ParticleSystem
            keys=["numTilesX","numTilesY","animation","frameOverTime","startSize","startLifetime","startSpeed","maxNumParticles","rateOverTime","shapeType","m_Enabled"]
            for k in keys:
                m=re.search(r"^\s+"+k+r": (.*)$",b,re.M)
                if m: print("PS %-16s %s"%(k,m.group(1)[:60]))
        if cl=="199":
            m=re.search(r"- \{fileID: \d+, guid: ([0-9a-f]{32}), type: 2\}",b)
            print("PSR material guid:", m.group(1) if m else "?")
            print("PSR order:", f(b,"m_SortingOrder"))
