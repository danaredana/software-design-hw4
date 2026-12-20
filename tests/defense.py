import subprocess
import time
import uuid
from pathlib import Path
from urllib.error import URLError
from urllib.request import urlopen

import smoke

ROOT = Path(__file__).resolve().parents[1]
PROJECT = "market-check-" + uuid.uuid4().hex[:12]
COMPOSE = ["docker", "compose", "-p", PROJECT, "-f", "docker-compose.yml",
           "-f", "tests/compose.defense.yml"]


def run(*args, capture=False, timeout=300):
    result = subprocess.run(COMPOSE + list(args), cwd=ROOT, timeout=timeout, check=True,
                            stdout=subprocess.PIPE if capture else None, text=True)
    return result.stdout.strip() if capture else None


def sql(statement):
    return run("exec", "-T", "payments-db", "psql", "-XAtq", "-v", "ON_ERROR_STOP=1",
               "-U", "payments", "-c", statement, capture=True, timeout=15)


def wait_for(description, predicate, seconds=100):
    deadline = time.monotonic() + seconds
    while time.monotonic() < deadline:
        if predicate():
            return
        time.sleep(0.5)
    raise TimeoutError(description)


def api_ready():
    try:
        for service in ("orders", "payments"):
            with urlopen(f"{smoke.BASE}/openapi/{service}.json", timeout=5) as response:
                if response.status != 200:
                    return False
        return True
    except URLError:
        return False


def offsets():
    data = run("exec", "-T", "kafka", "/opt/kafka/bin/kafka-consumer-groups.sh",
               "--bootstrap-server", "kafka:9092", "--group", "payments", "--describe",
               capture=True, timeout=30)
    for line in data.splitlines():
        fields = line.split()
        if fields[:3] == ["payments", "payment-requested", "0"] and fields[3].isdigit():
            return int(fields[3]), int(fields[4])
    return None


def check_recovery():
    user = "93cb676e-7964-4e84-9d75-90b72c35864f"
    smoke.api("/api/accounts", user=user, method="POST", expected=201)
    smoke.api("/api/accounts/top-up", {"amount": 100}, user=user, method="POST")
    smoke_user = str(uuid.uuid4())
    warmup = smoke.order(1, smoke_user)
    assert smoke.final_status(warmup, smoke_user) == "CANCELLED"
    wait_for("warm-up offset", lambda: offsets() == (1, 1))

    order_id = smoke.order(30, user)
    def logs():
        return run("logs", "--no-log-prefix", "payments", capture=True)

    wait_for("Payments at the pre-commit test hook", lambda: "BEFORE_COMMIT " in logs())
    identity = next(line.removeprefix("BEFORE_COMMIT ") for line in logs().splitlines()
                    if line.startswith("BEFORE_COMMIT "))
    message = str(uuid.UUID(identity.split()[-1]))
    balance = f"SELECT balance FROM accounts WHERE user_id='{user}'"
    assert float(sql(balance)) == 70
    run("kill", "-s", "SIGKILL", "payments")
    assert offsets() == (1, 2), "Kafka offset advanced before the crash"
    print(f"Before restart: message={message}, committed offset=1, log end=2, balance=70", flush=True)
    run("start", "payments")
    wait_for("offset committed after redelivery", lambda: offsets() == (2, 2), seconds=150)
    assert f"REDELIVERY {identity}" in logs().splitlines()
    assert sql(f"SELECT count(*) FROM payment_results WHERE order_id='{order_id}' AND paid") == "1"
    assert float(sql(balance)) == 70
    assert smoke.final_status(order_id, user) == "FINISHED"
    print("PASS recovery: same message received twice, one payment, balance 70, offset 2, FINISHED.")


def main():
    if not __debug__:
        raise RuntimeError("Run Python without -O so assertions are enabled")
    print(f"Test Compose project: {PROJECT}", flush=True)
    try:
        run("up", "-d", "--build", timeout=1200)
        smoke.BASE = "http://" + run("port", "gateway", "80", capture=True)
        wait_for("gateway ready", api_ready)
        run("run", "--rm", "--build", "concurrent-test", timeout=1200)
        check_recovery()
        run("run", "--rm", "concurrent-test", "poison", timeout=150)
        user = str(uuid.uuid4())
        smoke.api("/api/accounts", user=user, method="POST", expected=201)
        smoke.api("/api/accounts/top-up", {"amount": 100}, user=user, method="POST")
        following = smoke.order(30, user)
        assert smoke.final_status(following, user) == "FINISHED"
        assert smoke.api("/api/accounts", user=user)["balance"] == 70
        print("PASS progress: a valid order following invalid messages is paid, balance 70.")
    finally:
        run("--profile", "checks", "down", "--volumes", "--remove-orphans", "--rmi", "local")


if __name__ == "__main__":
    main()
