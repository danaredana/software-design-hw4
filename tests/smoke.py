import json
import subprocess
import time
import uuid
from concurrent.futures import ThreadPoolExecutor
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE = "http://localhost:8080"
USER = str(uuid.uuid4())


def api(path, body=None, user=USER, method="GET", expected=200):
    data = json.dumps(body).encode() if body is not None else None
    request = Request(BASE + path, data=data, method=method, headers={
        "Content-Type": "application/json", "X-User-Id": user,
    })
    try:
        response = urlopen(request, timeout=10)
    except HTTPError as error:
        response = error
    with response:
        payload = response.read()
        assert response.status == expected, (path, response.status, payload)
        return json.loads(payload) if payload else None


def order(amount, user=USER):
    result = api("/api/orders", {"amount": amount, "description": "Smoke test"},
                 user=user, method="POST", expected=202)
    assert result["status"] == "NEW"
    return result["id"]


def final_status(order_id, user=USER):
    for _ in range(120):
        status = api("/api/orders/" + order_id, user=user)["status"]
        if status != "NEW":
            return status
        time.sleep(0.25)
    raise AssertionError(f"Order {order_id} still NEW")


def main():
    for service in ("orders", "payments"):
        spec = api(f"/openapi/{service}.json")
        assert spec["paths"]

    api("/api/accounts", method="POST", expected=201)
    api("/api/accounts", method="POST", expected=409)
    with ThreadPoolExecutor(4) as pool:
        list(pool.map(lambda _: api("/api/accounts/top-up", {"amount": 25}, method="POST"), range(4)))
        orders = list(pool.map(order, [70, 70]))
    states = [final_status(i) for i in orders]
    assert sorted(states) == ["CANCELLED", "FINISHED"], states
    assert api("/api/accounts")["balance"] == 30
    assert len(api("/api/orders")) == 2

    other = str(uuid.uuid4())
    api("/api/orders/" + orders[0], user=other, expected=404)
    assert final_status(order(1, other), other) == "CANCELLED"

    api("/api/accounts/top-up", {"amount": 100}, method="POST")
    key = str(uuid.uuid4())
    paid_order = orders[states.index("FINISHED")]
    event = json.dumps({"OrderId": paid_order, "UserId": USER, "Amount": 70})
    record = f"{key}|{event}\n"
    subprocess.run(["docker", "compose", "exec", "-T", "kafka",
                    "/opt/kafka/bin/kafka-console-producer.sh",
                    "--bootstrap-server", "kafka:9092", "--topic", "payment-requested",
                    "--property", "parse.key=true", "--property", "key.separator=|"],
                   input=record * 2, text=True, check=True)
    assert final_status(order(1)) == "FINISHED"
    assert api("/api/accounts")["balance"] == 129
    print("OK: six API operations, isolation, concurrent top-ups/orders and duplicate delivery")


if __name__ == "__main__":
    main()
