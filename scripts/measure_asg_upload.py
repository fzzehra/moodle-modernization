"""Run one explicit Integration subset using scripts/measure.py and its archive schema."""
import argparse, json, sys, time
from datetime import datetime,timezone
from pathlib import Path
from xml.etree import ElementTree
sys.path.insert(0,str(Path.cwd()/'scripts'))
import measure as m
scopes={
'FILE':{'Application':['Files/UploadValidation.cs'],'Api':['Files/DraftEndpoints.cs'],'Infrastructure':['Files/DraftUploadService.cs']},
'ASG':{'Application':['Assignments/AssignmentService.cs','Assignments/Contracts.cs'],'Api':['AssignmentEndpoints.cs'],'Infrastructure':sorted(p.relative_to(m.ROOT/'src/Moodle.Infrastructure').as_posix() for p in (m.ROOT/'src/Moodle.Infrastructure/Assignments').glob('*.cs'))}}
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('module',choices=scopes)
parser.add_argument('layer',choices=['Application','Api','Infrastructure'])
args=parser.parse_args()
args.mode='both'
project=m.ROOT/'tests/Moodle.IntegrationTests/Moodle.IntegrationTests.csproj'
assembly='Moodle.'+args.layer
selected=scopes[args.module][args.layer]
test_filter='FullyQualifiedName~FileUploadV2Tests' if args.module=='FILE' else 'FullyQualifiedName~AssignmentApiTests'
run=datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%S%fZ')
out=m.ROOT/'coverage/scoped'/args.module/args.layer/run
out.mkdir(parents=True)
print(out,flush=True)
summary=dict(schemaVersion=1,module=args.module,commit=m.command('git','rev-parse','HEAD'),runUtc=run,dirty=bool(m.command('git','status','--porcelain')),sdk=m.command('dotnet','--version'),stryker=json.loads((m.ROOT/'.config/dotnet-tools.json').read_text(encoding='utf-8-sig'))['tools']['dotnet-stryker']['version'],coverlet=ElementTree.parse(project).find(".//PackageReference[@Include='coverlet.collector']").attrib['Version'],sourceProject=assembly+'.csproj',testProject=project.relative_to(m.ROOT).as_posix(),files=selected,mode=args.mode,smoke=False,testFilter=test_filter,mutation=None,coverage=None,status='incomplete')
start=time.monotonic()
try:
 m.measure(args,project,assembly,selected,test_filter,out,summary)
 if summary['coverage'].get('ambiguousBranchLines') or not summary['mutation'] or summary['mutation']['scorePct'] is None:
  raise ValueError('Incomplete metrics')
 summary['status']='completed'
finally:
 summary['durationSeconds']=round(time.monotonic()-start,3)
 m.save(out/'summary.json',summary)
print(summary['mutation'])
