import hashlib
import importlib.util
import io
import tempfile
import unittest
import zipfile
from pathlib import Path
from subprocess import CalledProcessError
from unittest.mock import patch
from urllib.request import Request


spec = importlib.util.spec_from_file_location(
    "pull_releases", Path(__file__).resolve().parents[1] / "scripts" / "pull-releases.py"
)
pull = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pull)


class PullReleasesTests(unittest.TestCase):
    def test_older_release_is_not_selected(self):
        runs = {"workflow_runs": [{"run_number": 9, "run_attempt": 3}]}
        with patch.object(pull, "github_get", return_value=runs) as fetch:
            self.assertEqual(pull.find_release("owner/verum", "token", "backend-ci.yml",
                                               {"api"}, [10, 1]), (None, {}))
        fetch.assert_called_once()

    def test_pr_artifacts_are_not_selected(self):
        runs = {"workflow_runs": [{
            "run_number": 10, "run_attempt": 1, "head_branch": "main",
            "head_repository": {"full_name": "owner/verum"}, "event": "pull_request",
        }]}
        with patch.object(pull, "github_get", return_value=runs) as fetch:
            self.assertEqual(pull.find_release("owner/verum", "token", "backend-ci.yml",
                                               {"api"}, [0, 0]), (None, {}))
        fetch.assert_called_once()

    def test_only_current_attempt_is_selected(self):
        runs = {"workflow_runs": [{
            "id": 123, "run_number": 11, "run_attempt": 2, "head_branch": "main",
            "head_repository": {"full_name": "owner/verum"}, "event": "push",
        }]}
        api = {"name": "verum-production-api-2", "expired": False}
        worker_from_previous_attempt = {"name": "verum-production-worker-descoberta-1", "expired": False}
        with patch.object(pull, "github_get", side_effect=[
            runs, {"artifacts": [api, worker_from_previous_attempt]},
        ]):
            _, artifacts = pull.find_release("owner/verum", "token", "backend-ci.yml",
                                             {"api", "worker-descoberta"}, [0, 0])
        self.assertEqual(artifacts, {"api": api})

    def test_packaged_release_is_bound_to_its_commit(self):
        archive = io.BytesIO()
        revision = "a" * 40
        digest = "sha256:" + "b" * 64
        with zipfile.ZipFile(archive, "w") as package:
            package.writestr("release.txt", f"api\n{revision}\n{digest}\n{digest}\n")
            package.writestr("deploy/api/compose.yaml", "api")
            package.writestr("deploy/migrations/compose.yaml", "migrations")
            package.writestr("deploy/scripts/deploy-service.sh", "deploy")
        data = archive.getvalue()
        artifact = {"digest": "sha256:" + hashlib.sha256(data).hexdigest()}
        with tempfile.TemporaryDirectory() as directory:
            destination = Path(directory)
            with self.assertRaisesRegex(ValueError, "revisão"):
                pull.unpack_release(data, artifact, "api", "c" * 40, destination)
            self.assertEqual(list(destination.iterdir()), [])
            with self.assertRaisesRegex(ValueError, "Digest"):
                pull.unpack_release(data, {"digest": digest}, "api", revision, destination)
            self.assertEqual(pull.unpack_release(data, artifact, "api", revision, destination),
                             (digest, digest))
            self.assertTrue((destination / "deploy/api/compose.yaml").is_file())

    def test_artifact_redirect_drops_github_authorization(self):
        request = Request("https://api.github.com/artifact",
                          headers={"Authorization": "Bearer secret"})
        redirected = pull.DownloadRedirect().redirect_request(
            request, None, 302, "Found", {}, "https://storage.example/download"
        )
        self.assertFalse(redirected.has_header("Authorization"))

    def test_failed_rollout_does_not_block_another_service_or_repeat(self):
        run = {"id": 123, "run_number": 11, "run_attempt": 1, "head_sha": "a" * 40}
        artifacts = {"api": {"id": 10}, "worker-descoberta": {"id": 11}}
        services = set(artifacts)
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "state").mkdir()
            with (
                patch.object(pull, "find_release", return_value=(run, artifacts)),
                patch.object(pull, "apply_release",
                             side_effect=[CalledProcessError(1, "deploy"), None]) as apply,
            ):
                self.assertTrue(pull.reconcile(root, "owner/verum", "token", services))
                self.assertEqual(apply.call_count, 2)
                self.assertFalse(pull.reconcile(root, "owner/verum", "token", services))
                self.assertEqual(apply.call_count, 2)


if __name__ == "__main__":
    unittest.main()
