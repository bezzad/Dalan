"""From `dalan` 2.217.0 over the bridge to the console of its own repository, and back (AGT-42 to AGT-45), as a black box: run by
bridge.sh. The outside console is a real, signed release; the programs, the settings folder and the port are real too."""
import faulthandler
import hashlib
import http.server
import json
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import unittest
from pathlib import Path

OLD, BRIDGE, RELEASE = sys.argv[1:4]
sys.argv[1:] = [BRIDGE, f"{BRIDGE} console"]  # the contract test's own two programs
import console_contract as contract  # noqa: E402
from console_contract import DALAN, MAC, SECRET, TMP, WINDOWS, ask, below, environment, free_port, kill, processes, until, visit  # noqa: E402

faulthandler.cancel_dump_traceback_later()
faulthandler.dump_traceback_later(1500, exit=True)
OLD = contract.program(OLD)
RELEASE = Path(RELEASE).resolve()
MANIFEST = json.loads((RELEASE / "manifest.json").read_text())
OUTSIDE = MANIFEST["version"]
SID = "11111111-2222-4333-8444-555555555555"
TOKEN = "sk-ant-oat01-" + "x" * 40  # no real one
LOCK = "a-tunnel-token-of-the-test"
QUIET = 600     # seconds: the console is idle this long after its last use (auto_update_quiet)
RUN = re.compile(r'dalan(\.exe)?"? run\b')  # the launcher's child
READY_WAIT = 60  # seconds: AGT-43, the default


def said(*command, home, stdin=None):
    r = subprocess.run(command, env=contract.env(home), input=stdin, capture_output=True, encoding="utf-8", errors="replace", timeout=60)
    if r.returncode:
        raise AssertionError(f"{command[1:]} ended with {r.returncode}: {(r.stdout + r.stderr)[:500]}")
    return r.stdout.strip()


def version_of(program):
    return said(*program, "version", home=TMP / "version").split()[-1]


# ---- GitHub ----------------------------------------------------------------------------------------------------------
class GitHub(http.server.BaseHTTPRequestHandler):
    """The releases of the console; each file is behind a redirect, as there."""

    def log_message(self, *a):
        pass

    def do_GET(self):
        hub = self.server.hub
        hub.requests.append((self.path, dict(self.headers)))
        name = self.path.rsplit("/", 1)[-1]
        if hub.mode == "closed":
            self.close_connection = True
            return
        if self.path.startswith("/releases/"):
            wanted = {f"/releases/latest/download/{n}" for n in ("manifest.json", "manifest.sig")} | {f"/releases/download/v{OUTSIDE}/{n}" for n in MANIFEST["files"]}
            self.send_response(302 if self.path in wanted else 404)
            self.send_header("Location", f"/files/{name}")
            self.send_header("Content-Length", "0")
            self.end_headers()
            return
        data = hub.signature if name == "manifest.sig" and hub.mode == "signature" else (RELEASE / name).read_bytes()
        if hub.mode == "file" and name in MANIFEST["files"]:
            data = data[:-1] + bytes([data[-1] ^ 1])
        self.send_response(200)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)


class Hub:
    def __init__(self, mode="good"):
        self.mode, self.requests = mode, []
        key = TMP / "other.key"
        if not key.exists():
            subprocess.run(["openssl", "ecparam", "-name", "prime256v1", "-genkey", "-noout", "-out", str(key)], check=True, capture_output=True, timeout=60)
        self.signature = subprocess.run(["openssl", "dgst", "-sha256", "-sign", str(key), str(RELEASE / "manifest.json")], check=True, capture_output=True, timeout=60).stdout
        server = contract.Server(("127.0.0.1", 0), GitHub)
        server.hub = self
        threading.Thread(target=server.serve_forever, daemon=True).start()
        self.address = f"http://127.0.0.1:{server.server_port}/releases/"


# ---- one computer ----------------------------------------------------------------------------------------------------
class Tunnel(contract.Tunnel):
    """Dalan's server, which also keeps what the session opened with and which downloads were asked."""

    def body(self):
        body = super().body()
        if self.path == "/api/tunnel/sessions":
            self.server.dalan.sessions.append(body)
        return body

    def do_GET(self):
        self.server.dalan.paths.append(self.path)
        super().do_GET()


class Prober(threading.Thread):
    """Somebody on this computer, with no proof: every answer of the console's port must be a refusal."""

    def __init__(self, port):
        super().__init__(daemon=True)
        self.port, self.got, self.over = port, [], threading.Event()
        self.start()

    def run(self):
        ways = [visit(contract.HOST), visit(contract.HOST, X_Tunnel_Proof="0" * 64), {}]
        while not self.over.wait(0.03):
            try:
                self.got.append(ask(self.port, ways[len(self.got) % len(ways)])[0])
            except OSError:
                pass  # no console between two of them
            except contract.http.client.HTTPException:
                pass  # it ended in the middle of the answer


class Computer(contract.Dalan):
    """A computer whose console was set up by this `dalan`: an account, a project, a session, and the site `shop`."""

    def __init__(self, name, program, hub, on=None):  # not the parent's: this one is stopped and started again
        self.changed, self.waiting, self.answers, self.last = threading.Condition(), [], {}, 0
        self.sessions, self.paths, self.runs = [], [], 0
        self.home, self.port, self.run = TMP / name, free_port(), None
        self.data = Path(os.environ["LOCALAPPDATA"]) if WINDOWS else Path.home() / "Library/Application Support" if MAC else self.home / ".local/share"
        self.data = self.data / "dalan"
        for folder in ("versions", "console-versions", "console-bridge"):  # the same ones for every test, where the system has one place
            until(20, lambda: shutil.rmtree(self.data / folder, ignore_errors=True) or not (self.data / folder).exists())
        file = self.home / "bin" / Path(program[0]).name
        file.parent.mkdir(parents=True)
        shutil.copy2(program[0], file)
        self.program = str(file)
        self.app = self.home / "app"
        self.app.mkdir()
        for args, stdin in ((("port", str(self.port)), None), (("url", contract.PUBLIC), None), (("auth", "dalan"), None), (("projects", "add", "myapp", str(self.app)), None),
                            (("accounts", "add", "work"), TOKEN), (("enable",), None)):
            said(self.program, "console", *args, home=self.home, stdin=stdin)
        chat = self.home / "projects" / "app" / f"{SID}.jsonl"
        chat.parent.mkdir(parents=True)
        rows = [{"type": "user", "cwd": str(self.app), "sessionId": SID, "message": {"role": "user", "content": "the old session"}},
                {"type": "assistant", "cwd": str(self.app), "sessionId": SID, "message": {"content": [{"type": "text", "text": "yes"}]}}]
        chat.write_text("".join(json.dumps(r) + "\n" for r in rows), encoding="utf-8")
        said(self.program, "console", "sessions", "archive", SID, "on", home=self.home)  # kept in the settings
        server = contract.Server(("127.0.0.1", 0), Tunnel)
        server.dalan = self
        shop = http.server.ThreadingHTTPServer(("127.0.0.1", 0), contract.Shop)
        for s in (server, shop):
            threading.Thread(target=s.serve_forever, daemon=True).start()
        self.server = f"http://127.0.0.1:{server.server_port}"
        self.config = self.home / "dalan.json"
        self.config.write_text(json.dumps({"server": None, "key": "dalan_test", "sites": [
            {"name": "mypc", "port": self.port, "console": True, "lock": LOCK}, {"name": "shop", "port": shop.server_port}],
            "console_outside_options": {"address": hub.address, "retry_wait": 2, "check_wait": 1}, **({} if on is None else {"console_outside": on})}))

    def switch(self, on):
        """What `dalan console outside on|off` leaves; its own test is below."""
        config = json.loads(self.config.read_text(encoding="utf-8"))
        self.config.write_text(json.dumps({**config, "console_outside": on}))

    def start(self):
        self.runs += 1
        self.log = self.home / f"dalan-{self.runs}.log"
        with open(self.log, "wb") as log:
            self.run = subprocess.Popen([self.program, "start"], cwd=self.home, stdin=subprocess.DEVNULL, stdout=log, stderr=log, env=contract.env(self.home, DALAN_SERVER=self.server))

    def forgotten(self):
        """The fake server holds the last poll of an ended `dalan` for a second: a request asked now would be lost with it."""
        time.sleep(1.5)

    def end(self):
        if self.run is None or self.run.poll() is not None:
            return
        if WINDOWS:  # as the service's own stop there: the whole tree
            subprocess.run(["taskkill", "/T", "/F", "/PID", str(self.run.pid)], capture_output=True)
        else:
            self.run.terminate()
        try:
            self.run.wait(30)
        except subprocess.TimeoutExpired:
            self.run.kill()
        self.forgotten()

    def logged(self, text, seconds=60, after=0):
        if not until(seconds, lambda: text.encode() in self.log.read_bytes()[after:]):
            raise AssertionError(f"not in the log after {seconds} s: {text!r}; the log: {self.log.read_bytes()[after:][-2000:]!r}")

    def state(self, cookie):
        """The page's own data for this login, and that the session is in its list."""
        status, _, body = self.request("mypc", "/api/state", Cookie=cookie)
        if status != 200:
            raise AssertionError(f"/api/state: {status} {body[:300]!r}; the log: {self.log.read_bytes()[-2000:]!r}")
        s = json.loads(body)
        sessions = self.request("mypc", "/api/sessions", Cookie=cookie)[2]
        archived = json.loads(said(self.program, "console", "sessions", SID, "--json", home=self.home))[SID]["archived"]
        return s["server_version"], {"user": s["user"], "login": s["csrf"], "accounts": [(a["name"], a["label"], a["added"]) for a in s["accounts"]],
                                     "projects": [(p["name"], p["folders"]) for p in s["projects"]], "session": SID.encode() in sessions, "archived": archived}

    def serves(self, version, cookie, seconds=60):
        """Waits until the console of this version answers this login: its data."""
        got = [None]

        def there():
            try:
                got[0] = self.state(cookie)
            except AssertionError as e:
                got[0] = (str(e), None)
            return got[0][0] == version
        if not until(seconds, there):
            raise AssertionError(f"the console {version} does not answer; last: {got[0][0]}; the log: {self.log.read_bytes()[-2000:]!r}")
        return got[0][1]

    def login(self):
        return self.opens()[1]["set-cookie"].split(";")[0]

    def outside(self):
        """The versions of the outside console on this computer."""
        folder = self.data / "console-versions"
        return sorted(p.name for p in folder.iterdir()) if folder.exists() else []


class TheBridge(unittest.TestCase):
    maxDiff = None

    def computer(self, name, program=DALAN, mode="good", **more):
        hub = Hub(mode)
        c = Computer(name, program, hub, **more)
        self.addCleanup(c.end)
        return c, hub

    def nobody_else_gets_in(self, c, cookie):
        """The five checks of the console that runs now, and that its proof is nowhere."""
        self.assertEqual(ask(c.port, visit(contract.HOST, Cookie=cookie))[0], 401)
        self.assertEqual(c.request("mypc", "/api/state", Cookie=cookie, X_Dalan_Auth_Time=None)[0], 401)
        self.assertEqual(c.request("mypc", "/api/state", host="evil.example", Cookie=cookie)[0], 401)
        self.assertEqual(c.request("mypc", "/api/state", Cookie=cookie, X_Tunnel_Proof="guess")[0], 200)  # replaced by the real one
        contract.Shop.got.clear()
        self.assertEqual(c.request("shop")[2], b"shop")
        self.assertNotIn("x-tunnel-proof", [name.lower() for name in contract.Shop.got[-1]])
        self.assertNotRegex(c.log.read_bytes(), SECRET)
        for pid, command in {c.run.pid: "", **below(c.run.pid)}.items():
            self.assertNotRegex(command.encode(), SECRET)
            self.assertNotRegex(environment(pid), SECRET)

    def test_1_from_2_217_over_the_bridge_to_the_outside_console_and_back(self):
        c, hub = self.computer("moves", OLD)
        c.start()
        cookie = c.login()
        before = c.serves("2.217.0", cookie)
        self.assertEqual((before["projects"], before["session"], before["archived"]), ([("myapp", [str(c.app)])], True, True))
        self.assertIn("work", [a[0] for a in before["accounts"]])

        # 2.217.0 has checked the bridge and named it, as its update does; its launcher stays and starts it.
        new = c.data / "versions" / BRIDGE_VERSION / Path(c.program).name
        new.parent.mkdir()
        shutil.copy2(DALAN[0], new)
        (c.data / "versions" / "current").write_text(BRIDGE_VERSION + "\n")
        kill(next(pid for pid, command in below(c.run.pid).items() if RUN.search(command)))
        c.forgotten()
        self.assertEqual(c.serves(BRIDGE_VERSION, cookie), before)
        somebody = Prober(c.port)
        self.addCleanup(somebody.over.set)

        # AGT-45: off, and nobody asks GitHub.
        time.sleep(5)
        self.assertEqual((hub.requests, c.outside(), (c.data / "console-bridge").exists()), ([], [], False))

        c.switch(True)
        c.logged(f"The console from outside, version {OUTSIDE}, is downloaded and checked.", 120)
        self.assertEqual(c.serves(BRIDGE_VERSION, cookie), before)  # it was used just now: no change under the user's hands
        file = c.data / "console-versions" / OUTSIDE / ("console.exe" if WINDOWS else "console")
        self.assertIn(hashlib.sha256(file.read_bytes()).hexdigest(), MANIFEST["files"].values())
        for path, headers in hub.requests:  # AGT-42: nothing of the user
            self.assertLessEqual({name.lower() for name in headers}, {"host", "connection"}, path)

        c.end()
        settings = {name: (c.home / "console" / name).read_bytes() for name in ("store", "key", "audit.sealed")}
        c.start()
        self.assertEqual(c.serves(OUTSIDE, cookie, 90), before)
        self.assertEqual({name: (c.home / "console" / "before-outside" / name).read_bytes() for name in settings}, settings)
        self.nobody_else_gets_in(c, cookie)
        self.assertEqual({json.dumps(s.get("locks")) for s in c.sessions}, {json.dumps({"mypc": LOCK})})  # the computer's lock stays
        self.assertTrue(until(30, lambda: "/downloads/v3/manifest.json" in c.paths), "the bridge does not look for the slim dalan (AGT-44)")

        c.switch(False)
        c.end()
        c.start()
        self.assertEqual(c.serves(BRIDGE_VERSION, cookie), before)
        self.nobody_else_gets_in(c, cookie)
        somebody.over.set()
        somebody.join()
        self.assertEqual(set(somebody.got), {401})

    def test_2_an_outside_console_that_hangs(self):
        c, _ = self.computer("hangs", on=True)
        bad = c.data / "console-versions" / "99.0.0" / ("console.exe" if WINDOWS else "console")
        bad.parent.mkdir(parents=True)
        if WINDOWS:
            shutil.copy2(Path(os.environ["SystemRoot"]) / "System32" / "cmd.exe", bad)  # it waits for its next line
        else:
            bad.write_text("#!/bin/sh\nexec sleep 600\n")
            bad.chmod(0o755)
        (c.data / "console-versions" / "current").write_text("99.0.0\n")
        begin = time.monotonic()
        c.start()
        c.logged("The console from outside, version 99.0.0, did not hold.", READY_WAIT + 30)
        self.assertGreater(time.monotonic() - begin, READY_WAIT - 5)
        cookie = c.login()
        self.assertLess(time.monotonic() - begin, READY_WAIT + 30)
        self.assertTrue(c.serves(BRIDGE_VERSION, cookie)["session"])
        self.nobody_else_gets_in(c, cookie)
        self.assertFalse([command for _, command in processes().values() if "99.0.0" in command])
        c.logged(f"the newest release, {OUTSIDE}, is not newer than 99.0.0")  # AGT-42: a lower version
        self.assertEqual(c.outside(), ["99.0.0", "current"])
        self.assertIn("inside", said(*DALAN, "console", "outside", home=c.home))

    def test_3_github_is_closed_or_gives_something_else(self):
        c, hub = self.computer("closed", mode="closed", on=True)
        c.start()
        cookie = c.login()
        for mode, line in (("closed", "The console from outside could not be downloaded"), ("signature", "the signature of its release is wrong"), ("file", f"the file of {OUTSIDE} is not the signed one")):
            with self.subTest(mode):
                hub.mode = mode
                c.logged(line)
                self.assertTrue(c.serves(BRIDGE_VERSION, cookie)["session"])
                self.assertFalse((c.data / "console-versions" / OUTSIDE / ("console.exe" if WINDOWS else "console")).exists())
                self.assertNotIn("current", c.outside())
                self.assertTrue(until(20, lambda: OUTSIDE not in c.outside()), "the refused download stays")
        hub.mode = "good"
        c.logged("is downloaded and checked", 120)
        self.assertEqual(c.outside(), sorted([OUTSIDE, "current"]))

    def test_4_the_switch_of_one_computer(self):
        c, _ = self.computer("switch")
        before = json.loads(c.config.read_text())
        self.assertIn("off", said(*DALAN, "console", "outside", home=c.home))
        said(*DALAN, "console", "outside", "on", home=c.home)
        now = json.loads(c.config.read_text())
        self.assertIs(now.pop("console_outside"), True)
        self.assertEqual((now["sites"], now["key"]), (before["sites"], before["key"]))
        self.assertIn("on", said(*DALAN, "console", "outside", home=c.home))
        said(*DALAN, "console", "outside", "off", home=c.home)
        self.assertIs(json.loads(c.config.read_text())["console_outside"], False)
        with self.assertRaises(AssertionError):
            said(*DALAN, "console", "outside", "maybe", home=c.home)

    @unittest.skipIf(WINDOWS or MAC, "it waits 10 minutes for an idle console beside the other tests: only where each has a home of its own")
    def test_9_an_idle_console_changes_with_no_restart(self):
        c = IDLE
        self.addCleanup(c.end)
        c.logged("is downloaded and checked", 120)
        c.logged(f"The console from outside, version {OUTSIDE}, runs.", QUIET + 120)
        self.assertEqual(c.serves(OUTSIDE, IDLE_COOKIE), IDLE_STATE)
        self.nobody_else_gets_in(c, IDLE_COOKIE)
        self.assertEqual(len([command for command in below(c.run.pid).values() if "start --tunnel" in command and "console-versions" not in command]), 0)


def setUpModule():
    global BRIDGE_VERSION, IDLE, IDLE_COOKIE, IDLE_STATE
    contract.setUpModule()
    BRIDGE_VERSION = version_of(DALAN)
    if not (WINDOWS or MAC):  # its 10 quiet minutes run beside the other tests
        IDLE = Computer("idle", DALAN, Hub(), on=True)
        IDLE.start()
        IDLE_COOKIE = IDLE.login()
        IDLE_STATE = IDLE.state(IDLE_COOKIE)[1]


if __name__ == "__main__":
    try:
        done = unittest.main(argv=[sys.argv[0], "-v"], exit=False)
    finally:
        shutil.rmtree(TMP, ignore_errors=True)
    if done.result.wasSuccessful():
        print("PASS DEL-27 from 2.217.0 over the bridge to the outside console and back")
    sys.exit(not done.result.wasSuccessful())
