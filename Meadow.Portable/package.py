"""Build and verify Meadow from an isolated copy of the checked-in source."""
import argparse, csv, hashlib, json, os, re, shutil, subprocess, sys, tempfile, zipfile
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
NAME = 'PalCalc-Meadow-9.6'
parser = argparse.ArgumentParser()
parser.add_argument('--out',type=Path,default=ROOT/'output')
parser.add_argument('--windows-checks',action='store_true',help='Run WPF tests and packaged smoke checks on Windows')
opts = parser.parse_args()
out = opts.out.resolve()
out.mkdir(exist_ok=True,parents=True)
if opts.windows_checks and os.name != 'nt':
    raise SystemExit('The WPF and launcher checks require Windows.')
if any((out/f).exists() for f in [NAME+'.zip',NAME+'.zip.sha256','Meadow-9.6-Source.zip']):
    raise SystemExit('Select a new output directory to preserve the previous build.')

def expect(ok,label):
    if not ok:
        raise RuntimeError(label)

def digest(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()

def pack(src,file,prefix):
    # Use a consistent order and timestamps. Logs, commit IDs and test times can vary.
    with zipfile.ZipFile(file,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as bundle:
        for path in sorted(p for p in src.rglob('*') if p.is_file()):
            key=prefix+'/'+path.relative_to(src).as_posix()
            info=zipfile.ZipInfo(key,(2026,12,27,0,0,0))
            info.external_attr=0o100644<<16
            info.create_system=3
            bundle.writestr(info,path.read_bytes(),compress_type=zipfile.ZIP_DEFLATED,compresslevel=6)
    with zipfile.ZipFile(file) as z:
        expect(z.testzip() is None,'CRC failure in '+file.name)
        expect(len(z.namelist())==len(set(x.casefold() for x in z.namelist())),'Windows path collision')

def run(*argv,cwd=None,timeout=900):
    print('>',*argv,flush=True)
    completed=subprocess.run(argv,cwd=cwd or src,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,
        encoding='utf-8',errors='replace',timeout=timeout,env=env)
    if completed.returncode:
        print(completed.stdout[-6000:],flush=True)
        raise RuntimeError('Failed with exit code '+str(completed.returncode))
    return completed.stdout

def sdk(action,project,config='Release',*flags):
    return run('dotnet',action,project,'-m:1','-c',config,'--nologo',*flags)

def test(name):
    project='PalCalc.'+name+'.Tests'
    params=['--logger','trx;LogFileName='+name+'.trx','--results-directory',str(tmp/'tests')]
    if name=='UI':
        params.append('-p:Platform=x64')
    sdk('test',project+'/'+project+'.csproj','Release_NoBundle' if name=='UI' else 'Release',*params)
    trx=ET.parse(tmp/'tests'/(name+'.trx'))
    results=trx.findall('.//{*}UnitTestResult')
    expect(results and all(t.attrib['outcome']=='Passed' for t in results),name+' tests did not all pass')
    checks.append(f'{name} tests passed    {len(results)}')
    testRows.extend((name,t.attrib['testName'],t.attrib['outcome']) for t in results)

def components():
    names={p.relative_to(dist).as_posix() for p in dist.rglob('*') if p.suffix.lower() in ('.exe','.dll')}
    with (portable/'Components.csv').open(encoding='utf-8-sig') as handle:
        rows=list(csv.reader(handle))
    reference={row[0] for row in rows[1:]}
    expect(names==reference,f'Binary manifest difference {names^reference}')
    with (reports/'Component-inventory.csv').open('w',encoding='utf-8-sig',newline='') as handle:
        writer=csv.writer(handle)
        writer.writerow(rows[0][:-1]+['SHA-256'])
        for row in rows[1:]:
            actual=digest(dist/row[0])
            if row[-1]:
                expect(row[-1]==actual,'Upstream binary changed. Review '+row[0])
            writer.writerow(row[:-1]+[actual])
    checks.append(f'Windows binaries inventoried    {len(names)}')

def source():
    # This list deliberately excludes installed profiles, bin/obj, staging and local settings.
    listing=(ROOT/'Meadow.Portable'/'SourceFiles.txt').read_text(encoding='utf8').splitlines()
    for name in listing:
        file=ROOT/name
        expect(file.is_file() and file.resolve().is_relative_to(ROOT) and not file.is_symlink(),'Source entry '+name)
        expect('..' not in Path(name).parts and not Path(name).is_absolute(),'Relative paths only')
        dest=src/name
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(file,dest)
    pack(src,dist/'Source.zip','Meadow-src')
    checks.append(f'Source files in isolated checkout    {len(listing)}')
    checks.append('Source.zip SHA-256    '+digest(dist/'Source.zip'))

def verify_reports():
    def rows(name):
        with (reports/name).open(encoding='utf-8-sig') as handle:
            yield from csv.DictReader(handle)
    groups={}
    for r in rows('Combat-builds.csv'):
        k=(r['Encounter'],r['Phase'],r['Priority'],r['Fruits allowed'])
        ids,ranks=groups.setdefault(k,(set(),[]))
        expect(r['Game ID'] not in ids,'Duplicate combat species')
        ids.add(r['Game ID'])
        if r['Rank']:
            ranks.append(int(r['Rank']))
        expect(not (r['Deployment']=='Not deployable in tower' and r['Rank']),'Invalid tower entry')
    expect(len(groups)==360 and all(len(ids)==301 and ranks==list(range(1,len(ranks)+1)) for ids,ranks in groups.values()),'Combat coverage')
    expect(sum(1 for _ in rows('Worker-rankings.csv'))==763,'Worker coverage')
    expect(sum(1 for _ in rows('partner-sweep.csv'))==72,'Partner coverage')
    checks.append('Independent rank checks passed    360 combat groups, 763 worker rows, 72 partner scenarios')

def smoke(directory):
    try:
        run(str(directory/'Meadow.exe'),'--smoke',cwd=directory,timeout=145)
    except (RuntimeError, subprocess.TimeoutExpired):
        # Only read the isolated test build's diagnostic log before cleanup.
        diagnostic=directory/'App'/'meadow.log'
        if diagnostic.is_file():
            print(diagnostic.read_text(encoding='utf-8-sig',errors='replace')[-4000:],flush=True)
        raise

def stage_app(location,qa=False):
    flags=['-r','win-x64','--self-contained','true','-p:Platform=x64','-o',str(location)]
    if qa:
        flags.append('-p:MeadowQA=true')
    sdk('publish','PalCalc.UI/PalCalc.UI.csproj','Release_NoBundle',*flags)
    for f in location.rglob('*'):
        if f.suffix.lower()=='.pdb' or f.name in ('AdonisUI.xml','AdonisUI.ClassicTheme.xml'):
            f.unlink()
    (location/'PalCalc.UI.exe').rename(location/'Meadow.exe')
    # The SDK host is bound to this assembly, irrespective of the executable's filename.
    expect(b'PalCalc.UI.dll' in (location/'Meadow.exe').read_bytes(),'Incorrect apphost target')
    for name in ['pali.jpg','wori.jpg']:
        shutil.copyfile(portable/'Data'/name,location/name)
    run(sys.executable,str(portable/'MakeAtlas.py'),str(location/'Fieldbook.meadow'))
    with zipfile.ZipFile(location/'Fieldbook.meadow') as z:
        manifest=json.loads(z.read('manifest.json'))
        expect(len(manifest['Hashes'])==7 and all(hashlib.sha256(z.read(k)).hexdigest()==h.lower() for k,h in manifest['Hashes'].items()),'Fieldbook')
    for name in ['Meadow.exe','PalCalc.UI.dll','PalCalc.Model.dll','PalCalc.Solver.dll','PalCalc.SaveReader.dll',
                 'PalCalc.UI.runtimeconfig.json','PalCalc.UI.deps.json','libooz.dll','pali.jpg','wori.jpg','Fieldbook.meadow']:
        expect((location/name).stat().st_size>0,'Missing '+name)

env=dict(os.environ,DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1',UseSharedCompilation='false',MSBUILDDISABLENODEREUSE='1')
env.pop('MEADOW_FIXTURE',None)
with tempfile.TemporaryDirectory(prefix='m96-') as folder:
    tmp=Path(folder)
    src=tmp/'Meadow-src'
    portable=src/'Meadow.Portable'
    dist=tmp/NAME
    app=dist/'App'
    reports=dist/'Reports'
    reports.mkdir(parents=True)
    checks=['Meadow 9.6    /    Build verification','']
    revision=env.get('GITHUB_SHA')
    if revision and re.fullmatch('[a-f0-9]{40}',revision):
        checks.append('GitHub commit    '+revision)
        project=env.get('GITHUB_REPOSITORY','')
        job=env.get('GITHUB_RUN_ID','')
        attempt=env.get('GITHUB_RUN_ATTEMPT','')
        if re.fullmatch(r'[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+',project) and job.isdecimal() and attempt.isdecimal():
            repo='https://github.com/'+project
            checks.extend(['Source    '+repo+'/tree/'+revision,
                           'Build    '+repo+'/actions/runs/'+job+'/attempts/'+attempt])
    checks.extend(['Based on PalCalc v1.23.2 by Tyler Camp and contributors.',
                   'See CREDITS.txt for contributors and LICENSE.txt for license terms.',''])
    source()
    version=run('dotnet','--version').strip()
    checks.append('.NET SDK    '+version)
    testRows=[('Project','Test','Outcome')]
    for name in ['Model','Solver']:
        test(name)
    sdk('build','Meadow.Launcher/Meadow.Launcher.csproj')
    for name in ['Meadow.exe','Meadow.exe.config']:
        shutil.copyfile(src/'Meadow.Launcher/bin/Release/net48'/name,dist/name)
    stage_app(app)
    for name in ['CREDITS.txt','LICENSE.txt','REFERENCES.txt']:
        shutil.copyfile(src/name,dist/name)
    shutil.copyfile(portable/'Release.txt',dist/'README.txt')
    shutil.copytree(src/'Notices',dist/'Notices')
    components()
    sdk('build','Meadow.Audit/Meadow.Audit.csproj','Release','-p:AppDir='+str(app))
    audit=src/'Meadow.Audit/bin/Release/net10.0/Meadow.Audit.dll'
    stability=run('dotnet',str(audit),'--stability',str(reports),str(app),str(portable/'Data'))
    expect('regression run complete' in stability,'Incomplete stability tests')
    (reports/'Stability.txt').write_text(stability,encoding='utf-8')
    full=run('dotnet',str(audit),str(reports))
    expect('109,865 builds' in full and '39 encounter profiles' in full,'Incomplete full benchmark')
    (reports/'Full-audit.txt').write_text(full.replace(str(tmp),'<build>'),encoding='utf-8')
    verify_reports()
    if opts.windows_checks:
        test('UI')
        qa=tmp/'qa'
        qa.mkdir()
        shutil.copyfile(dist/'Meadow.exe',qa/'Meadow.exe')
        shutil.copyfile(dist/'Meadow.exe.config',qa/'Meadow.exe.config')
        for name in ['CREDITS.txt','LICENSE.txt','REFERENCES.txt']:
            shutil.copyfile(dist/name,qa/name)
        shutil.copytree(dist/'Notices',qa/'Notices')
        stage_app(qa/'App',True)
        smoke(qa)
        checks.append('Windows UI suite and offline diagnostic build passed.')
    else:
        checks.append('Windows WPF runtime, packaged launch and offline interactive checks pending.')
    checks.append('Live world imports, native decompression, GPU and gameplay calibration require separate testing.')
    (dist/'Test-results.txt').write_text('\n'.join(checks)+'\n',encoding='utf-8')
    with (reports/'Test-cases.csv').open('w',newline='',encoding='utf-8-sig') as handle:
        csv.writer(handle).writerows(testRows)
    files=sorted(f for f in dist.rglob('*') if f.is_file())
    (dist/'SHA256SUMS.txt').write_text(''.join(f'{digest(f)}  {f.relative_to(dist).as_posix()}\n' for f in files),encoding='utf-8')
    archive=tmp/(NAME+'.zip')
    pack(dist,archive,NAME)
    with zipfile.ZipFile(archive) as z:
        z.extractall(tmp/'check')
    checked=tmp/'check'/NAME
    for f in files:
        expect(digest(checked/f.relative_to(dist))==digest(f),'Extraction changed '+f.name)
    if opts.windows_checks:
        smoke(checked)
    else:
        sdk('build','PalCalc.UI.Tests/PalCalc.UI.Tests.csproj','Release_NoBundle','-p:Platform=x64')
    shutil.copyfile(archive,out/archive.name)
    shutil.copyfile(dist/'Source.zip',out/'Meadow-9.6-Source.zip')
    (out/(archive.name+'.sha256')).write_text(digest(archive)+'  '+archive.name+'\n',encoding='utf-8')
    print('\n'.join(checks))
    print('Verified',archive.name,digest(archive))
