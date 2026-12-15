"""Run with python3 tests/test_license_guard.py. Never modify the real index."""
from pathlib import Path
import os
import re
import shutil
import subprocess
import tempfile
import unittest

SCRIPT = Path(__file__).resolve().parents[1] / 'scripts/check-no-binaries.ps1'
SPECS = re.findall(r"^    '(:[^']+)'$", SCRIPT.read_text(), re.MULTILINE)
PWSH = shutil.which('pwsh')


class LicenseGuard(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.script = self.root / 'scripts' / SCRIPT.name
        self.script.parent.mkdir()
        shutil.copyfile(SCRIPT, self.script)
        self.env = {k: v for k, v in os.environ.items() if not k.startswith('GIT_')}
        self.env['GIT_CEILING_DIRECTORIES'] = str(self.root.parent.resolve())
        self.git('init', '-q')

    def git(self, *args):
        return subprocess.check_output(['git', '-C', self.root, *args], env=self.env)

    def check(self, expected):
        self.assertEqual(len(SPECS), 3)
        hits = self.git('ls-files', '--cached', '-z', '--', *SPECS)
        self.assertEqual(set(hits.split(b'\0')) - {b''}, {p.encode() for p in expected})
        if PWSH:
            self.assertEqual(self.invoke(), int(bool(expected)))

    def invoke(self):
        return subprocess.run([PWSH, '-NoProfile', '-File', self.script],
                              cwd=self.script.parent, capture_output=True, env=self.env).returncode

    def stage(self, name):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.touch()
        self.git('add', '-f', '--', name)

    def test_safe_sources_and_untracked_engine(self):
        for name in ('src/iMirror.Core/Engine/Parser.cs', 'engine-notes/index.md', 'a.dll.txt'):
            self.stage(name)
        (self.root / 'untracked.exe').touch()
        self.check([])

    def test_forbidden_paths_and_missing_working_copy(self):
        paths = ['app.ExE', 'build files/a.DLL', 'bin/sub/x.exe', 'a.dll',
                 'EnGiNe/NOTICE', 'EnGiNe/lib/data.txt']
        for name in paths:
            self.stage(name)
        (self.root / paths[0]).unlink()
        self.check(paths)

    @unittest.skipUnless(PWSH, 'PowerShell not installed')
    def test_git_failure_is_not_success(self):
        (self.root / '.git').rename(self.root / 'metadata')
        self.assertEqual(self.invoke(), 2)


if __name__ == '__main__':
    unittest.main()
