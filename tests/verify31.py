import json,sys
from pathlib import Path
def read(p):return json.loads(Path(p).read_bytes())
v=read('server/SPT_Data/database/templates/items.json')
def check(tag):
 d=read(tag+'-items.audit')
 p=read(tag+'-presets.audit')
 guns=[i for i,t in d.items() if i not in v and t['_props'].get('weapClass') and t['_props'].get('Slots')]
 print(tag,len(d),len(p),len(guns))
 assert len(guns)==29
 def norm(x):
  ids={r['_id']:k for k,r in enumerate(x['_items'])}
  assert len(ids)==len(x['_items']) and ids[x['_parent']]==0
  return [(r['_tpl'],ids.get(r.get('parentId')),r.get('slotId')) for r in x['_items']]
 results={}
 for i in guns:
  x,=[x for x in p.values() if x.get('_encyclopedia')==i and x['_items'][0]['_tpl']==i]
  rows=results[i]=norm(x)
  for k,(j,parent,s) in enumerate(rows):
   assert k==0 or parent is not None
   props=d[j]['_props']
   assert not set(props.get('ConflictingItems') or [])&{z[0] for z in rows}
   links=[(s,t) for t,n,s in rows if n==k]
   m=dict(links)
   assert len(links)==len(m)
   for slot in props.get('Slots') or []:
    key=slot['_name']
    assert not slot.get('_required') or key in m
    if key in m:
     target=m.pop(key)
     assert any(target in f['Filter'] and target not in (f.get('ExcludedFilter') or []) for f in slot['_props']['filters'])
   assert not m
 return d,results
from collections import Counter
tag=sys.argv[1]
qa=tag=='live31'
a,x=check('dry31' if qa else 'baseline')
b,y=check(tag)
assert a.keys()==b.keys() and x==y
def actions(tag,mode):
 log=Path(tag+'.auditlog').read_text(encoding='utf-8-sig').splitlines()
 assert not any(s.startswith(('STOP','observer warning')) for s in log)
 rows=[tuple(line.split()[1:]) for line in log if line.startswith(mode+' ')]
 assert len(rows)==len(set(rows))>0
 return set(rows)
expected=actions(tag,'added')
if qa:assert actions('dry31','would-add')==expected
edges={(i,k) for i,n,k in expected if n=='conflict'}
slots=expected-{(i,'conflict',k) for i,k in edges}
def flt(db,i,n):
 s,=[s for s in db[i]['_props']['Slots'] if s['_name']==n]
 f,=s['_props']['filters']
 return f['Filter']
for i,n,k in slots:
 assert k not in flt(a,i,n) and flt(b,i,n).count(k)==1
 assert i not in v or k not in v
 for h,p in [(i,k),(k,i)]:
  assert not {p,b[p]['_parent']}.intersection(b[h]['_props'].get('ConflictingItems') or [])
for i,n in {(i,n) for i,n,k in slots}:
 old=flt(a,i,n);new=flt(b,i,n)
 assert new[:len(old)]==old and set(new[len(old):])=={k for h,s,k in slots if h==i and s==n}
 old[:]=new
for i in {i for i,k in edges}:
 old=a[i]['_props'].get('ConflictingItems') or []
 new=b[i]['_props']['ConflictingItems']
 assert set(new)==set(old)|{k for h,k in edges if h==i} and len(new)==len(set(new))
 assert not set(old)&{k for h,k in edges if h==i}
 a[i]['_props']['ConflictingItems']=new
for i in a:
 if a[i]==b[i]:continue
 for db in (a,b):
  for key in ('Slots','Grids'):
   for s in db[i]['_props'].get(key) or []:s.pop('_id',None)
 assert a[i]==b[i],i
def check_combo(ids):
 assert not any(i in ids and k in ids for i,k in edges)
presets=read(tag+'-presets.audit')
for p in presets.values():check_combo({item['_tpl'] for item in p['_items']})
print('PASS',len(slots),'links',len(edges),'conflicts',len({i for i,n,k in slots}),'hosts',Counter((i in v,k in v) for i,n,k in slots))
if qa:
 root='fafafafafafafafafafafa'
 ash='5cdaa99dd7f00c002412d0b2'
 for suffix in ['01','05']:
  for h in (ash,root+'10','69376a83355605dac5ccf570'):
   assert (h,'mod_foregrip',root+suffix) in slots
  assert (root+suffix,'62e7e7bbe6da9612f743f1e0') in edges
 assert (root+'10','mod_foregrip','64806bdd26c80811d408d37a') in slots
 assert (ash,'mod_foregrip',root+'03') not in slots
 assert not any(k in (root+'02',root+'04') for i,n,k in slots)
 print('fixture PASS')
else:
 assert not any(i.startswith('fafafafafafafafafafafa') for i in b)
 assert actions('final201','added')<=slots
 print('removal + 2.0.1 PASS')

