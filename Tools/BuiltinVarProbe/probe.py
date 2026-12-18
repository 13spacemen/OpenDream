#!/usr/bin/env python3
"""
Probes what DM allows doing with each built-in type's vars, in BYOND or in OpenDream.

For every type in TYPES and every var name that any of them has (from BYOND's reference, BYOND's runtime `vars`
lists and DMStandard), it generates small DM projects and records:

  Compile time (a project per type, with an error or not on each probe's lines):
    read           proc/p(T/X) return X.v
    write          proc/p(T/X) X.v = null
    redefine_sub   /T/sub  var/v
    redefine_own   /T      var/v
    override_sub   /T/sub  v = null
    override_own   /T      v = null
  Runtime (one project, on a fresh instance per probe):
    in_vars        ("v" in X.vars)
    rt_read        X:v, as a short description of the value
    rt_write       X:v = <the value read, or null>

Usage:
  probe.py byond --out byond.json [--byond-bin DIR]
  probe.py opendream --out od.json [--od-bin DIR]
  probe.py compare byond.json od.json [--report report.md]
  probe.py check byond.json od.json [--allow allowed.txt] [--report report.md]

`byond` and `opendream` write the full result; `compare` lists every probe whose outcome differs. `check` fails
if OpenDream differs from BYOND anywhere allowed.txt doesn't explain, or if a line of it no longer applies.
"""

import argparse
import html
import json
import os
import random
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import compare  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
DMSTANDARD = REPO / "DMCompiler" / "DMStandard"

# (path, DM expression creating a runtime instance or None to skip runtime probes)
# The expressions may use T, the turf at 1,1,1, and run in the probe's proc
TYPES = [
    ("/datum", "new /datum"),
    ("/atom", "new /atom"),
    ("/atom/movable", "new /atom/movable"),
    ("/obj", "new /obj"),
    ("/mob", "new /mob"),
    ("/turf", "T"),
    ("/area", "new /area"),
    ("/image", "new /image"),
    ("/mutable_appearance", "new /mutable_appearance"),
    ("/dm_filter", None),  # Runtime probes are per filter type, see FILTER_TYPES
    ("/icon", "new /icon"),
    ("/sound", "new /sound"),
    ("/matrix", "matrix()"),
    ("/regex", "regex(\"a\")"),
    ("/database", "new /database"),
    ("/database/query", "new /database/query"),
    ("/exception", "new /exception(\"x\")"),
    ("/generator", "generator(\"num\", 0, 1)"),
    ("/particles", "new /particles"),
    ("/savefile", "new /savefile"),
    ("/client", None),  # Needs a connected client
    ("/world", "world"),
    ("/list", "list(1)"),
    ("/alist", "alist()"),
    ("/callee", "callee"),  # The probe proc's own
    ("/vector", "vector(1, 2)"),
    ("/pixloc", "pixloc(1, 1, 1)"),
]

FILTER_TYPES = ["alpha", "angular_blur", "bloom", "blur", "color", "displace", "drop_shadow", "layer",
                "motion_blur", "outline", "radial_blur", "rays", "ripple", "wave"]

COMPILE_OPS = ["read", "write", "redefine_sub", "redefine_own", "override_sub", "override_own"]

# Values tried in an override (`v = <value>` on a subtype), to learn which ones BYOND accepts. Op "set=<label>".
OVERRIDE_VALUES = {
    "0": "0", "1": "1", "2": "2", "-1": "-1", "0.5": "0.5", "101": "101", "255": "255", "256": "256",
    "100000": "100000", "text": "\"a\"", "path": "/datum", "list": "list()", "icon": "'probe.dmi'",
}
RUNTIME_OPS = ["in_vars", "rt_read", "rt_write"]


def runtime_types():
    """(key, creation expression) for every runtime probe target"""
    for path, new in TYPES:
        if new is not None:
            yield path, new
    for f in FILTER_TYPES:
        yield f"/dm_filter{{{f}}}", f"filter(type=\"{f}\")"


def tag(key):
    return re.sub(r"[^A-Za-z0-9]+", "_", key).strip("_")


# ---------------------------------------------------------------- names

def dmstandard_vars():
    """Type-level var names declared anywhere in DMStandard"""
    names = set()
    for path in DMSTANDARD.rglob("*.dm"):
        in_var_block = in_proc = False
        for raw in path.read_text(encoding="utf-8-sig").splitlines():
            line = raw.split("//")[0].rstrip()
            if not line.strip():
                continue
            indent = len(line) - len(line.lstrip("\t"))
            body = line.strip()
            if indent == 0:
                in_var_block = False
                in_proc = "(" in body  # A global proc: its body's vars are locals
                m = re.match(r"^/?[\w/]*?/var/(?:[\w]+/)*(\w+)", body)  # /type/var/name
                if m:
                    names.add(m.group(1))
                continue
            if in_proc:
                continue
            if indent == 1:
                in_var_block = body == "var"
                m = re.match(r"^var/(?:[\w]+/)*(\w+)", body)
                if m:
                    names.add(m.group(1))
            elif indent == 2 and in_var_block:
                m = re.match(r"^(?:[\w]+/)*(\w+)", body)
                if m:
                    names.add(m.group(1))
    return names


def reference_vars(byond_dir):
    """Var names in BYOND's reference, by its /type/var/name anchors"""
    info = Path(byond_dir).parent / "help" / "ref" / "info.html"
    if not info.exists():
        return set()
    text = info.read_text(encoding="latin-1")
    names = set()
    for m in re.finditer(r'name="?(/[a-z_/]+)/var/(\w+)', text):
        if m.group(1) not in ("/proc", "/verb"):
            names.add(m.group(2))
    return names


# ---------------------------------------------------------------- compile probes

class Source:
    """Lines of a DM file, remembering which probe each line belongs to"""

    def __init__(self):
        self.lines = []
        self.owner = {}  # 1-based line -> probe id

    def add(self, probe, *lines):
        for line in lines:
            self.lines.append(line)
            if probe is not None:
                self.owner[len(self.lines)] = probe

    def write(self, path):
        Path(path).write_text("\n".join(self.lines) + "\n", encoding="utf-8")


def compile_sources(path, names):
    """The compile probe files of one type: {file stem: Source}. Ops that add vars to the type itself get their own
    file, so they can't change the outcome of the others."""
    t = tag(path)
    main, own_def, own_override = Source(), Source(), Source()
    is_world = path == "/world"
    for i, name in enumerate(names):
        if is_world:
            main.add(("read", name), f"/proc/zz_r{i}()", f"\treturn world.{name}")
            main.add(("write", name), f"/proc/zz_w{i}()", f"\tworld.{name} = null")
        else:
            main.add(("read", name), f"/proc/zz_r{i}(var{path}/X)", f"\treturn X.{name}")
            main.add(("write", name), f"/proc/zz_w{i}(var{path}/X)", f"\tX.{name} = null")
            main.add(("redefine_sub", name), f"{path}/zz_d{i}", f"\tvar/{name}")
            main.add(("override_sub", name), f"{path}/zz_o{i}", f"\t{name} = null")
        own_def.add(("redefine_own", name), path, f"\tvar/{name}")
        own_override.add(("override_own", name), path, f"\t{name} = null")
    sources = {f"{t}": main, f"{t}__own_def": own_def, f"{t}__own_override": own_override}
    if is_world:
        # /world has no subtypes, so each value overrides the vars of /world itself, in a file of its own
        for k, (label, value) in enumerate(OVERRIDE_VALUES.items()):
            src = sources[f"{t}__values{k}"] = Source()
            for name in names:
                src.add((f"set={label}", name), path, f"\t{name} = {value}")
    else:
        src = sources[f"{t}__values"] = Source()
        for i, name in enumerate(names):
            for k, (label, value) in enumerate(OVERRIDE_VALUES.items()):
                src.add((f"set={label}", name), f"{path}/zz_v{i}_{k}", f"\t{name} = {value}")
    return sources


BYOND_ERROR = re.compile(r"^.*?\.dme:(\d+):error: (.*)$")
OD_ERROR = re.compile(r"^Error (OD\d+) at .*?\.dme:(\d+):\d+: (.*)$")


def parse_errors(output, engine):
    """[(line, message)] of a compiler's output"""
    errors = []
    for l in output.splitlines():
        if engine == "byond":
            m = BYOND_ERROR.match(l)
            if m:
                errors.append((int(m.group(1)), m.group(2)))
        else:
            m = OD_ERROR.match(l.strip())
            if m:
                errors.append((int(m.group(2)), f"{m.group(1)}: {m.group(3)}"))
    return errors


class Engine:
    def compile(self, dme):
        """Returns (compiler output, path of the compiled result or None)"""
        raise NotImplementedError

    def run(self, compiled, workdir):
        raise NotImplementedError


class Byond(Engine):
    name = "byond"

    def __init__(self, bin_dir):
        self.bin = Path(bin_dir)
        out = subprocess.run([str(self.bin / "dm.exe"), "-version"], capture_output=True, text=True)
        self.version = (re.search(r"\d+\.\d+", out.stdout + out.stderr) or [None])[0]

    def compile(self, dme):
        p = subprocess.run([str(self.bin / "dm.exe"), str(dme)], capture_output=True, text=True,
                           cwd=Path(dme).parent, errors="replace")
        dmb = Path(dme).with_suffix(".dmb")
        ok = not parse_errors(p.stdout + p.stderr, "byond") and dmb.exists()
        return p.stdout + p.stderr, dmb if ok else None

    def run(self, compiled, workdir):
        subprocess.run([str(self.bin / "dd.exe"), str(compiled), "-trusted", "-invisible", "-close"],
                       cwd=workdir, capture_output=True, timeout=1200)


class OpenDream(Engine):
    name = "opendream"

    def __init__(self, bin_dir):
        self.bin = Path(bin_dir)
        self.version = subprocess.run(["git", "-C", str(REPO), "rev-parse", "--short", "HEAD"],
                                      capture_output=True, text=True).stdout.strip()

    def compile(self, dme):
        p = subprocess.run(["dotnet", str(self.bin / "DMCompiler" / "DMCompiler.dll"), "--suppress-unimplemented",
                            str(dme)], capture_output=True, text=True, cwd=Path(dme).parent, errors="replace")
        out = Path(dme).with_suffix(".json")
        ok = not parse_errors(p.stdout + p.stderr, "opendream") and out.exists()
        return p.stdout + p.stderr, out if ok else None

    def run(self, compiled, workdir):
        exe = self.bin / "Content.Server" / ("OpenDreamServer.exe" if os.name == "nt" else "OpenDreamServer")
        port = str(random.randint(20000, 40000))
        subprocess.run([str(exe), "--cvar", f"opendream.json_path={compiled}", "--cvar", f"net.port={port}",
                        "--cvar", "status.enabled=false"], cwd=workdir, capture_output=True, timeout=1200)


# A 1x1 transparent PNG, for the 'icon' override value
PROBE_ICON = bytes.fromhex("89504e470d0a1a0a0000000d4948445200000001000000010806000000"
                           "1f15c4890000000d49444154789c6360000002000001e221bc330000000049454e44ae426082")


def write_probe_icon(workdir):
    icon = workdir / "probe.dmi"
    if not icon.exists():
        icon.write_bytes(PROBE_ICON)


def run_compile_probes(engine, names, workdir):
    """{type: {name: {op: "ok" | "err: message"}}}"""
    result = {}
    for path, _ in TYPES:
        rows = result.setdefault(path, {n: {} for n in names})
        for stem, src in compile_sources(path, names).items():
            dme = workdir / f"{stem}.dme"
            src.write(dme)
            write_probe_icon(workdir)
            output, _ = engine.compile(dme)
            errors = {}
            for line, message in parse_errors(output, engine.name):
                probe = src.owner.get(line)
                if probe is not None:
                    errors.setdefault(probe, message)
            for probe in set(src.owner.values()):
                op, name = probe
                rows[name][op] = f"err: {errors[probe]}" if probe in errors else "ok"
        print(f"  compiled {path}", file=sys.stderr)
    return result


# ---------------------------------------------------------------- runtime probes

# Values that depend on the machine or the moment, recorded as their kind only
VOLATILE = {
    "/world": {"address", "host", "port", "realtime", "timeofday", "tick_usage", "cpu", "internet_address",
               "hub_password", "system_type", "contents", "url", "map_cpu", "name"},
    "/savefile": {"name"},
    "/callee": {"name"},  # The probe proc's name
}


def scrub(result):
    for key, data in result.items():
        for name in VOLATILE.get(key, ()):
            row = data.get(name)
            if isinstance(row, dict) and isinstance(row.get("rt_read"), str) and not row["rt_read"].startswith("err"):
                row["rt_read"] = row["rt_read"].split(":")[0] + ":<varies>"
        for k, v in data.items():
            if isinstance(v, str):
                data[k] = v.strip()
        for row in data.values():
            if isinstance(row, dict):
                for op, value in row.items():
                    if isinstance(value, str):
                        row[op] = value.strip()


RUNTIME_PRELUDE = r'''
/proc/zz_desc(v)
	if (isnull(v))
		return "null"
	if (isnum(v))
		return "num:[v]"
	if (istext(v))
		return "text:[copytext(v, 1, 41)]"
	if (ispath(v))
		return "path:[v]"
	if (islist(v))
		return "list:[length(v)]"
	if (isfile(v))
		return "file"
	try
		return "object:[v:type]"
	catch
		return "other"

/proc/zz_main()
	world.maxx = 1
	world.maxy = 1
	world.maxz = 1
	var/list/out = list()
{calls}
	fdel("{out}")
	text2file(json_encode(out), "{out}")

/world/New()
	..()
	zz_main()
	shutdown()
'''


def runtime_source(names, dummy_names, no_write, keys, out_name):
    src = Source()
    # X:v only compiles if some type has v, so a dummy type declares the names no type has
    src.add(None, "/zz_names")
    for n in dummy_names:
        src.add(("dummy", n), f"\tvar/{n}")
    calls = "\n".join(f"\tout[\"{key}\"] = zz_type{i}()" for i, (key, _) in enumerate(keys))
    for line in RUNTIME_PRELUDE.format(calls=calls, out=out_name).strip("\n").splitlines():
        src.add(None, line)
    for i, (key, new) in enumerate(keys):
        # One proc per var, so an engine crash in one loses only its row: its result is then null
        src.add(("create", key), f"/proc/zz_type{i}()", "\tvar/turf/T = locate(1, 1, 1)", "\tvar/list/r = list()",
                "\tvar/X", "\ttry", f"\t\tX = {new}",
                "\tcatch(var/exception/e)", "\t\tr[\"*create\"] = \"err: [e.name]\"", "\t\treturn r",
                "\tvar/list/L", "\tvar/list/names = list()", "\ttry", "\t\tL = X:vars", "\t\tfor (var/k in L)",
                "\t\t\tnames += k", "\t\tr[\"*vars\"] = names", "\tcatch(var/exception/e_vars)",
                "\t\tr[\"*vars\"] = \"err: [e_vars.name]\"")
        for j, name in enumerate(names):
            src.add(("create", key), f"\tr[\"{name}\"] = zz_t{i}n{j}()")
        src.add(("create", key), "\treturn r")

        for j, name in enumerate(names):
            src.add(("create", key),
                    f"/proc/zz_t{i}n{j}()",
                    "\tvar/turf/T = locate(1, 1, 1)",
                    "\tvar/list/r = list()",
                    "\tvar/X",
                    "\tvar/v = null",
                    "\ttry",
                    f"\t\tX = {new}",
                    f"\t\tr[\"in_vars\"] = (\"{name}\" in X:vars) ? \"yes\" : \"no\"",
                    "\tcatch(var/exception/ea)",  # A catch var is the proc's, not the block's
                    "\t\tr[\"in_vars\"] = \"err: [ea.name]\"",
                    "\ttry",
                    f"\t\tX = {new}",
                    f"\t\tv = X:{name}",
                    "\t\tr[\"rt_read\"] = zz_desc(v)",
                    "\tcatch(var/exception/eb)",
                    "\t\tr[\"rt_read\"] = \"err: [eb.name]\"")
            if name not in no_write:  # X:v = ... doesn't compile, see run_runtime_probes()
                src.add(("create", key), "\ttry", f"\t\tX = {new}")
                src.add(("write", name), f"\t\tX:{name} = v")
                src.add(("create", key),
                        "\t\tr[\"rt_write\"] = \"ok\"",
                        "\tcatch(var/exception/ec)",
                        "\t\tr[\"rt_write\"] = \"err: [ec.name]\"")
            src.add(("create", key), "\treturn r")
    return src


def run_runtime_probes(engine, names, workdir):
    """{key: {"*vars": [...], name: {op: ...}}}, dropping types whose creation doesn't compile"""
    keys = list(runtime_types())
    skipped = {}
    dummy_names = list(names)
    no_write = {}  # Names whose X:v = ... is a compile error, whatever X is
    out_name = "runtime_out.json"
    while True:
        src = runtime_source(names, dummy_names, no_write, keys, out_name)
        dme = workdir / "runtime.dme"
        src.write(dme)
        output, compiled = engine.compile(dme)
        if compiled:
            break
        bad, known = set(), set()
        for line, message in parse_errors(output, engine.name):
            probe = src.owner.get(line)
            if probe is None:
                raise RuntimeError(f"Runtime probe doesn't compile at line {line}: {message}")
            if probe[0] == "dummy":  # A built-in var of every type, so X:v compiles anyway
                known.add(probe[1])
                continue
            if probe[0] == "write":
                no_write.setdefault(probe[1], f"err: doesn't compile: {message}")
                continue
            bad.add(probe[1])
            skipped.setdefault(probe[1], f"err: doesn't compile: {message}")
        dummy_names = [n for n in dummy_names if n not in known]
        keys = [k for k in keys if k[0] not in bad]
        if bad:
            print(f"  runtime probe: dropping {sorted(bad)}", file=sys.stderr)
    out = workdir / out_name
    out.unlink(missing_ok=True)
    engine.run(compiled, workdir)
    if not out.exists():
        raise RuntimeError(f"{engine.name} didn't write {out}")
    result = json.loads(out.read_text(encoding="utf-8-sig")) or {}  # json_encode() makes an empty list []
    for key, message in skipped.items():
        result[key] = {"*create": message}
    scrub(result)
    for key, data in result.items():
        for name in names:
            if "*create" not in data and data.get(name) is None:
                data[name] = {op: "err: probe crashed" for op in RUNTIME_OPS}
        for name, message in no_write.items():
            if name in data:
                data[name]["rt_write"] = message
    return result


# ---------------------------------------------------------------- driver

def probe(engine, names, keep):
    workdir = Path(tempfile.mkdtemp(prefix=f"varprobe-{engine.name}-"))
    try:
        print(f"{engine.name}: compile probes in {workdir}", file=sys.stderr)
        compiled = run_compile_probes(engine, names, workdir)
        print(f"{engine.name}: runtime probes", file=sys.stderr)
        runtime = run_runtime_probes(engine, names, workdir)
    finally:
        if not keep:
            shutil.rmtree(workdir, ignore_errors=True)
    return {"engine": engine.name, "version": engine.version, "names": names, "compile": compiled,
            "runtime": runtime}


def collect_names(byond_bin):
    """Every var name to probe: DMStandard's, the reference's, and BYOND's runtime vars"""
    names = dmstandard_vars() | reference_vars(byond_bin)
    if byond_bin:
        # BYOND's runtime vars lists: run the runtime probe with no names
        engine = Byond(byond_bin)
        workdir = Path(tempfile.mkdtemp(prefix="varprobe-names-"))
        try:
            for key, data in run_runtime_probes(engine, [], workdir).items():
                if isinstance(data.get("*vars"), list):
                    names |= set(data["*vars"])
        finally:
            shutil.rmtree(workdir, ignore_errors=True)
    return sorted(names)


def write_result(result, path):
    text = json.dumps(compare.compact(result), indent=0, sort_keys=True, ensure_ascii=False)
    Path(path).write_text(text + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("byond")
    b.add_argument("--out", required=True)
    b.add_argument("--byond-bin", default=r"C:\Program Files (x86)\BYOND\bin")
    b.add_argument("--keep", action="store_true", help="keep the generated DM projects")
    o = sub.add_parser("opendream")
    o.add_argument("--out", required=True)
    o.add_argument("--names-from", required=True, help="a byond result, to probe the same names")
    o.add_argument("--od-bin", default=str(REPO / "bin"))
    o.add_argument("--keep", action="store_true")
    c = sub.add_parser("compare")
    c.add_argument("byond")
    c.add_argument("opendream")
    c.add_argument("--report")
    k = sub.add_parser("check")
    k.add_argument("byond")
    k.add_argument("opendream")
    k.add_argument("--allow", default=str(Path(__file__).with_name("allowed.txt")))
    k.add_argument("--report")
    args = parser.parse_args()

    if args.cmd == "byond":
        names = collect_names(args.byond_bin)
        print(f"{len(names)} names", file=sys.stderr)
        result = probe(Byond(args.byond_bin), names, args.keep)
        write_result(result, args.out)
    elif args.cmd == "opendream":
        names = compare.load(args.names_from)["names"]
        result = probe(OpenDream(args.od_bin), names, args.keep)
        write_result(result, args.out)
    elif args.cmd == "compare":
        compare.main(args.byond, args.opendream, args.report)
    elif args.cmd == "check":
        sys.exit(0 if compare.check(args.byond, args.opendream, args.allow, args.report) else 1)


if __name__ == "__main__":
    main()
