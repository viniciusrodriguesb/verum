#!/usr/bin/env python3
"""Apply the Verum production releases published by the trusted CI workflows."""

import hashlib
import io
import json
import os
import re
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener


WORKFLOWS = {
    "backend-ci.yml": ("api", "worker-descoberta", "worker-radar"),
    "keycloak-ci.yml": ("keycloak",),
}
DIGEST = re.compile(r"sha256:[a-f0-9]{64}")
MAX_ARCHIVE_BYTES = 256 * 1024


class DownloadRedirect(HTTPRedirectHandler):
    """GitHub redirects artifact downloads to a signed HTTPS URL."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if urlsplit(newurl).scheme != "https":
            raise ValueError("Redirecionamento de download fora de HTTPS.")
        redirected = super().redirect_request(req, fp, code, msg, headers, newurl)
        if redirected and urlsplit(newurl).netloc != urlsplit(req.full_url).netloc:
            redirected.remove_header("Authorization")
        return redirected


def github_get(repository, token, path, *, archive=False, **filters):
    url = f"https://api.github.com/repos/{repository}/actions/{path}"
    if filters:
        url += f"?{urlencode(filters)}"
    request = Request(
        url,
        headers={
            "Authorization": f"Bearer {token}",
            "Accept": "application/vnd.github+json",
            "X-GitHub-Api-Version": "2026-03-10",
            "User-Agent": "verum-production",
        },
    )
    with build_opener(DownloadRedirect()).open(request, timeout=30) as response:
        if archive:
            data = response.read(MAX_ARCHIVE_BYTES + 1)
            if len(data) > MAX_ARCHIVE_BYTES:
                raise ValueError("Pacote de produção acima do tamanho permitido.")
            return data
        return json.load(response)


def find_release(repository, token, workflow, services, minimum):
    runs = github_get(repository, token, f"workflows/{workflow}/runs",
                      branch="main", status="completed", per_page=12)["workflow_runs"]
    runs.sort(key=lambda run: (run["run_number"], run["run_attempt"]), reverse=True)
    for run in runs:
        rank = [run["run_number"], run["run_attempt"]]
        if rank < minimum:
            break
        if (run.get("event") not in {"push", "workflow_dispatch"}
                or run.get("head_branch") != "main"
                or (run.get("head_repository") or {}).get("full_name", "").lower()
                != repository):
            continue

        artifacts = github_get(repository, token, f"runs/{run['id']}/artifacts",
                               per_page=100)["artifacts"]
        names = {artifact["name"]: artifact for artifact in artifacts if not artifact["expired"]}
        selected = {
            service: names[f"verum-production-{service}-{rank[1]}"]
            for service in services
            if f"verum-production-{service}-{rank[1]}" in names
        }
        if selected:
            return run, selected
    return None, {}


def unpack_release(data, artifact, service, commit, destination):
    digest = "sha256:" + hashlib.sha256(data).hexdigest()
    if digest != artifact.get("digest"):
        raise ValueError("Digest do pacote não corresponde ao registro do GitHub.")

    paths = {"release.txt", f"deploy/{service}/compose.yaml", "deploy/scripts/deploy-service.sh"}
    if service != "keycloak":
        paths.add("deploy/migrations/compose.yaml")

    with zipfile.ZipFile(io.BytesIO(data)) as package:
        members = package.infolist()
        if (len(members) != len(paths) or {member.filename for member in members} != paths
                or sum(member.file_size for member in members) > MAX_ARCHIVE_BYTES):
            raise ValueError("O pacote contém arquivos inesperados.")

        name, revision, image, migrations = package.read("release.txt").decode().splitlines()
        if name != service or revision != commit or not DIGEST.fullmatch(image):
            raise ValueError("A imagem ou a revisão do release é inválida.")
        if service == "keycloak":
            if migrations:
                raise ValueError("O Keycloak não usa as migrations da aplicação.")
        elif not DIGEST.fullmatch(migrations):
            raise ValueError("Digest de migrations ausente ou inválido.")

        for path in paths - {"release.txt"}:
            target = destination / path
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(package.read(path))
    return image, migrations


def apply_release(root, repository, token, run, service, artifact):
    if not (root / "config" / f"{service}.env").is_file():
        raise ValueError(f"Configuração de runtime ausente para {service}.")
    data = github_get(repository, token, f"artifacts/{artifact['id']}/zip", archive=True)
    destination = Path(tempfile.mkdtemp(prefix=f"auto-{run['id']}-{service}-",
                                        dir=root / "releases"))
    image, migrations = unpack_release(data, artifact, service, run["head_sha"], destination)
    package = f"ghcr.io/{repository}"
    migration_ref = f"{package}/migrations@{migrations}" if migrations else ""
    subprocess.run(
        ["bash", str(destination / "deploy/scripts/deploy-service.sh"), str(root),
         service, f"{package}/{service}@{image}", "-", migration_ref],
        stdin=subprocess.DEVNULL, check=True,
    )


def save_state(path, state):
    candidate = path.with_suffix(".next")
    candidate.write_text(json.dumps(state) + "\n", encoding="utf-8")
    candidate.replace(path)


def reconcile(root, repository, token, enabled):
    path = root / "state" / "pull-releases.json"
    state = json.loads(path.read_text()) if path.exists() else {"workflows": {}, "artifacts": {}}
    failed = False
    for workflow, supported in WORKFLOWS.items():
        services = enabled.intersection(supported)
        if not services:
            continue
        minimum = state["workflows"].get(workflow, [0, 0])
        run, artifacts = find_release(repository, token, workflow, services, minimum)
        if run is None:
            continue

        state["workflows"][workflow] = [run["run_number"], run["run_attempt"]]
        save_state(path, state)
        for service in supported:
            artifact = artifacts.get(service)
            if not artifact:
                continue
            previous = state["artifacts"].get(service, {})
            if previous.get("id") == artifact["id"]:
                continue

            print(f"{service}: implantando {run['head_sha']} (run {run['id']}).", flush=True)
            try:
                apply_release(root, repository, token, run, service, artifact)
            except subprocess.CalledProcessError as error:
                result = "failed"
                failed = True
                print(f"{service}: rollout falhou ({error.returncode}).", file=sys.stderr, flush=True)
            except (ValueError, zipfile.BadZipFile) as error:
                result = "failed"
                failed = True
                print(f"{service}: {error}", file=sys.stderr, flush=True)
            except OSError as error:
                failed = True
                print(f"{service}: {error}", file=sys.stderr, flush=True)
                continue
            else:
                result = "applied"
            state["artifacts"][service] = {"id": artifact["id"], "result": result}
            save_state(path, state)
    return failed


def main():
    import fcntl

    os.umask(0o077)
    root = Path("/opt/verum")
    repository = os.environ["VERUM_GITHUB_REPOSITORY"].lower()
    if not re.fullmatch(r"[a-z0-9_.-]+/[a-z0-9_.-]+", repository):
        raise ValueError("Repositório inválido.")
    enabled = set(os.environ["VERUM_DEPLOY_SERVICES"].split())
    supported = {service for services in WORKFLOWS.values() for service in services}
    if not enabled or not enabled <= supported:
        raise ValueError("Lista de serviços do deploy inválida.")
    credentials = Path(os.environ["CREDENTIALS_DIRECTORY"])
    token = (credentials / "github-token").read_text().strip()
    if not token:
        raise ValueError("Token do GitHub vazio.")

    with (root / "locks" / "pull-releases.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        return int(reconcile(root, repository, token, enabled))


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, zipfile.BadZipFile) as error:
        sys.exit(f"Falha no deploy por coleta: {error}")
