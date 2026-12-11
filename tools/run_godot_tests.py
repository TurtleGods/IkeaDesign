"""Run self-terminating Godot scenes with timings and wall-clock deadlines."""
import argparse
from pathlib import Path
import subprocess
import sys
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', required=True)
    parser.add_argument('--path', default='native')
    parser.add_argument('--timeout', type=float, default=180)
    parser.add_argument('--pack-timeout', type=float, default=300)
    parser.add_argument('--logs', default='.tools/smoke-logs')
    parser.add_argument('tests', nargs='+')
    args = parser.parse_args()
    logs = Path(args.logs)
    logs.mkdir(parents=True, exist_ok=True)
    for test in args.tests:
        deadline = args.pack_timeout if test == 'ModelPacks' else args.timeout
        for attempt in (1, 2):
            output = logs / f'{test}-{attempt}.log'
            print(f'::group::{test} (attempt {attempt}, timeout {deadline:g}s)', flush=True)
            start = time.monotonic()
            with output.open('w', encoding='utf-8') as stream:
                # The scene must finish its assertions and call Quit itself.
                process = subprocess.Popen([args.godot, '--headless', '--path', args.path,
                                            f'res://Tests/{test}.tscn'], stdout=stream, stderr=subprocess.STDOUT)
                try:
                    code = process.wait(timeout=deadline)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
                    code = 124
            elapsed = time.monotonic() - start
            contents = output.read_text(encoding='utf-8', errors='replace')
            print('\n'.join(contents.splitlines()[-30:]), flush=True)
            print(f'{test}: exit={code}, elapsed={elapsed:.1f}s, log={output}', flush=True)
            print('::endgroup::', flush=True)
            if code == 124:
                print(f'::error::{test} exceeded {deadline:g}s; process terminated.', flush=True)
                return 1
            if code in (134, -6) and attempt == 1:
                print(f'{test}: retrying one native abort.', flush=True)
                continue
            if code != 0:
                return 1
            break
    return 0


if __name__ == '__main__':
    sys.exit(main())
