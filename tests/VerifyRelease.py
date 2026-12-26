"""Test the built .NET Framework parser without launching any application. Requires pythonnet."""
from pathlib import Path
import hashlib, json, sys
from pythonnet import load
load("netfx")
import clr
from System import Array, Object, FormatException, Environment
from System.Reflection import Assembly, BindingFlags, TargetInvocationException

def verify(v):
    path = Path(__file__).resolve().parents[1] / "scratch"
    asm = Assembly.LoadFile(str(path / "VineDock.new.exe"))
    parser = asm.GetType("VineDock.OnlineUpdate",True).GetMethod("ParseRelease",BindingFlags.Public | BindingFlags.Static)
    src = "https://api.github.com/repos/putaojun-boom/VineDock/releases/latest"
    filename = "VineDockSetup-"+v+".exe"
    sha = hashlib.sha256((path/filename).read_bytes()).hexdigest()
    url = "https://github.com/putaojun-boom/VineDock/releases/download/v"+v+"/"+filename
    good = dict(name=filename,browser_download_url=url,digest="sha256:"+sha)
    def parse(files):
        packet = json.dumps(dict(tag_name="v"+v,assets=files))
        return parser.Invoke(None,Array[Object]([packet,src]))
    other = dict(name="VineUninstall-"+v+".exe",browser_download_url="https://example.org/other")
    old = dict(name="VineDockSetup-0.1.exe",browser_download_url="https://example.org/old")
    for bad in (other, old, dict(good,browser_download_url=other["browser_download_url"]),
                dict(good,digest="sha256:0000"),dict(good,browser_download_url=url.replace("https:","http:"))):
        try:
            parse([bad])
        except TargetInvocationException as err:
            if isinstance(err.InnerException, FormatException):
                continue
            raise
        raise ValueError("Invalid release accepted")
    info = parse([other, old, good])
    if info.Url != url or info.Sha256.lower() != sha or info.Version != v:
        raise ValueError("Wrong installer selected")
    print("PASS: GitHub asset selection and five invalid metadata cases on .NET Framework",Environment.Version)

if __name__ == "__main__":
    verify(sys.argv[1])
