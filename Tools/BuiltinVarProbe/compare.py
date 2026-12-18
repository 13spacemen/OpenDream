"""
Compares a BYOND probe result with an OpenDream one (see probe.py) and sorts the differences.

General compiler rules come first: one rule (like "overriding a var the type doesn't have is an error") explains
differences on many vars, so they're counted there and left out of the per-var sections. The per-var sections
follow the buckets of what needs fixing:

  1. declaration   DMStandard declares the var on the wrong types, or declares it differently (const, can't be set
                   at compile time, which values it takes)
  2. runtime-only  BYOND has the var at runtime but its compiler doesn't know it on this type, while OpenDream's
                   compiler does (or the reverse)
  3. runtime       the compilers agree, but reading or writing the var at runtime doesn't
  4. opendream     the var doesn't exist anywhere in BYOND: it's OpenDream's own
"""

import fnmatch
import json
import os
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

VALUE_LABELS = ["0", "1", "2", "-1", "0.5", "101", "255", "256", "100000", "text", "path", "list", "icon"]
COMPILE_OPS = ["read", "write", "redefine_sub", "redefine_own", "override_sub", "override_own"]
OP_SHORT = {"read": "R", "write": "W", "redefine_sub": "Ds", "redefine_own": "Do", "override_sub": "Os",
            "override_own": "Oo"}

GENERAL_RULES = {
    "underivable": "BYOND can't derive from these types at all; OpenDream can",
    "override_undefined": "Overriding (`v = null`) a var the type doesn't have: BYOND gives \"undefined var\", "
                          "OpenDream compiles it and drops the override",
    "redefine_builtin": "Redefining (`var/v`) a var the type already has: BYOND gives \"duplicate definition\", "
                        "OpenDream compiles it (#53)",
    "savefile_entries": "On a /savefile, BYOND reads and writes any `X:v` as a savefile entry; "
                        "OpenDream gives \"no field\"",
}

# Per-var compile rules, by BYOND's error when it rejects an op OpenDream allows
VAR_RULES = {
    "const": ("cannot change constant value", "Can't be written (`X.v = null`): BYOND says the var is constant"),
    "compile_time": ("may not be set at compile-time", "Can't be overridden in a type (`v = null`)"),
    "value_check": (None, "BYOND checks the value given in an override and rejects `null`; OpenDream doesn't check"),
}


def ok(outcome):
    return isinstance(outcome, str) and not outcome.startswith("err")


def compile_type(key):
    return key.split("{")[0]


# The probe's own subtype names, numbered per var and value: zz_d3, zz_v12_4
GENERATED_NAME = re.compile(r"\bzz_([a-z])\d+(?:_\d+)?\b")


def _template(row, name):
    """row with the var's name in its messages replaced by {v}, so rows of different vars can be equal"""
    pattern = re.compile(rf"(?<![\w{{]){re.escape(name)}(?!\w)")
    return {op: pattern.sub("{v}", v) if isinstance(v, str) else v for op, v in row.items()}


def _unnumber(row):
    return {op: GENERATED_NAME.sub(r"zz_\1", v) if isinstance(v, str) else v for op, v in row.items()}


def _fill(row, name):
    return {op: v.replace("{v}", name) if isinstance(v, str) else v for op, v in row.items()}


def compact(result):
    """The result with each type's most common row stored once, as "*default", and only the rows that differ"""
    out = dict(result)
    for section in ("compile", "runtime"):
        packed = {}
        for key, rows in result[section].items():
            rows = {n: _unnumber(r) if isinstance(r, dict) else r for n, r in rows.items()}
            templated = {n: _template(r, n) for n, r in rows.items() if isinstance(r, dict) and not n.startswith("*")}
            counts = Counter(json.dumps(r, sort_keys=True) for r in templated.values())
            default = json.loads(counts.most_common(1)[0][0]) if counts else {}
            packed[key] = {"*default": default}
            for n, r in rows.items():
                if n.startswith("*") or not isinstance(r, dict) or templated[n] != default:
                    packed[key][n] = r
        out[section] = packed
    return out


def expand(result):
    """Undoes compact()"""
    out = dict(result)
    for section in ("compile", "runtime"):
        full = {}
        for key, rows in result[section].items():
            default = rows.get("*default")
            if default is None:
                full[key] = rows
                continue
            full[key] = {n: r for n, r in rows.items() if n != "*default"}
            if "*create" not in rows:
                for n in result["names"]:
                    full[key].setdefault(n, _fill(default, n))
        out[section] = full
    return out


def load(path):
    return expand(json.loads(Path(path).read_text(encoding="utf-8")))


def signature(row):
    return " ".join(OP_SHORT[op] for op in COMPILE_OPS if ok(row.get(op))) or "-"


def runtime_exists(row):
    return isinstance(row, dict) and ok(row.get("rt_read"))


def general_rule(op, byond_error):
    if "derived types are not supported" in byond_error:
        return "underivable"
    if op.startswith("override") and "undefined var" in byond_error:
        return "override_undefined"
    if op.startswith("redefine") and "duplicate definition" in byond_error:
        return "redefine_builtin"
    return None


def var_rule(op, byond_error):
    for rule, (message, _) in VAR_RULES.items():
        if message and message in byond_error:
            return rule
    if op.startswith("override"):
        return "value_check"
    return None


def main(byond_path, od_path, report_path=None):
    b, o = load(byond_path), load(od_path)
    names = b["names"]

    # Names BYOND has on some type. A savefile reads any name as an entry, so it doesn't count.
    known_in_byond = set()
    for rows in b["compile"].values():
        for name, row in rows.items():
            if ok(row.get("read")) or "duplicate definition" in row.get("redefine_own", ""):
                known_in_byond.add(name)
    for key, data in b["runtime"].items():
        if key != "/savefile":
            known_in_byond |= {n for n, row in data.items() if runtime_exists(row)}

    general = {r: defaultdict(set) for r in GENERAL_RULES}  # rule -> type -> names
    per_var = {r: defaultdict(set) for r in VAR_RULES}  # rule -> name -> types
    existence, runtime_only, opendream, runtime, values, types = [], [], [], [], [], []

    def b_runtime_rows(ctype, name):
        return [d.get(name) for k, d in b["runtime"].items()
                if compile_type(k) == ctype and "*create" not in d and isinstance(d.get(name), dict)]

    for ctype, rows in b["compile"].items():
        for name in names:
            brow, orow = rows[name], o["compile"][ctype][name]
            if signature(brow) == signature(orow):
                continue
            if ok(brow.get("read")) != ok(orow.get("read")):
                if name not in known_in_byond:
                    opendream.append((ctype, name, signature(brow), signature(orow)))
                    continue
                b_rt = b_runtime_rows(ctype, name)
                b_runtime_has = any(runtime_exists(r) for r in b_rt)
                entry = (ctype, name, signature(brow), signature(orow))
                if b_rt and b_runtime_has != ok(brow.get("read")):
                    runtime_only.append(entry + ("has it" if b_runtime_has else "doesn't have it",))
                else:
                    existence.append(entry)
                continue
            for op in COMPILE_OPS:
                if ok(brow.get(op)) == ok(orow.get(op)):
                    continue
                if not ok(brow.get(op)):
                    rule = general_rule(op, brow[op])
                    if rule:
                        general[rule][ctype].add(name)
                        continue
                    rule = var_rule(op, brow[op])
                    if rule:
                        per_var[rule][name].add(ctype)
                        continue
                existence.append((ctype, name, signature(brow), signature(orow)))
                break

    # Which override values each var takes, where the type has the var in BYOND
    value_sets = []
    for ctype, rows in b["compile"].items():
        for name in names:
            brow, orow = rows[name], o["compile"][ctype][name]
            if not ok(brow.get("read")) and not ok(brow.get("override_sub")):
                continue
            set_ops = sorted(op for op in brow if op.startswith("set="))
            b_ok = [op[4:] for op in set_ops if ok(brow[op])]
            o_ok = [op[4:] for op in set_ops if ok(orow.get(op))]
            if b_ok != o_ok:
                errors = sorted({brow[op].split(": ")[-1] for op in set_ops if not ok(brow[op])})
                value_sets.append((ctype, name, " ".join(b_ok) or "-", " ".join(o_ok) or "-", "; ".join(errors)))

    b_vars_ok = {k: isinstance(d.get("*vars"), list) for k, d in b["runtime"].items()}
    for key, bdata in b["runtime"].items():
        odata = o["runtime"].get(key) or {}
        b_create, o_create = bdata.get("*create", "ok"), odata.get("*create", "ok")
        b_vars = "list" if isinstance(bdata.get("*vars"), list) else bdata.get("*vars")
        o_vars = "list" if isinstance(odata.get("*vars"), list) else odata.get("*vars")
        if ok(b_create) != ok(o_create) or (ok(b_create) and ok(o_create) and (b_vars == "list") != (o_vars == "list")):
            types.append((key, b_create if not ok(b_create) else f"vars: {b_vars}",
                          o_create if not ok(o_create) else f"vars: {o_vars}"))
        if not ok(b_create) or not ok(o_create):
            continue
        for name in names:
            brow, orow = bdata.get(name), odata.get(name)
            if not isinstance(brow, dict) or not isinstance(orow, dict) or name not in known_in_byond:
                continue
            if key == "/savefile" and brow.get("in_vars") == "no" and runtime_exists(brow):
                if not runtime_exists(orow):
                    general["savefile_entries"][key].add(name)
                continue
            diffs = {}
            if runtime_exists(brow) != runtime_exists(orow):
                diffs["read"] = (brow["rt_read"], orow["rt_read"])
            if ok(brow.get("rt_write")) != ok(orow.get("rt_write")):
                diffs["write"] = (brow.get("rt_write"), orow.get("rt_write"))
            if b_vars_ok[key] and isinstance(odata.get("*vars"), list) and brow.get("in_vars") != orow.get("in_vars"):
                diffs["in vars"] = (brow.get("in_vars"), orow.get("in_vars"))
            if diffs:
                runtime.append((key, name, diffs))
            elif runtime_exists(brow) and brow["rt_read"] != orow["rt_read"]:
                values.append((key, name, brow["rt_read"], orow["rt_read"]))

    result = {"general": general, "per_var": per_var, "value_sets": value_sets, "existence": existence, "runtime_only": runtime_only,
              "opendream": opendream, "runtime": runtime, "values": values, "types": types}
    report = render(b, o, result)
    if report_path:
        Path(report_path).write_text(report, encoding="utf-8")
    else:
        sys.stdout.write(report)
    return result


def differences(r):
    """Every difference in a compare() result, one line each, as the allowlist names them"""
    lines = []
    for rule, by_type in r["general"].items():
        lines += [f"{rule} {t} {n}" for t, names in by_type.items() for n in names]
    for rule, by_var in r["per_var"].items():
        lines += [f"{rule} {t} {n}" for n, types in by_var.items() for t in types]
    lines += [f"declaration {t} {n}" for t, n, *_ in r["existence"]]
    lines += [f"values {t} {n}" for t, n, *_ in r["value_sets"]]
    lines += [f"runtime_only {t} {n}" for t, n, *_ in r["runtime_only"]]
    lines += [f"runtime {k} {n} {what.replace(' ', '_')}" for k, n, diffs in r["runtime"] for what in diffs]
    lines += [f"opendream {t} {n}" for t, n, *_ in r["opendream"]]
    lines += [f"type {k}" for k, *_ in r["types"]]
    lines += [f"default {k} {n}" for k, n, *_ in r["values"]]
    return sorted(set(lines))


def load_allowlist(path):
    """
    `pattern  # reason` lines; the pattern may use * and ?, and every pattern needs a reason. A pattern starting
    with ~ may match nothing, for a difference that depends on the machine. Returns (pattern, optional) pairs.
    """
    patterns = []
    for number, line in enumerate(Path(path).read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        pattern, _, reason = line.partition("#")
        if not reason.strip():
            raise SystemExit(f"{path}:{number}: no reason given for {pattern.strip()!r}")
        pattern = " ".join(pattern.split())
        optional = pattern.startswith("~")
        patterns.append((pattern.lstrip("~ "), optional))
    return patterns


def check(byond_path, od_path, allow_path, report_path=None):
    """Fails on any difference the allowlist doesn't name, and on allowlist lines that match nothing"""
    diffs = differences(main(byond_path, od_path, report_path or os.devnull))
    patterns = load_allowlist(allow_path)
    unlisted = [d for d in diffs if not any(fnmatch.fnmatchcase(d, p) for p, _ in patterns)]
    stale = [p for p, optional in patterns if not optional and not any(fnmatch.fnmatchcase(d, p) for d in diffs)]
    for d in unlisted:
        print(f"new difference from BYOND: {d}")
    for p in stale:
        print(f"allowlist line matches nothing, remove it: {p}")
    print(f"{len(diffs)} differences, {len(diffs) - len(unlisted)} allowed; {len(unlisted)} new, {len(stale)} stale")
    return not unlisted and not stale


def cell(text):
    return str(text).replace("|", "\\|").replace("\n", " ")


def render(b, o, r):
    out = [f"# Built-in vars: BYOND {b['version']} vs OpenDream {o['version']}", "",
           f"Generated by `Tools/BuiltinVarProbe`. {len(b['names'])} var names, probed on {len(b['compile'])} "
           f"types at compile time and {len(b['runtime'])} at runtime (filters once per filter type).", "",
           "Compile ops: **R** read `X.v`, **W** write `X.v = null`, **Ds**/**Do** redefine `var/v` on a "
           "subtype/the type itself, **Os**/**Oo** override `v = null` on a subtype/the type itself. "
           "Columns list the ops that compile.", ""]

    def table(head, rows):
        if not rows:
            out.extend(["None.", ""])
            return
        out.append("| " + " | ".join(head) + " |")
        out.append("|" + "---|" * len(head))
        for row in rows:
            out.append("| " + " | ".join(cell(c) for c in row) + " |")
        out.append("")

    out.extend(["## General compiler rules", "",
                "Each explains differences on many vars; those are left out of the sections below.", ""])
    for rule, description in GENERAL_RULES.items():
        by_type = r["general"][rule]
        total = sum(len(v) for v in by_type.values())
        out.extend([f"### {description} ({total})", ""])
        if not by_type:
            out.extend(["None.", ""])
        elif rule == "underivable":
            out.extend([", ".join(sorted(by_type)), ""])
        elif rule == "override_undefined":
            out.extend([f"On all {len(by_type)} types, for every var they don't have.", ""])
        else:
            out.extend([f"- **{t}**: {', '.join(sorted(by_type[t]))}" for t in sorted(by_type)] + [""])

    out.extend(["## 1. Declaration", "",
                f"### Vars that exist on different types ({len(r['existence'])})", ""])
    table(["type", "var", "BYOND", "OpenDream"], sorted(r["existence"]))
    for rule, (_, description) in VAR_RULES.items():
        by_var = r["per_var"][rule]
        out.extend([f"### {description} ({len(by_var)} vars)", ""])
        table(["var", "types"], [(n, ", ".join(sorted(ts))) for n, ts in sorted(by_var.items())])

    out.extend([f"### Override values each var takes ({len(r['value_sets'])})", "",
                "Values tried: " + ", ".join(f"`{v}`" for v in VALUE_LABELS) + ".", ""])
    table(["type", "var", "BYOND takes", "OpenDream takes", "BYOND's errors"], sorted(r["value_sets"]))

    out.extend([f"## 2. Runtime-only: BYOND's runtime and compiler disagree ({len(r['runtime_only'])})", "",
                "OpenDream's compiler follows BYOND's runtime here.", ""])
    table(["type", "var", "BYOND compiles", "OpenDream compiles", "BYOND's runtime"], sorted(r["runtime_only"]))

    out.extend([f"## 3. Runtime: reading or writing the var differs ({len(r['runtime'])})", ""])
    rows = [(k, n, what, bv, ov) for k, n, diffs in sorted(r["runtime"]) for what, (bv, ov) in diffs.items()]
    table(["type", "var", "what", "BYOND", "OpenDream"], rows)

    out.extend([f"## 4. OpenDream's own vars, which BYOND has nowhere ({len(r['opendream'])})", ""])
    table(["type", "var", "BYOND", "OpenDream"], sorted(r["opendream"]))

    out.extend([f"## Types that are created or listed differently ({len(r['types'])})", ""])
    table(["type", "BYOND", "OpenDream"], sorted(r["types"]))

    out.extend([f"## Default values that differ ({len(r['values'])})", ""])
    table(["type", "var", "BYOND", "OpenDream"], sorted(r["values"]))
    return "\n".join(out)


if __name__ == "__main__":
    main(*sys.argv[1:4])
