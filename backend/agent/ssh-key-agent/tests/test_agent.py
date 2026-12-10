"""Unit tests for hostpanel-ssh-key-agent. Run: python3 -m unittest discover -s ssh-key-agent/tests"""

import base64
import contextlib
import importlib.machinery
import importlib.util
import io
import json
import os
import pwd
import shutil
import subprocess
import sys
import time
import tempfile
import threading
import unittest
from types import SimpleNamespace

AGENT_PATH = os.path.join(os.path.dirname(__file__), "..", "hostpanel-ssh-key-agent")
_loader = importlib.machinery.SourceFileLoader("agent", AGENT_PATH)
_spec = importlib.util.spec_from_loader("agent", _loader)
agent = importlib.util.module_from_spec(_spec)
_loader.exec_module(agent)


def make_key(seed):
    """A syntactically valid ED25519 public key line for a 32-byte seed value."""
    blob = b"\x00\x00\x00\x0bssh-ed25519" + b"\x00\x00\x00\x20" + bytes([seed]) * 32
    return "ssh-ed25519 " + base64.b64encode(blob).decode() + " someone@laptop"


KEY_ID_A = "11111111-1111-4111-8111-111111111111"
KEY_ID_B = "22222222-2222-4222-8222-222222222222"


class AgentTestCase(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.home_root = os.path.join(self.tmp.name, "home")
        os.makedirs(os.path.join(self.home_root, "alice"))
        self.config = {
            "min_uid": 0,
            "home_root": os.path.realpath(self.home_root),
            "deny_accounts": {"root"},
            "max_keys": 3,
            "audit_log": os.path.join(self.tmp.name, "audit.log"),
            "lock_dir": os.path.join(self.tmp.name, "locks"),
        }
        me = pwd.getpwuid(os.geteuid())
        self.shell = "/bin/bash"
        home = os.path.join(self.home_root, "alice")

        self.shadow = {"alice": "$6$salt$hash"}
        self.groups = {}

        def fake_getpwnam(name):
            if name != "alice":
                raise KeyError(name)
            return pwd.struct_passwd(("alice", "x", me.pw_uid, max(me.pw_gid, 1), "", home, self.shell))

        def fake_getspnam(name):
            if name not in self.shadow:
                raise KeyError(name)
            return SimpleNamespace(sp_pwdp=self.shadow[name])

        def fake_getgrnam(name):
            if name not in self.groups:
                raise KeyError(name)
            return SimpleNamespace(gr_mem=self.groups[name], gr_gid=424242)

        self._orig = agent.resolve_account
        agent.resolve_account = lambda name, config, **_: self._orig(
            name, config, getpwnam=fake_getpwnam, getspnam=fake_getspnam, getgrnam=fake_getgrnam, run=self.run)
        self.run = None

    def tearDown(self):
        agent.resolve_account = self._orig
        self.tmp.cleanup()

    def call(self, **request):
        request.setdefault("v", 1)
        return agent.handle(json.dumps(request), self.config)

    def authorized_keys(self):
        with open(os.path.join(self.home_root, "alice", ".ssh", "authorized_keys")) as handle:
            return handle.read()


class KeyParsingTests(unittest.TestCase):
    def test_valid_key_has_openssh_fingerprint(self):
        _, fingerprint = agent.parse_ed25519(make_key(7))
        self.assertTrue(fingerprint.startswith("SHA256:"))
        self.assertEqual(len(fingerprint), len("SHA256:") + 43)

    def test_rejects_other_algorithms_and_garbage(self):
        for bad in ["ssh-rsa AAAAB3NzaC1yc2E= x", "ssh-ed25519 !!!", "", "ssh-ed25519 " + "A" * 68,
                    make_key(1) + "\nssh-ed25519 injected", "-----BEGIN OPENSSH PRIVATE KEY-----"]:
            with self.assertRaises(agent.AgentError, msg=bad):
                agent.parse_ed25519(bad)


class OperationTests(AgentTestCase):
    def test_add_list_revoke_roundtrip(self):
        added = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertTrue(added["ok"], added)
        self.assertNotIn("someone@laptop", self.authorized_keys())
        self.assertIn("hostpanel:" + KEY_ID_A, self.authorized_keys())
        listed = self.call(op="list", account="alice")
        self.assertEqual([k["key_id"] for k in listed["keys"]], [KEY_ID_A])
        self.assertEqual(listed["keys"][0]["fingerprint"], added["fingerprint"])
        revoked = self.call(op="revoke", account="alice", key_id=KEY_ID_A)
        self.assertTrue(revoked["changed"])
        self.assertNotIn(KEY_ID_A, self.authorized_keys())

    def test_permissions_are_private(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        ssh_dir = os.path.join(self.home_root, "alice", ".ssh")
        self.assertEqual(os.stat(ssh_dir).st_mode & 0o777, 0o700)
        self.assertEqual(os.stat(os.path.join(ssh_dir, "authorized_keys")).st_mode & 0o777, 0o600)

    def test_add_is_idempotent_for_same_key_id(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        again = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertTrue(again["ok"])
        self.assertFalse(again["changed"])
        self.assertEqual(self.authorized_keys().count("ssh-ed25519"), 1)

    def test_duplicate_key_under_new_id_refused(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        dup = self.call(op="add", account="alice", key_id=KEY_ID_B, public_key=make_key(1))
        self.assertEqual(dup["error"], "duplicate_key")

    def test_add_with_sources_writes_the_from_option_and_lists_the_key(self):
        added = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1),
                          **{"from": ["203.0.113.7", "198.51.100.0/24"]})
        self.assertTrue(added["ok"], added)
        self.assertTrue(self.authorized_keys().startswith('from="203.0.113.7,198.51.100.0/24" ssh-ed25519 '))
        self.assertTrue(self.authorized_keys().rstrip().endswith("hostpanel:" + KEY_ID_A))
        listed = self.call(op="list", account="alice")
        self.assertEqual([k["key_id"] for k in listed["keys"]], [KEY_ID_A])
        self.assertEqual(listed["unmanaged_keys"], 0)
        self.assertTrue(self.call(op="revoke", account="alice", key_id=KEY_ID_A)["changed"])
        self.assertNotIn(KEY_ID_A, self.authorized_keys())

    def test_add_with_the_same_sources_is_idempotent_and_with_other_sources_conflicts(self):
        sources = {"from": ["203.0.113.7"]}
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1), **sources)
        again = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1), **sources)
        self.assertFalse(again["changed"])
        other = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1), **{"from": ["203.0.113.8"]})
        self.assertEqual(other["error"], "key_id_conflict")
        none = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertEqual(none["error"], "key_id_conflict")
        self.assertEqual(self.authorized_keys().count("ssh-ed25519"), 1)

    def test_invalid_sources_are_refused_and_write_nothing(self):
        bad = [[], "203.0.113.7", ["*.example.com"], ["example.com"], ["203.0.113.7", "203.0.113.7"], ["198.51.100.5/24"],
               ["203.0.113.256"], ["010.0.0.1"], ["203.0.113.0/033"], ["::1.2.3.4"], ["fe80::1%eth0"], ['1.2.3.4"'],
               ["!203.0.113.7"], [7], ["203.0.113.7/"], ["1.2.3.4/33"], ["2001:db8::/129"], ["203.0.113.7\n"],
               ["10.0.0.%d" % n for n in range(17)]]
        for sources in bad:
            with self.subTest(sources=sources):
                result = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1), **{"from": sources})
                self.assertEqual(result["error"], "invalid_request")
        self.assertFalse(os.path.exists(os.path.join(self.home_root, "alice", ".ssh", "authorized_keys")))

    def test_valid_sources_are_accepted(self):
        for sources in (["203.0.113.7"], ["0.0.0.0/0"], ["::/0"], ["2001:db8::1", "2001:DB8:1::/48"], ["10.0.0.%d" % n for n in range(16)]):
            with self.subTest(sources=sources):
                self.assertTrue(agent.is_source_list(sources))

    def test_a_duplicate_key_with_sources_is_still_a_duplicate(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1), **{"from": ["203.0.113.7"]})
        dup = self.call(op="add", account="alice", key_id=KEY_ID_B, public_key=make_key(1))
        self.assertEqual(dup["error"], "duplicate_key")

    def test_a_from_option_that_is_not_ours_is_unmanaged(self):
        ssh_dir = os.path.join(self.home_root, "alice", ".ssh")
        os.makedirs(ssh_dir)
        with open(os.path.join(ssh_dir, "authorized_keys"), "w") as handle:
            handle.write('from="*.example.com" ssh-ed25519 AAAA hostpanel:%s\n' % KEY_ID_A)
        self.assertEqual(self.call(op="list", account="alice")["keys"], [])

    def write_host_key(self, content):
        """Points the agent at a host key file with this content and returns its path."""
        path = os.path.join(self.tmp.name, "host.pub")
        with open(path, "w") as handle:
            handle.write(content)
        self.config["host_key_file"] = path
        return path

    def test_ping_and_add_report_the_host_key_without_its_comment(self):
        blob = make_key(9).split()[1]
        self.write_host_key("ssh-ed25519 %s root@server\n" % blob)
        self.assertEqual(self.call(op="ping")["host_key"], "ssh-ed25519 " + blob)
        added = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertEqual(added["host_key"], "ssh-ed25519 " + blob)

    def test_no_host_key_is_reported_when_the_file_is_unusable(self):
        for content in ("", "ssh-rsa AAAAB3NzaC1yc2E= root@server\n", "%s\n%s\n" % (make_key(8), make_key(9)), "garbage"):
            with self.subTest(content=content):
                self.write_host_key(content)
                self.assertNotIn("host_key", self.call(op="ping"))
        self.config["host_key_file"] = os.path.join(self.tmp.name, "missing.pub")
        self.assertNotIn("host_key", self.call(op="ping"))
        self.config["host_key_file"] = ""
        self.assertNotIn("host_key", self.call(op="ping"))

    def test_profiles_name_the_default_host_key_file(self):
        root = os.path.join(os.path.dirname(__file__), "..", "profiles")
        self.assertEqual(agent.load_config(os.path.join(root, "generic-linux.conf"))["host_key_file"], "/etc/ssh/ssh_host_ed25519_key.pub")

    def test_unmanaged_keys_are_preserved_and_never_listed(self):
        ssh_dir = os.path.join(self.home_root, "alice", ".ssh")
        os.mkdir(ssh_dir, 0o700)
        with open(os.path.join(ssh_dir, "authorized_keys"), "w") as handle:
            handle.write(make_key(9) + "\n")
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.call(op="revoke", account="alice", key_id=KEY_ID_A)
        listed = self.call(op="list", account="alice")
        self.assertEqual(listed["keys"], [])
        self.assertEqual(listed["unmanaged_keys"], 1)
        self.assertIn("someone@laptop", self.authorized_keys())

    def test_max_keys_enforced(self):
        for i, seed in enumerate([1, 2, 3]):
            self.call(op="add", account="alice", key_id="%08d-1111-4111-8111-111111111111" % i, public_key=make_key(seed))
        over = self.call(op="add", account="alice", key_id=KEY_ID_B, public_key=make_key(4))
        self.assertEqual(over["error"], "too_many_keys")

    def test_revoke_unknown_is_noop(self):
        result = self.call(op="revoke", account="alice", key_id=KEY_ID_B)
        self.assertTrue(result["ok"])
        self.assertFalse(result["changed"])

    def test_shell_disabled_refuses_add_but_reports_status(self):
        self.shell = "/sbin/nologin"
        self.assertEqual(self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))["error"], "ssh_disabled")
        self.assertFalse(self.call(op="status", account="alice")["shell_enabled"])

    def test_audit_log_records_fingerprint_not_key(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        with open(self.config["audit_log"]) as handle:
            line = json.loads(handle.read().splitlines()[-1])
        self.assertEqual(line["outcome"], "ok")
        self.assertTrue(line["fingerprint"].startswith("SHA256:"))
        self.assertNotIn("public_key", line)

    def test_concurrent_adds_lose_nothing(self):
        ids = ["%08d-2222-4222-8222-222222222222" % i for i in range(3)]
        threads = [threading.Thread(target=self.call, kwargs=dict(op="add", account="alice", key_id=k, public_key=make_key(10 + i)))
                   for i, k in enumerate(ids)]
        [t.start() for t in threads]
        [t.join() for t in threads]
        self.assertEqual(sorted(k["key_id"] for k in self.call(op="list", account="alice")["keys"]), sorted(ids))


class BoundaryTests(AgentTestCase):
    def test_symlinked_ssh_dir_refused(self):
        target = os.path.join(self.tmp.name, "elsewhere")
        os.mkdir(target)
        os.symlink(target, os.path.join(self.home_root, "alice", ".ssh"))
        result = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertFalse(result["ok"])
        self.assertEqual(os.listdir(target), [])

    def test_symlinked_authorized_keys_refused(self):
        ssh_dir = os.path.join(self.home_root, "alice", ".ssh")
        os.mkdir(ssh_dir, 0o700)
        victim = os.path.join(self.tmp.name, "victim")
        open(victim, "w").close()
        os.symlink(victim, os.path.join(ssh_dir, "authorized_keys"))
        result = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.assertEqual(result["error"], "unsafe_path")
        self.assertEqual(os.path.getsize(victim), 0)

    def test_bad_account_names_refused(self):
        for name in ["../etc", "root", "Alice", "a b", "alice;id", "", "x" * 40, "bob"]:
            result = self.call(op="list", account=name)
            self.assertFalse(result["ok"], name)

    def test_unknown_fields_and_ops_refused(self):
        self.assertEqual(self.call(op="list", account="alice", path="/etc")["error"], "invalid_request")
        self.assertEqual(self.call(op="exec", account="alice")["error"], "unknown_operation")
        self.assertEqual(agent.handle(json.dumps({"v": 2, "op": "ping"}), self.config)["error"], "unsupported_version")
        self.assertEqual(agent.handle("not json", self.config)["error"], "invalid_request")

    def test_bad_key_id_refused(self):
        result = self.call(op="revoke", account="alice", key_id="../../x")
        self.assertEqual(result["error"], "invalid_request")

    def test_home_outside_root_refused(self):
        me = pwd.getpwuid(os.geteuid())
        entry = pwd.struct_passwd(("alice", "x", me.pw_uid, 1, "", "/etc", "/bin/bash"))
        with self.assertRaises(agent.AgentError):
            self._orig("alice", self.config, getpwnam=lambda _n: entry, getspnam=lambda _n: SimpleNamespace(sp_pwdp="x"))

    def test_ping(self):
        self.assertEqual(self.call(op="ping")["agent_version"], agent.AGENT_VERSION)

    def test_ping_without_a_php_versions_helper_offers_no_php(self):
        self.assertEqual(self.call(op="ping")["php_versions"], [])

    def test_ping_reports_provider_and_binding(self):
        self.config["provider"] = "generic-linux"
        self.config["binding"] = KEY_ID_A
        pong = self.call(op="ping")
        self.assertEqual((pong["provider"], pong["binding"]), ("generic-linux", KEY_ID_A))

    def test_profiles_load_and_bad_binding_refused(self):
        root = os.path.join(os.path.dirname(__file__), "..", "profiles")
        loaded = agent.load_config(os.path.join(root, "generic-linux.conf"))
        self.assertEqual(loaded["binding"], "")
        broken = os.path.join(self.tmp.name, "broken.conf")
        with open(broken, "w") as handle:
            handle.write("[agent]\nbinding = ../../etc\n")
        with self.assertRaises(agent.AgentError):
            agent.load_config(broken)


    def test_the_jail_sections_and_extras_come_from_the_profile_not_the_agent(self):
        root = os.path.join(os.path.dirname(__file__), "..", "profiles")
        bare = agent.load_config(os.path.join(self.tmp.name, "absent.conf"))
        self.assertEqual((bare["jail_sections"], bare["jail_extras"]), ([], []))
        generic = agent.load_config(os.path.join(root, "generic-linux.conf"))
        self.assertEqual(generic["jail_sections"], ["basicshell", "extendedshell", "editors", "netutils", "terminfo"])
        self.assertEqual(generic["jail_extras"], [])


class PolicyTests(AgentTestCase):
    """Per-server policy: suspension, group, opt-in list and the panel account check."""

    def test_suspended_account_cannot_receive_keys_but_can_be_cleaned(self):
        self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        self.shadow["alice"] = "!$6$salt$hash"  # usermod -L
        self.assertEqual(self.call(op="add", account="alice", key_id=KEY_ID_B, public_key=make_key(2))["error"], "account_suspended")
        status = self.call(op="status", account="alice")
        self.assertFalse(status["shell_enabled"])
        self.assertEqual(status["reason"], "account_suspended")
        self.assertTrue(self.call(op="revoke", account="alice", key_id=KEY_ID_A)["changed"])

    def test_no_password_is_not_a_lock(self):
        self.shadow["alice"] = "!!"
        self.assertTrue(self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))["ok"])

    def test_group_required(self):
        self.config["ssh_group"] = "sftp-ssh"
        self.groups["sftp-ssh"] = []
        self.assertEqual(self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))["error"], "account_not_eligible")
        self.groups["sftp-ssh"] = ["alice"]
        self.assertTrue(self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))["ok"])

    def test_eligible_list_must_be_root_owned_and_name_the_account(self):
        path = os.path.join(self.tmp.name, "eligible.conf")
        with open(path, "w") as handle:
            handle.write("bob\n")
        self.config["eligible_list"] = path
        result = self.call(op="add", account="alice", key_id=KEY_ID_A, public_key=make_key(1))
        # Not root-owned in the test sandbox: refused as a fault, never treated as permission.
        self.assertFalse(result["ok"])
        if os.geteuid() != 0:
            self.assertEqual(result["error"], "internal_error")

    def test_account_check_command(self):
        self.config["account_check_command"] = "/usr/local/libexec/check"
        calls = []

        def run(argv, **kwargs):
            calls.append((argv, kwargs.get("env")))
            return SimpleNamespace(returncode=self.check_code)

        self.run = run
        self.check_code = 1
        self.assertEqual(self.call(op="list", account="alice")["error"], "account_not_found")
        self.check_code = 0
        self.assertTrue(self.call(op="list", account="alice")["ok"])
        self.check_code = 5
        self.assertEqual(self.call(op="list", account="alice")["error"], "internal_error")
        self.assertEqual(calls[0][0], ["/usr/local/libexec/check", "alice"])
        self.assertEqual(calls[0][1], {"PATH": "/usr/bin:/bin"})

    def test_relative_check_command_refused(self):
        self.config["account_check_command"] = "check"
        self.assertEqual(self.call(op="list", account="alice")["error"], "internal_error")



class JailEnrolTests(AgentTestCase):
    """jail_enrol: the first key jails the account for SSH, the last managed key withdraws it."""

    def setUp(self):
        super().setUp()
        self.shell = "/sbin/nologin"
        self.jail_root = os.path.join(self.tmp.name, "jail")
        self.unit_dir = os.path.join(self.tmp.name, "units")
        os.makedirs(self.unit_dir)
        self.config.update({
            "jail_enrol": True,
            "jail_root": self.jail_root,
            "jail_group": "sftp-ssh",
            "jail_sections": ["basicshell", "editors"],
            "jail_shell": "/bin/bash",
            "systemd_unit_dir": self.unit_dir,
        })
        self.groups["sftp-ssh"] = []
        self.calls = []
        # The jailkit catalogue defining the sections above, so check_config finds none missing unless a test says so.
        self.jailkit_ini = self.host_file("jk_init.ini", "[basicshell]\nlibraries = x\n\n[editors]\n")
        self._jailkit_ini = agent.JAILKIT_INI
        agent.JAILKIT_INI = self.jailkit_ini

        def jail_run(argv, **kwargs):
            self.calls.append(argv)
            self.assertEqual(kwargs.get("env"), {"PATH": "/usr/sbin:/usr/bin:/sbin:/bin"})
            self.assertTrue(os.path.isabs(argv[0]))
            if argv[0] == "/usr/sbin/jk_init":
                os.makedirs(os.path.join(argv[argv.index("-j") + 1], "etc"), exist_ok=True)
            if argv[0] == "/usr/sbin/jk_cp":
                # Copies like jk_cp does: the host path recreated under the jail, times kept.
                jail = argv[argv.index("-j") + 1]
                for source in argv[argv.index("-j") + 2:]:
                    target = os.path.join(jail, source.lstrip("/"))
                    if os.path.isdir(source):
                        shutil.copytree(source, target, symlinks=True, dirs_exist_ok=True)
                    else:
                        os.makedirs(os.path.dirname(target), exist_ok=True)
                        shutil.copy2(source, target)
            if argv[0] == "/usr/bin/systemd-escape":
                return SimpleNamespace(returncode=0, stdout=argv[-1].strip("/").replace("/", "-") + ".mount")
            if argv[:2] == ["/usr/sbin/usermod", "-aG"]:
                self.groups["sftp-ssh"].append(argv[-1])
            if argv[:2] == ["/usr/sbin/usermod", "-s"]:
                self.shell = argv[2]
            if argv[0] == "/usr/bin/gpasswd":
                self.groups["sftp-ssh"].remove(argv[2])
            return SimpleNamespace(returncode=0, stdout="")

        agent.JAIL_RUN = jail_run

    def tearDown(self):
        agent.JAIL_RUN = subprocess.run
        agent.JAILKIT_INI = self._jailkit_ini
        super().tearDown()

    def add(self, seed=1, key_id=KEY_ID_A):
        return self.call(op="add", account="alice", key_id=key_id, public_key=make_key(seed))

    def test_not_yet_enrolled_account_reports_ssh_available(self):
        status = self.call(op="status", account="alice")
        self.assertTrue(status["shell_enabled"])
        self.assertEqual(self.calls, [])

    def test_first_key_builds_jail_mount_group_and_shell(self):
        self.assertTrue(self.add()["ok"])
        programs = [c[0] for c in self.calls]
        self.assertIn("/usr/sbin/jk_init", programs)
        jk = next(c for c in self.calls if c[0] == "/usr/sbin/jk_init")
        self.assertEqual(jk[jk.index("-j") + 1], os.path.join(self.jail_root, "alice"))
        self.assertEqual(jk[-2:], ["basicshell", "editors"])
        self.assertIn(["/usr/sbin/usermod", "-aG", "sftp-ssh", "alice"], self.calls)
        self.assertIn(["/usr/sbin/usermod", "-s", "/bin/bash", "alice"], self.calls)
        self.assertTrue(os.path.isdir(os.path.join(self.jail_root, "alice", "home", "alice")))
        units = os.listdir(self.unit_dir)
        self.assertEqual(len(units), 1)
        with open(os.path.join(self.unit_dir, units[0])) as handle:
            unit = handle.read()
        self.assertIn("What=" + self.config["home_root"] + "/alice", unit)
        self.assertIn("Where=" + os.path.join(self.jail_root, "alice", "home", "alice"), unit)
        self.assertIn("Options=bind", unit)
        self.assertIn(["/usr/bin/systemctl", "enable", "--now", units[0]], self.calls)
        with open(os.path.join(self.jail_root, "alice", "etc", "passwd")) as handle:
            self.assertIn("alice:x:", handle.read())
        self.assertTrue(self.call(op="status", account="alice")["shell_enabled"])

    def jk_cp_calls(self):
        return [c for c in self.calls if c[0] == "/usr/sbin/jk_cp"]

    def host_file(self, name, text="x"):
        path = os.path.join(self.tmp.name, "host", name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w") as handle:
            handle.write(text)
        return path

    def test_jail_gets_login_comforts(self):
        # Missing in a bare jailkit tree: uname (a profile.d script calls it at login)
        # and /etc/bashrc (where `ll` is defined). Only paths present on the host are copied.
        extra = self.host_file("bashrc")
        missing = os.path.join(self.tmp.name, "absent")
        self.config["jail_extras"] = [extra, missing]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        cp = self.jk_cp_calls()
        self.assertEqual(len(cp), 1)
        self.assertEqual(cp[0][:4], ["/usr/sbin/jk_cp", "-f", "-j", os.path.join(self.jail_root, "alice")])
        self.assertEqual(cp[0][4:], [extra])

    def test_extra_added_later_reaches_a_built_jail(self):
        first = self.host_file("bashrc")
        self.config["jail_extras"] = [first]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        later = self.host_file("uname")
        self.config["jail_extras"] = [first, later]
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        cp = self.jk_cp_calls()
        self.assertEqual(len(cp), 1, "a jail built before an extra was added gets it on the next key")
        self.assertEqual(cp[0][4:], [later], "only the extra the jail lacks is copied")

    def ensure_website(self):
        """ensure-website with the provider helper stood in by a successful one."""
        original = agent.run_ops_helper
        agent.run_ops_helper = lambda request, config: {"changed": True}
        try:
            return self.call(op="ensure-website", account="alice", hostname="app.example.com", docroot="public_html")
        finally:
            agent.run_ops_helper = original

    def test_ensure_website_brings_a_php_cli_installed_later_into_a_jailed_account(self):
        first = self.host_file("bashrc")
        self.config["jail_extras"] = [first]
        self.assertTrue(self.add()["ok"])
        php = self.host_file("php-fpm85/php")
        self.config["jail_extras"] = [first, php]
        self.calls.clear()
        self.assertTrue(self.ensure_website()["ok"])
        self.assertEqual([c[4:] for c in self.jk_cp_calls()], [[php]])
        self.assertNotIn("/usr/sbin/jk_init", [c[0] for c in self.calls])
        self.calls.clear()
        self.assertTrue(self.ensure_website()["ok"])
        self.assertEqual(self.calls, [], "an up to date jail costs no copy")

    def test_ensure_website_never_jails_an_account_that_is_not(self):
        self.config["jail_extras"] = [self.host_file("bashrc")]
        self.assertTrue(self.ensure_website()["ok"])
        self.assertEqual(self.calls, [])
        self.assertFalse(os.path.exists(self.jail_root))

    def test_ensure_website_fails_when_the_jail_cannot_be_refreshed(self):
        self.assertTrue(self.add()["ok"])
        shutil.rmtree(os.path.join(self.jail_root, "alice", "etc"))
        self.calls.clear()
        self.assertEqual(self.ensure_website()["error"], "internal_error")
        self.assertEqual(self.calls, [])
        with open(self.config["audit_log"]) as handle:
            self.assertEqual(json.loads(handle.read().splitlines()[-1])["outcome"], "internal_error")

    def test_extras_already_in_the_jail_are_not_copied_again(self):
        # jk_cp resolves and copies every binary's libraries: with git and its helpers in the list
        # that took ~20 s of CPU per key on a slow host, longer than HostPanel waits for one SSH call.
        tree = os.path.join(self.tmp.name, "host", "git-core")
        os.makedirs(os.path.join(tree, "mergetools"))
        for name in ("git-add", "mergetools/vimdiff"):
            with open(os.path.join(tree, name), "w") as handle:
                handle.write("bin")
        os.symlink("git-add", os.path.join(tree, "git-stage"))
        self.config["jail_extras"] = [self.host_file("bashrc"), tree]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        self.assertEqual(self.jk_cp_calls(), [])

    def test_extra_changed_on_the_host_is_copied_again(self):
        unchanged = self.host_file("bashrc")
        updated = self.host_file("rsync", "v1")
        tree = os.path.join(self.tmp.name, "host", "zoneinfo")
        os.makedirs(tree)
        zone = os.path.join(tree, "Yerevan")
        with open(zone, "w") as handle:
            handle.write("old")
        self.config["jail_extras"] = [unchanged, updated, tree]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        later = time.time() + 60
        with open(updated, "w") as handle:
            handle.write("v2, a package update")
        os.utime(updated, (later, later))
        with open(zone, "w") as handle:
            handle.write("new rules")
        os.utime(zone, (later, later))
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        cp = self.jk_cp_calls()
        self.assertEqual(len(cp), 1)
        self.assertEqual(cp[0][4:], [updated, tree])

    def test_a_copy_whose_time_lost_its_fraction_is_not_stale(self):
        # jk_cp keeps a file's time but drops the fraction of a second (seen on real hosts), so a copy
        # is up to date when its whole second is not older than the host's.
        extra = self.host_file("bashrc")
        os.utime(extra, (1792956992.5939536, 1792956992.5939536))
        self.config["jail_extras"] = [extra]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        copy = os.path.join(self.jail_root, "alice", extra.lstrip("/"))
        os.utime(copy, (1792956992.0, 1792956992.0))
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        self.assertEqual(self.jk_cp_calls(), [])

    def test_a_file_missing_inside_a_copied_directory_is_copied_again(self):
        tree = os.path.join(self.tmp.name, "host", "pki")
        os.makedirs(tree)
        with open(os.path.join(tree, "cert.pem"), "w") as handle:
            handle.write("pem")
        self.config["jail_extras"] = [tree]
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        with open(os.path.join(tree, "new.pem"), "w") as handle:
            handle.write("pem")
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        self.assertEqual([c[4:] for c in self.jk_cp_calls()], [[tree]])

    def test_extra_holding_private_keys_is_refused(self):
        # A host listing /etc/pki/tls would copy its private/ directory with the server's TLS keys.
        tree = os.path.join(self.tmp.name, "host", "tls")
        os.makedirs(os.path.join(tree, "private"))
        with open(os.path.join(tree, "private", "site.pem"), "w") as handle:
            handle.write("key")
        self.config["jail_extras"] = [self.host_file("bashrc"), tree]
        self.assertEqual(self.add()["error"], "internal_error")
        self.assertEqual(self.jk_cp_calls(), [])
        self.assertNotIn("/usr/sbin/jk_init", [c[0] for c in self.calls])
        self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [tree])

    def test_private_key_file_kinds_are_refused(self):
        for name in ("ssh_host_ed25519_key", "privkey.pem", "privkey1.pem", "store.p12", "store.pfx", "store.jks", "A.KEY"):
            self.config["jail_extras"] = [self.host_file(os.path.join("kinds", name))]
            self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), self.config["jail_extras"], name)

    def test_public_material_is_accepted(self):
        for name in ("ssh_host_ed25519_key.pub", "fullchain.pem", "ca-bundle.crt", "cert.pem"):
            self.config["jail_extras"] = [self.host_file(os.path.join("public", name))]
            self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [], name)

    def test_symlinks_into_private_material_are_refused(self):
        private = os.path.join(self.tmp.name, "host", "private")
        os.makedirs(private)
        with open(os.path.join(private, "site.pem"), "w") as handle:
            handle.write("key")
        file_link = os.path.join(self.tmp.name, "host", "link.pem")
        os.symlink(os.path.join(private, "site.pem"), file_link)
        certs = os.path.join(self.tmp.name, "host", "certs")
        os.makedirs(certs)
        os.symlink(private, os.path.join(certs, "inner"))
        for extra in (file_link, certs):
            self.config["jail_extras"] = [extra]
            self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [extra])

    def test_symlink_loop_terminates(self):
        certs = os.path.join(self.tmp.name, "host", "loop")
        os.makedirs(certs)
        os.symlink(certs, os.path.join(certs, "self"))
        self.config["jail_extras"] = [certs]
        self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [])

    def test_check_config_exit_codes_and_output(self):
        tree = os.path.join(self.tmp.name, "host", "tls")
        os.makedirs(os.path.join(tree, "private"))
        original = agent.load_config
        try:
            for extras, code in (([self.host_file("bashrc")], 0), ([tree], 1)):
                self.config["jail_extras"] = extras
                agent.load_config = lambda: self.config
                out, err = io.StringIO(), io.StringIO()
                with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                    self.assertEqual(agent.check_config(), code)
                self.assertEqual(err.getvalue(), "")
                self.assertEqual(bool(out.getvalue()), code == 1)
                if code == 1:
                    self.assertIn(tree, out.getvalue())
                    for path in agent.SAFE_TRUST_PATHS:
                        self.assertIn(path, out.getvalue())

            def unreadable():
                raise agent.AgentError("internal_error", "bad config")

            agent.load_config = unreadable
            out, err = io.StringIO(), io.StringIO()
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                self.assertEqual(agent.check_config(), 2)
            self.assertEqual(out.getvalue(), "")
            self.assertIn("bad config", err.getvalue())
        finally:
            agent.load_config = original

    def test_check_config_flag_returns_before_stdin_and_alarm(self):
        original = (agent.sys.argv, agent.sys.stdin, agent.signal.signal, agent.check_config)
        agent.sys.argv = ["agent", "--check-config"]
        agent.sys.stdin = None  # reading it would fail
        agent.signal.signal = lambda *args: self.fail("alarm handler installed")
        agent.check_config = lambda: 7
        try:
            self.assertEqual(agent.main(), 7)
        finally:
            agent.sys.argv, agent.sys.stdin, agent.signal.signal, agent.check_config = original

    def test_key_file_extra_is_refused_and_certs_are_accepted(self):
        certs = os.path.join(self.tmp.name, "host", "certs")
        os.makedirs(certs)
        with open(os.path.join(certs, "ca-bundle.crt"), "w") as handle:
            handle.write("pem")
        self.config["jail_extras"] = [certs]
        self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [])
        key = self.host_file("server.key")
        self.config["jail_extras"] = [certs, key]
        self.assertEqual(agent.unsafe_jail_extras(self.config["jail_extras"]), [key])

    def install_jail_extras_helper(self, lines, exit_code=0):
        """Installs a stand-in `jail-extras` helper that records its arguments, prints the lines and exits with the code."""
        helper_dir = os.path.join(self.tmp.name, "libexec")
        os.makedirs(helper_dir, exist_ok=True)
        self.config["helper_dir"] = helper_dir
        args_file = os.path.join(self.tmp.name, "jail-extras-args")
        path = os.path.join(helper_dir, "jail-extras")
        with open(path, "w") as handle:
            handle.write("#!/bin/sh\necho \"$@\" > '%s'\nprintf '%%s\\n' %s\nexit %d\n"
                         % (args_file, " ".join("'%s'" % line for line in lines), exit_code))
        os.chmod(path, 0o755)
        return args_file

    def test_helper_paths_are_unioned_with_the_configured_extras(self):
        configured = self.host_file("bashrc")
        listed = self.host_file("flock")
        args_file = self.install_jail_extras_helper([listed, configured, "relative/path", "/with space/x"])
        self.config["jail_extras"] = [configured]
        self.assertEqual(agent.jail_extras(self.config), [configured, listed])
        with open(args_file) as handle:
            self.assertEqual(handle.read().split(), list(agent.SAFE_TRUST_PATHS))
        self.assertTrue(self.add()["ok"])
        self.assertEqual(self.jk_cp_calls()[0][4:], [configured, listed])

    def test_a_server_without_the_helper_or_with_a_failing_one_keeps_the_configured_extras(self):
        configured = self.host_file("bashrc")
        self.config["jail_extras"] = [configured]
        self.assertEqual(agent.jail_extras(self.config), [configured])
        self.install_jail_extras_helper([self.host_file("flock")], exit_code=1)
        self.assertEqual(agent.jail_extras(self.config), [configured])

    def test_private_key_check_runs_over_the_helper_paths_too(self):
        tree = os.path.join(self.tmp.name, "host", "tls")
        os.makedirs(os.path.join(tree, "private"))
        self.install_jail_extras_helper([self.host_file("flock"), tree])
        self.config["jail_extras"] = [self.host_file("bashrc")]
        self.assertEqual(self.add()["error"], "internal_error")
        self.assertEqual(self.jk_cp_calls(), [])
        self.assertNotIn("/usr/sbin/jk_init", [c[0] for c in self.calls])
        self.assertEqual(agent.unsafe_jail_extras(agent.jail_extras(self.config)), [tree])

    def test_enrolment_without_jail_sections_is_refused(self):
        self.config["jail_sections"] = []
        self.assertEqual(self.add()["error"], "internal_error")
        self.assertEqual(self.calls, [])

    def check_config_output(self):
        """Runs check_config against self.config and returns (exit code, stdout)."""
        original = agent.load_config
        agent.load_config = lambda: self.config
        out = io.StringIO()
        try:
            with contextlib.redirect_stdout(out):
                code = agent.check_config()
        finally:
            agent.load_config = original
        return code, out.getvalue()

    def test_check_config_flags_a_private_key_that_only_the_helper_lists(self):
        tree = os.path.join(self.tmp.name, "host", "tls")
        os.makedirs(os.path.join(tree, "private"))
        self.install_jail_extras_helper([tree])
        self.config["jail_enrol"] = False
        code, out = self.check_config_output()
        self.assertEqual(code, 1)
        self.assertIn(tree, out)

    def test_check_config_warns_for_each_jail_section_missing_from_jailkit(self):
        ini = self.jailkit_ini
        self.config["jail_sections"] = ["basicshell", "editors", "extendedshell", "terminfo"]
        code, out = self.check_config_output()
        self.assertEqual(code, 1)
        self.assertEqual(out.splitlines(), ["jail section extendedshell is missing from " + ini,
                                            "jail section terminfo is missing from " + ini])
        self.config["jail_sections"] = ["basicshell", "editors"]
        self.assertEqual(self.check_config_output(), (0, ""))
        agent.JAILKIT_INI = os.path.join(self.tmp.name, "no-jailkit.ini")
        code, out = self.check_config_output()
        self.assertEqual(code, 1)
        self.assertIn("jailkit is not installed", out)
        self.config["jail_enrol"] = False
        self.assertEqual(self.check_config_output(), (0, ""))

    def test_enrolment_is_idempotent(self):
        self.assertTrue(self.add(1, KEY_ID_A)["ok"])
        self.calls.clear()
        self.assertTrue(self.add(2, KEY_ID_B)["ok"])
        self.assertNotIn("/usr/sbin/jk_init", [c[0] for c in self.calls])
        self.assertFalse([c for c in self.calls if c[0] == "/usr/sbin/usermod"])
        with open(os.path.join(self.jail_root, "alice", "etc", "passwd")) as handle:
            self.assertEqual(handle.read().count("alice:x:"), 1)

    def test_last_managed_key_withdraws_group_and_shell(self):
        self.add(1, KEY_ID_A)
        self.add(2, KEY_ID_B)
        self.calls.clear()
        self.call(op="revoke", account="alice", key_id=KEY_ID_A)
        self.assertEqual(self.calls, [])
        self.call(op="revoke", account="alice", key_id=KEY_ID_B)
        self.assertIn(["/usr/bin/gpasswd", "-d", "alice", "sftp-ssh"], self.calls)
        self.assertIn(["/usr/sbin/usermod", "-s", "/sbin/nologin", "alice"], self.calls)
        self.assertNotIn("alice", self.groups["sftp-ssh"])
        self.assertTrue(os.path.isdir(os.path.join(self.jail_root, "alice")))

    def test_withdrawal_spares_hand_installed_keys_and_other_shells(self):
        self.add()
        with open(os.path.join(self.home_root, "alice", ".ssh", "authorized_keys"), "a") as handle:
            handle.write(make_key(9) + "\n")
        self.calls.clear()
        self.call(op="revoke", account="alice", key_id=KEY_ID_A)
        self.assertEqual(self.calls, [])

    def test_failed_enrolment_adds_no_key(self):
        def failing(argv, **kwargs):
            return SimpleNamespace(returncode=1, stdout="")
        agent.JAIL_RUN = failing
        self.assertEqual(self.add()["error"], "internal_error")
        self.assertEqual(self.call(op="list", account="alice")["keys"], [])

    def test_suspended_or_denied_accounts_are_never_enrolled(self):
        self.shadow["alice"] = "!$6$salt$hash"
        self.assertEqual(self.add()["error"], "account_suspended")
        self.config["deny_accounts"] = {"alice"}
        self.assertEqual(self.add()["error"], "account_not_eligible")
        self.assertEqual(self.calls, [])

    def test_off_by_default(self):
        cfg = agent.load_config(os.path.join(self.tmp.name, "missing.conf"))
        self.assertFalse(cfg["jail_enrol"])

class TimeoutTests(unittest.TestCase):
    def test_silent_client_does_not_pin_the_process(self):
        code = ("import importlib.machinery as m, importlib.util as u, sys;"
                "l=m.SourceFileLoader('a', sys.argv[1]); a=u.module_from_spec(u.spec_from_loader('a', l)); l.exec_module(a);"
                "a.STDIN_TIMEOUT_SECONDS=1; sys.exit(a.main())")
        proc = subprocess.Popen([sys.executable, "-c", code, AGENT_PATH], stdin=subprocess.PIPE, stdout=subprocess.PIPE)
        started = time.monotonic()
        out = proc.stdout.read()
        proc.wait(timeout=10)
        self.assertLess(time.monotonic() - started, 5)
        self.assertEqual(json.loads(out)["error"], "timeout")
        proc.stdin.close()


if __name__ == "__main__":
    unittest.main()


class RemoveJailTests(unittest.TestCase):
    """op remove-jail (1.4.0): only for a deleted account; mount unit first, then the jail on its own filesystem."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = os.path.join(self.tmp.name, "jail")
        self.units = os.path.join(self.tmp.name, "units")
        os.makedirs(os.path.join(self.root, "bob", "home", "bob"))
        os.makedirs(self.units)
        self.unit = "jail-bob-home-bob.mount"
        open(os.path.join(self.units, self.unit), "w").close()
        self.mounts = os.path.join(self.tmp.name, "mounts")
        open(self.mounts, "w").close()
        self.config = {"jail_root": self.root, "systemd_unit_dir": self.units, "deny_accounts": {"root"},
                       "audit_log": os.path.join(self.tmp.name, "audit.log")}
        self.calls = []

    def tearDown(self):
        self.tmp.cleanup()

    def run_(self, argv):
        self.calls.append(argv)
        if argv[0].endswith("systemd-escape"):
            return self.unit + "\n"
        if argv[0].endswith("/rm"):
            import shutil
            shutil.rmtree(argv[-1])
        return ""

    @staticmethod
    def gone(name):
        raise KeyError(name)

    def remove(self, name="bob", getpwnam=None):
        return agent.remove_jail_of_deleted_account(name, self.config, getpwnam=getpwnam or self.gone, run=self.run_,
                                                    mounts_file=self.mounts)

    def test_removes_unit_then_jail_of_a_deleted_account(self):
        self.assertEqual(self.remove(), {"removed": True})
        self.assertFalse(os.path.exists(os.path.join(self.units, self.unit)))
        self.assertFalse(os.path.exists(os.path.join(self.root, "bob")))
        ops = [c[1] if c[0].endswith("systemctl") else os.path.basename(c[0]) for c in self.calls]
        self.assertEqual(ops, ["systemd-escape", "disable", "daemon-reload", "rm"])
        self.assertIn("--one-file-system", self.calls[-1])
        with open(self.config["audit_log"]) as handle:
            self.assertIn('"jail_remove"', handle.read())

    def test_refused_while_the_account_exists(self):
        with self.assertRaises(agent.AgentError) as ctx:
            self.remove(getpwnam=lambda name: object())
        self.assertEqual(ctx.exception.code, "account_exists")
        self.assertTrue(os.path.isdir(os.path.join(self.root, "bob")))
        self.assertEqual(self.calls, [])

    def test_refused_while_something_is_still_mounted_inside(self):
        with open(self.mounts, "w") as handle:
            handle.write("/dev/sda4 %s xfs rw 0 0\n" % os.path.join(self.root, "bob", "home", "bob"))
        with self.assertRaises(agent.AgentError):
            self.remove()
        self.assertTrue(os.path.isdir(os.path.join(self.root, "bob")))
        self.assertFalse(any(c[0].endswith("/rm") for c in self.calls))

    def test_no_jail_is_not_an_error(self):
        import shutil
        shutil.rmtree(os.path.join(self.root, "bob"))
        self.assertEqual(self.remove(), {"removed": False})

    def test_bad_or_denied_names_refused(self):
        for name in ["root", "../etc", "", "Bob", 5]:
            with self.assertRaises(agent.AgentError, msg=name):
                self.remove(name=name)
        self.assertEqual(self.calls, [])

    def test_request_reaches_it_without_account_checks(self):
        config = dict(self.config)
        orig = agent.remove_jail_of_deleted_account
        seen = {}
        agent.remove_jail_of_deleted_account = lambda name, cfg: seen.setdefault("name", name) and {"removed": True}
        try:
            response = agent.handle(json.dumps({"v": 1, "op": "remove-jail", "account": "bob"}), config)
        finally:
            agent.remove_jail_of_deleted_account = orig
        self.assertEqual(seen["name"], "bob")
        self.assertTrue(response["ok"])
