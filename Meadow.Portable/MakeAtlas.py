"""Build Meadow's local data pack. No network or save files required."""
from pathlib import Path
import sys,json,hashlib,zipfile,collections,re
d=Path(__file__).parent/'Data'
def read(n):return json.loads((d/(n+'.json')).read_text('utf-8-sig'))
base=read('../../PalCalc.Model/db')
sp=read('sp')
skills=read('skills')
loot=read('drops')
aliases={'ChickenPal_Gold':'Golden Chikipi','PlantSlime_Flower':'Flower Gumoss'}
species={p['codename'].lower():p for p in sp['species']}
pals={}
def human(s):return re.sub(r'([a-z])([A-Z])',r'\1 \2',s).replace('_',' ')
def drops(name):return list(dict.fromkeys('Skutlass Fillet' if t=='Skutlass Sashimi' else t for t in loot.get(name) or []))
for p in base['Pals']:
    key=p['InternalName']
    x=species.get(key.lower(),{})
    name=aliases.get(key,p['Name'])
    stats=x.get('stats',{})
    partner=x.get('partnerSkill') or {}
    moves=x.get('activeSkills',[])
    ident=str(p['Id']['PalDexNo'])+(x.get('zukanIndexSuffix') or ('B' if p['Id']['IsVariant'] else ''))
    detail={'Health':p['Hp'],'Attack':p['Attack'],'Defense':p['Defense'],'Stamina':p['Stamina'],'Work speed':p['CraftSpeed'],'Run':p['RunSpeed'],'Walk':p['WalkSpeed'],'Transport':p['TransportSpeed'],'Sprint':p['RideSprintSpeed'],'Size':p['Size'],'Hunger':str(p['FoodAmount'])+' / 10','Food capacity':p['MaxFullStomach'],'Nocturnal':'Yes' if p['Nocturnal'] else 'No','Breeding power':p['BreedingPower'],'Rarity':p['Rarity']}
    if p.get('MinWildLevel'):detail['Wild levels']=f"{p['MinWildLevel']} – {p['MaxWildLevel']}"
    jobs={human(k):v for k,v in p['WorkSuitability'].items() if v}
    pals[key.lower()]=dict(Id=key,Name=name,Number=ident,Group=' • '.join(x.get('elements',[])) or ('Neutral' if key=='ChickenPal_Gold' else 'Grass' if key=='PlantSlime_Flower' else 'Other'),Facts={k:str(v) for k,v in detail.items() if v!=None},Jobs=jobs,Partner=partner.get('title',''),Note=partner.get('description',''),Drops=drops(name),Moves=[f"Lv {a['level']}   {a['name']}" for a in moves],Traits=x.get('innatePassives',[]),Variant=[z['kind']+'  ·  '+z['name'] for z in x.get('variants',[])],Aliases=list(set() if not p['Name'] else [p['Name']]))
for k,x in species.items():
    if k in pals or not x.get('displayName') or not x.get('isInPaldeck'):continue
    pals[k]=dict(Id=x['codename'],Name=x['displayName'],Number=str(x['zukanIndex'])+(x.get('zukanIndexSuffix') or ''),Group=' • '.join(x['elements']),Facts={human(a):str(b) for a,b in x.get('stats',{}).items()},Jobs={a['label']:a['level'] for a in x['workSuitability']},Partner=(x.get('partnerSkill') or {}).get('title',''),Note=(x.get('partnerSkill') or {}).get('description',''),Drops=drops(x['displayName']))
elements={'Normal':'Neutral','Electricity':'Electric','Leaf':'Grass','Earth':'Ground'}
for p in pals.values():
    p['Group']=' • '.join(elements.get(t,t) for t in p['Group'].split(' • '))
    p['Facts']={k:v for k,v in p['Facts'].items() if v!='-1'}
    p['Note']=p['Note'].replace('|','')
    p['Variant']=[t for t in p.get('Variant',[]) if t!='boss  ·  BOSS_'+p['Id']]
for code,other in [('chickenpal_gold','chickenpal'),('plantslime_flower','plantslime')]:
    special,regular=pals[code],pals[other]
    special['Group']=regular['Group']
    special['Number']=regular['Number']+' (special)'
    special['Links']=[regular['Name']]
    regular['Links']=[special['Name']]
pals['chickenpal_gold'].update(Partner='Lucky Chikipi',Note='Assign this mutation to a Ranch for Golden Eggs. A regular Chikipi produces ordinary Eggs. Look for the gold model when checking a Radiant Mutated hatch.',Links=['Golden Egg','Chikipi','Eggs and unusual variants','Large Radiant Mutated Egg'])
pals['flowerdoll_fire']['Drops']=['Beautiful Flower','Flame Organ']
pals['elecsnail_ground']['Drops']=['Electric Organ','High Quality Pal Oil']
pals['plantslime_flower']['Drops']=pals['plantslime']['Drops']+['Beautiful Flower']
pals['chickenpal_gold']['Links'].extend(['Golden Egg','Golden Eggs and storage'])
pals['plantslime_flower'].update(Partner='Logging Assistance',Note='The flower marks a special Gumoss. Use the regular Gumoss page for its habitat areas. The flowers are not marked as separate encounters in the map data.')
pals['worldtreedragon'].update(Group='Elementless',Note='The End of the World side mission awards an Astralym Egg. Astralym has no element. Its transformed state changes its attacks.',Links=['Astralym Egg'])
trait={p['Name'].replace('’',"'").casefold():p for p in base['PassiveSkills'] if p['IsStandardPassiveSkill'] and p.get('Name')}
ability=[]
for k in ('active','passive'):
    for a in skills[k+'Skills']:
        v=[f"{human(key).title()}  {a[key]}" for key in ['element','power','cooldown','rank','minRange','maxRange'] if key in a]
        ref=trait.get(a['name'].replace('’',"'").casefold(),{}) if k=='passive' else {}
        note=ref.get('Description') or a.get('description') or ''
        ability.append(dict(Id=k+'-'+str(a['id']),Name=a['name'],Group=k.title()+' skill',Note=note+'\n\n'+'     '.join(v),Links=[i['displayName'] for i in a['pals'] if i.get('displayName')]))
for a in base['PassiveSkills']:
    if a['IsStandardPassiveSkill'] and a.get('Name') and a['Name'] not in {x['Name'] for x in ability}:
        ability.append(dict(Id='trait-'+a['InternalName'],Name=a['Name'],Group='Passive skill',Note=(a.get('Description') or '')+f"\nRank  {a['Rank']}"))
items={}
for g in read('items')['groups']:
    for v in g['variants']:
        id=v['codename']
        fact={human(k).capitalize():str(n) for k,n in (v.get('stats') or {}).items() if n!=None}
        if 'Sell' in fact:fact['Base value']=fact.pop('Sell')
        fact.update({'Weight':str(g.get('weight','—')),'Stack limit':str(g.get('maxStack','—'))})
        items[id]=dict(Id=id,Name=v.get('name') or g['displayName'],Group=human(g['category']).title(),Note=v.get('description') or g.get('description') or '',Rarity=v['rarity'],Facts=fact)
items['Egg_Gold'].update(Links=['Golden Chikipi','Ranch','Golden Eggs and storage'])
items['Egg_Gold']['Note']+=' Ranch product of Golden Chikipi. Merchant payout can differ from the base value.'
canonical={k.lower():k for k in items}
def item(i,n):
    i=canonical.setdefault(i.lower(),i)
    if i not in items:items[i]=dict(Id=i,Name=n,Group='Recipe reference',Note='Recorded in a recipe without an item card.')
    return i
recipes=[]
for r in read('rec')['recipes']:
    i=item(r['productId'],human(r['productId']))
    materials=collections.Counter()
    for t in r['materials']:
        materials[item(t['codename'],t['displayName'])]+=t['count']
    stations=[a['displayName'] for a in r['stations']]
    # The export assigns a generic bench to some machine recipes.
    special={'Flour':'Mill','CopperIngot':'Furnace','IronIngot':'Improved Furnace','StealIngot':'Electric Furnace','StainlessSteel':'Gigantic Furnace','Plastic':'Electric Furnace','Charcoal':'Furnace','SkyislandIngot':'Ancient Furnace','Fiber':'Crusher','Pal_crystal_S':'Crusher','PalUpgradeStone':'Crusher','PalUpgradeStone2':'Crusher','PalUpgradeStone3':'Crusher','PalUpgradeStone4':'Crusher'}
    if i in special:stations=[special[i]]
    recipe=dict(Id=i,Qty=r['productCount'],Cost=materials,At=stations,Work=r.get('workAmount') or 0)
    if recipe not in recipes:recipes.append(recipe)
token={n:amount for amount,names in enumerate(['','Scoot Hawk Turncoat Crash Siren Jade Lasso Ego Dart Fumble','Grill Dyna_and_Mite Brick Phantom Whisper Flare Aloha Whip Shadow','Skim Quill Whisk Clint Nimble Urchin','Dazzle Billy Gnaw Pinch Mimic Cache','Ram']) for n in names.split()}
def zone(z):
    code=z['layerId'][4:];name=z['name'].split(' (')[0]
    p=pals.get(code)
    return dict(Id=z['id'],Kind='Habitats',Name=p['Name'] if p else name,World=z['mapId'],X=z['x'],Y=z['y'],Radius=z['radius'],Note=z['name'].split(' (')[-1].rstrip(')'),Pal=code)
places=[]
for z in read('poi'):
    layer=z['layerId'];n=z['name']
    name=human(layer).title().replace('Npc','NPC')
    pk=re.sub('^(boss_|raid_)','',z.get('palId','').lower())
    places.append(dict(Id=z['id'],Kind=name,Name=n,World=z['mapId'],X=z['x'],Y=z['y'],Z=z.get('z') or None,Note=z.get('notes') or '',Pal=pk,Level=z.get('level') or 0,Tokens=token[n.replace(' ','_')] if layer=='bounty_targets' else 0))
places.extend(map(zone,read('zone64')))
# Only apply species-wide time rules to ordinary habitat points. A mixed
# location is left unknown so the user can record an observed schedule.
schedule=read('Windows')
lootref=read('Chests')
groups=lootref['groups']
for v in items.values():
    if v['Name'] in lootref['items']:
        v['Chests']=[groups[i] for i in lootref['items'][v['Name']]]
def pools(p):
    key=p['Id'].split('_C_UAID')[0].split('Spawner_Treasure_')[-1]
    if 'Oilrig' in key:
        east=(p['Y']-158000)/459
        if east<0:return [23]
        return ([20] if key.endswith('_Goal') else [19]) if east<350 else ([22] if key.endswith('_Goal') else [21,22])
    return {'WorldTree':[14],'Element_Desert':[16],'Element_Forest':[15],'Element_Sakurajima':[17],'Element_SkyIsland':[18],
        'Sakurajima1':[10],'SkyIsland_01':[13],'Darkisland01':[11,12],'Volcano_Grade_02':[8,9],
        'SnowyMountain_01':[6,7],'desert_01':[4,5],'Forest_Grade_01':[2,3],'Forest_Grade_03':[2,3],
        'Grass_Grade_01':[0,1],'Grass_Grade_02':[0,1]}.get(key,[])
for pt in places:
    name=pt['Name']
    if pt['Kind']=='Habitats':
        pt['Window']=2 if name in schedule['dark'] else 0 if name in schedule['mixed'] else 3
    if pt['Kind']=='Alpha Pals' and name in ('Alpha Lyleen Noct','Alpha Splatterina'):pt['Window']=2
    if pt['Kind']=='Chest':
        pt['Tables']=[groups[i] for i in pools(pt)]
        if pt['Tables']:pt['Note']='Regional loot candidates   ·   '+' / '.join(pt['Tables'])
# An ID is also a local bookmark key. Preserve duplicate source records in order.
seen=collections.Counter()
for pt in places:
    k=pt['Id'];seen[k]+=1
    if seen[k]>1:pt['Id']+='~'+str(seen[k])
strategy=read('Strategy')
keys=read('ProgressKeys')
for m in strategy['Progress']:
    if m['Group'] not in ('Technology','Side quests','Story'):continue
    ident=m['Name']+('|' + m['Hint'].split('  ')[0] if m['Group']=='Technology' else '')
    if ident in keys:m['SaveId']=keys[ident]
result={'pals':list(pals.values()),'items':list(items.values()),'recipes':recipes,'locations':places,'skills':ability,'guides':read('guide'),'strategy':strategy}
pack=Path(sys.argv[1]) if len(sys.argv)>1 else d.parent/'Fieldbook.meadow'
pack.parent.mkdir(exist_ok=True,parents=True)
with zipfile.ZipFile(pack,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    def put(name,data):
        entry=zipfile.ZipInfo(name,(2026,12,27,0,0,0))
        entry.create_system=3
        entry.external_attr=0o100644<<16
        z.writestr(entry,data,compress_type=zipfile.ZIP_DEFLATED,compresslevel=6)
    hashes={}
    for k,v in result.items():
        x=json.dumps(v,ensure_ascii=False,separators=(',',':')).encode()
        assert k in ('strategy','recipes') or len({a['Id'].lower() for a in v})==len(v),k
        hashes[k+'.json']=hashlib.sha256(x).hexdigest()
        put(k+'.json',x)
        print(k,len(v))
    put('manifest.json',json.dumps(dict(Schema=1,Release='2026.12.23.2',Game=sp['gameVersion'],ReferenceDate=sp['extractedAt'],Hashes=hashes)))

