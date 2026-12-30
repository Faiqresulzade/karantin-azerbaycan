import numpy as np, json, glob
for f in glob.glob('npz/*.npz'):
    d=np.load(f); m=json.loads(str(d['meta']))
    for i,o in enumerate(m['objs']): o['min']=d[f'v{i}'].min(0).tolist(); o['max']=d[f'v{i}'].max(0).tolist()
    open(f[:-3]+'json','w').write(json.dumps(m))
