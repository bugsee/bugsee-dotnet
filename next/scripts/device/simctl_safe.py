#!/usr/bin/env python3
"""xcrun simctl restricted to simulators and non-destructive subcommands (see device_guard.SIMCTL_ALLOWED)."""
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import device_guard as g


def main(argv):
    try:
        args = g.check_simctl_args(argv)
    except g.GuardError as e:
        print(e, file=sys.stderr)
        return 2
    return subprocess.call(["xcrun", "simctl"] + args)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
