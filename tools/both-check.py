import hashlib,json,os,subprocess,sys
p,c=sys.argv[1:]
def e(i): v="0.1.1" if i=="glimmerfx" else "0.1.0"; f=f"{p}/{i}-{v}.kiln"; return dict(id=i,version=v,path=f,archiveSha256=hashlib.sha256(open(f,"rb").read()).hexdigest())
for mode in("server","client","hosted"):
    for ids in(["glimmerfx","glimmerfx-contract-user"],["glimmerfx","glimmerfx-user"],["glimmerfx","glimmerfx-contract-user","glimmerfx-user"]):
        r=subprocess.run(["dotnet",c],input=json.dumps(dict(format=1,mode=mode,order=ids,files=[e(i) for i in ids])),text=True,capture_output=True)
        try: ok=json.loads(r.stdout).get("accepted")
        except ValueError: ok=None
        print("PASS" if ok else "FAIL","checker",mode,ids,"" if ok else (r.stdout+r.stderr).strip()[:600])
