"""Run UI checks via the Windows player with separate test-only profiles."""
import concurrent.futures, subprocess as sp, time, sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]
qa=root/'QA/Encore/Studio'
exe=root/'Build/Studio/ArmoniaWorldLight.exe'
session=root/'Library/EncoreRuns'/str(time.time_ns())
plans={'Demo':'-playback-check -encore-demo','Playback':'-playback-check','Small':'-playback-check','ShowDesk':'-show-desk','Ensemble':'-ensemble-cue','Executors':'-executor-keys','Rows':'-fixture-rows','Fixture':'-cuelab-fixtures','Programmer':'','Wash':'-wash-desk-check','Focus':'-focus-desk-check','Conductor':'-conductor-desk-check','Palette':'-palette-desk-check','Armonia':'-armonia-desk-check'}
def run(name,args=None):
    args=plans[name] if args is None else args
    w,h=(1280,720) if name=='Small' else (1920,1080)
    profile=session/('Ensemble' if name=='Resume' else name)
    folder=qa/name
    folder.mkdir(exist_ok=True,parents=True)
    report=folder/'StudioAcceptance.txt'
    if report.exists(): report.unlink()
    key=args if args.endswith('-desk-check') else '-programmer-desk-check'
    cmd=[str(exe),'-batchmode','-force-d3d11','-screen-width',str(w),'-screen-height',str(h),key,str(folder),str(profile),*(args.split() if key!=args else []),'-logFile',str(folder/'Player.log')]
    code=sp.run(cmd,cwd=str(exe.parent),creationflags=sp.CREATE_NO_WINDOW,timeout=120).returncode
    log=report.read_text(encoding='utf-8-sig') if report.exists() else ''
    ok=code==0 and log.startswith('PASS')
    print(name,code,'PASS' if ok else log[-660:],flush=True)
    if ok and name=='Ensemble': return run('Resume',args+' -ensemble-resume')
    return ok
if __name__=='__main__':
    with concurrent.futures.ThreadPoolExecutor(2) as pool:
        result=list(pool.map(run,sys.argv[1:] or list(plans)))
    sys.exit(0 if all(result) else 1)
