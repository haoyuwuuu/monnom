#!/usr/bin/env python3
"""Compiles and runs the programs of the bug folders, and compares their
output with the recorded output.txt. Start it through run.sh, which loads
setpath.sh; README.md describes the folders.

usage: run.sh [-j N] [--record] [BUG ...]

  BUG       D-7, D-07, D-7b, a bug folder or a program folder.
            Without BUG, all programs run and each prints one line.
            With BUG, the programs print their whole output.
  -j N      run N programs at once (default 8)
  --record  write the output to output.txt instead of comparing it. Each
            program runs twice, and an integer that differs between the two
            runs is written as <address>.

In output.txt, <address> matches any integer. The exit status is 0 when
every program printed what output.txt holds, and 1 otherwise.
"""
import argparse
import concurrent.futures
import difflib
import os
import re
import resource
import shutil
import signal
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DEFAULT_COMMANDS = ['nom -p . T', 'nom -p . --trans T']
NOT_COPIED = {'README.md', 'output.txt', 'commands'}
COMPILE = 'nomproj create T "*.mn" && nomproj setmain T Main && nomc -p . --project T'
MAX_LINES = 40  # lines kept of each output stream
TIMEOUT = 60  # seconds per command
# what bash prints on stderr when a command it started is killed by a signal
JOB_MESSAGE = re.compile(r'^bash: line \d+: +\d+ ')
NUMBER = re.compile(r'-?\d+')
BUG_FOLDER = re.compile(r'.+-D-(\d+)')  # <name>-D-<nn>


def bug_number(folder):
    m = BUG_FOLDER.fullmatch(folder)
    return int(m[1]) if m else None


def bug_folders():
    return sorted((d for d in os.listdir(HERE)
                   if bug_number(d) is not None and os.path.isdir(os.path.join(HERE, d))),
                  key=bug_number)


def programs(bug):
    found = []
    for folder, subfolders, files in os.walk(os.path.join(HERE, bug)):
        subfolders.sort()
        if 'Main.mn' in files:
            found.append(folder)
    return found


def label(program):
    """D-7 for a program in the bug folder itself, D-7a for one in a/."""
    parts = os.path.relpath(program, HERE).split(os.sep)
    return 'D-%d' % bug_number(parts[0]) + ''.join(parts[1:])


def select(names):
    folders = bug_folders()
    if not names:
        return [p for bug in folders for p in programs(bug)]
    chosen = []
    for name in names:
        path = os.path.abspath(name) if os.path.exists(name) else os.path.join(HERE, name.rstrip('/'))
        inside = os.path.commonpath([path, HERE]) == HERE and path != HERE
        if os.path.isdir(path) and inside:
            bug = os.path.relpath(path, HERE).split(os.sep)[0]
            found = [p for p in programs(bug) if os.path.commonpath([p, path]) == path]
        else:
            m = re.fullmatch(r'D-0*(\d+)([a-z]?)', name, re.IGNORECASE)
            if not m:
                sys.exit(f'run.sh: {name} names no bug; use e.g. D-7, D-7b or a folder')
            found = [p for bug in folders if bug_number(bug) == int(m[1]) for p in programs(bug)]
            if m[2]:
                found = [p for p in found if label(p).lower() == f'd-{int(m[1])}{m[2].lower()}']
        if not found:
            sys.exit(f'run.sh: no program for {name}')
        chosen += [p for p in found if p not in chosen]
    return chosen


def commands(program):
    path = os.path.join(program, 'commands')
    if not os.path.exists(path):
        return DEFAULT_COMMANDS
    lines = [line.strip() for line in open(path)]
    return [line for line in lines if line and not line.startswith('#')]


def sh(command, folder, timeout=TIMEOUT):
    """Runs a command with bash in folder; returns (exit code, stdout, stderr)."""
    p = subprocess.Popen(['bash', '-o', 'pipefail', '-c', command], cwd=folder,
                         stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                         stderr=subprocess.PIPE, start_new_session=True)
    try:
        out, err = p.communicate(timeout=timeout)
        code = p.returncode
    except subprocess.TimeoutExpired:
        os.killpg(p.pid, signal.SIGKILL)
        out, err = p.communicate()
        code = f'timeout after {timeout} s'
    if isinstance(code, int) and code < 0:
        code = 128 - code  # killed by a signal: report it as a shell does
    return code, out, err


def stream(data, drop=None):
    lines = [line.rstrip() for line in data.decode('utf-8', 'backslashreplace').split('\n')]
    if drop:
        lines = [line for line in lines if not drop.match(line)]
    while lines and not lines[-1]:
        lines.pop()
    if len(lines) > MAX_LINES:
        lines = lines[:MAX_LINES] + [f'[... {len(lines) - MAX_LINES} more lines]']
    return lines


def block(command, code, out, err):
    lines = ['$ ' + command, f'exit {code}'] + stream(out)
    errors = stream(err, JOB_MESSAGE)
    if errors:
        lines += ['--- stderr'] + errors
    return '\n'.join(lines)


def run(program):
    """Compiles the program in a temporary folder and runs its commands there."""
    work = tempfile.mkdtemp(prefix='monnom-bug-')
    try:
        for name in sorted(os.listdir(program)):
            path = os.path.join(program, name)
            if name not in NOT_COPIED and os.path.isfile(path):
                shutil.copy(path, work)
        code, out, err = sh(COMPILE, work, timeout=600)
        if code != 0 or b'Done!' not in out:
            return '\n'.join(['nomc failed'] + stream(out + err)[-15:]) + '\n'
        return '\n\n'.join(block(c, *sh(c, work)) for c in commands(program)) + '\n'
    finally:
        shutil.rmtree(work, ignore_errors=True)


def merge(first, second):
    """Writes <address> for the integers that differ between two runs.
    Returns the text and whether the runs differ only in integers."""
    if first == second:
        return first, True
    a, b = first.split('\n'), second.split('\n')
    if len(a) != len(b):
        return first, False
    merged = []
    for x, y in zip(a, b):
        texts, numbers, others = NUMBER.split(x), NUMBER.findall(x), NUMBER.findall(y)
        if texts != NUMBER.split(y) or len(numbers) != len(others):
            return first, False
        line = texts[0]
        for i, (p, q) in enumerate(zip(numbers, others)):
            line += (p if p == q else '<address>') + texts[i + 1]
        merged.append(line)
    return '\n'.join(merged), True


def matches(recorded, actual):
    pattern = re.escape(recorded.rstrip('\n')).replace('<address>', r'-?\d+')
    return re.fullmatch(pattern, actual.rstrip('\n'), re.DOTALL) is not None


def main():
    parser = argparse.ArgumentParser(usage='run.sh [-j N] [--record] [BUG ...]',
                                     description='Runs the bug programs; see README.md.')
    parser.add_argument('-j', type=int, default=8, metavar='N', help='programs to run at once')
    parser.add_argument('--record', action='store_true', help='write output.txt')
    parser.add_argument('bugs', nargs='*', metavar='BUG')
    args = parser.parse_args()
    if not (shutil.which('nom') and shutil.which('nomc') and shutil.which('nomproj')):
        sys.exit('run.sh: nom, nomc or nomproj is not on the PATH; start run.sh, which loads setpath.sh')
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))  # no core files from crashing programs
    chosen = select(args.bugs)
    verbose = bool(args.bugs)

    def work(program):
        first = run(program)
        return (program, *merge(first, run(program))) if args.record else (program, first, None)

    same = differ = 0
    with concurrent.futures.ThreadPoolExecutor(max(1, args.j)) as pool:
        for program, actual, stable in pool.map(work, chosen):
            where = os.path.relpath(program, ROOT)
            output = os.path.join(program, 'output.txt')
            if args.record:
                with open(output, 'w') as f:
                    f.write(actual)
                print(f'{label(program):7} recorded in {where}/output.txt'
                      + ('' if stable else ' (the two runs differ in more than integers)'))
                continue
            recorded = open(output).read() if os.path.exists(output) else None
            ok = recorded is not None and matches(recorded, actual)
            same += ok
            differ += not ok
            verdict = 'as recorded' if ok else ('no output.txt' if recorded is None else 'DIFFERS from output.txt')
            if not verbose:
                print(f'{label(program):7} {verdict}')
                continue
            print(f'=== {label(program)}  ({where})')
            print(actual, end='')
            print(f'--> {verdict}')
            if recorded is not None and not ok:
                diff = difflib.unified_diff(recorded.splitlines(), actual.splitlines(),
                                            'output.txt', 'this run', lineterm='')
                print('\n'.join(diff))
            print()
    if not args.record:
        print(f'{same + differ} programs: {same} as recorded, {differ} differ')
    return 0 if differ == 0 else 1


if __name__ == '__main__':
    sys.exit(main())
