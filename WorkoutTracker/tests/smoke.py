"""Run after dotnet build (use DOTNET=/path/to/dotnet to override host)."""
import concurrent.futures
import json
import os
from pathlib import Path
import socket
import subprocess
import tempfile
import time
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
COUNT = 0


def main():
    global COUNT
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    url = f"http://127.0.0.1:{port}"

    def request(method, path, status, payload=None):
        global COUNT
        req = urllib.request.Request(
            url + path,
            data=None if payload is None else json.dumps(payload).encode(),
            method=method,
            headers={"Content-Type": "application/json"},
        )
        try:
            response = urllib.request.urlopen(req, timeout=15)
        except urllib.error.HTTPError as error:
            response = error
        with response:
            data = response.read()
            assert response.status == status or (
                isinstance(status, tuple) and response.status in status
            ), (method, path, response.status, status, data)
            COUNT += 1
            if isinstance(status, tuple):
                return response.status
            return json.loads(data) if data else None

    with tempfile.TemporaryDirectory() as work, tempfile.TemporaryFile() as logs:
        env = os.environ | {
            "ASPNETCORE_URLS": url,
            "ConnectionStrings__Tracker": f"Data Source={work}/test.db;Foreign Keys=True;Default Timeout=10",
        }
        dll = ROOT / "bin/Debug/net8.0/WorkoutTracker.dll"
        app = subprocess.Popen([os.environ.get("DOTNET", "dotnet"), str(dll)],
                               cwd=ROOT, env=env, stdout=logs, stderr=subprocess.STDOUT)
        try:
            for attempt in range(100):
                try:
                    api = request("GET", "/swagger/v1/swagger.json", 200)
                    break
                except urllib.error.URLError:
                    if app.poll() is not None or attempt == 99:
                        raise
                    time.sleep(0.1)
            assert all(f"/api/{x}" in api["paths"] for x in ("programs", "exercises", "activities"))
            p = {"name": "Силовая", "type": "Зал", "isActive": True}
            p1 = request("POST", "/api/programs", 201, p)
            p2 = request("POST", "/api/programs", 201, {**p, "name": "Бег", "type": "Кардио"})
            assert len(request("GET", "/api/programs", 200)) == 2
            assert request("PUT", f"/api/programs/{p1['id']}", 200, {**p, "name": "Силовая 2"})["name"] == "Силовая 2"
            e = {"name": "Тяга", "programId": p1["id"], "isActive": True}
            e1 = request("POST", "/api/exercises", 201, e)
            e2 = request("POST", "/api/exercises", 201, {**e, "name": "Пробежка", "programId": p2["id"]})
            request("POST", "/api/exercises", 400, {**e, "programId": 99999})
            assert request("GET", f"/api/exercises/{e1['id']}", 200)["name"] == e["name"]
            request("DELETE", f"/api/programs/{p1['id']}", 409)

            a = {"date": "2026-12-05", "minutes": 29.5, "notes": "Утро", "exerciseId": e1["id"]}
            a1 = request("POST", "/api/activities", 201, a)
            summary = lambda day: request("GET", f"/api/activities/summary?date={day}", 200)
            assert summary(a["date"])["color"] == "yellow"
            a2 = request("POST", "/api/activities", 201, {**a, "minutes": 0.5})
            assert summary(a["date"]) == {"date": a["date"], "totalMinutes": 30, "color": "green"}
            request("POST", "/api/activities", 201, {**a, "minutes": 60, "exerciseId": e2["id"]})
            assert summary(a["date"])["color"] == "green"
            request("POST", "/api/activities", 201, {**a, "minutes": 1350})
            assert summary(a["date"])["totalMinutes"] == 1440
            assert summary(a["date"])["color"] == "red"
            request("POST", "/api/activities", 409, {**a, "minutes": 0.01})
            request("POST", "/api/activities", 400, {**a, "minutes": 1441})
            request("POST", "/api/activities", 400, {**a, "minutes": 0})
            request("PUT", f"/api/activities/{a1['id']}", 200, {**a, "notes": "Исправлено"})
            request("PUT", f"/api/activities/{a1['id']}", 409, {**a, "minutes": 30})
            request("POST", "/api/activities", 201, {**a, "date": "2027-01-01"})
            assert len(request("GET", "/api/activities?date=2026-12-05", 200)) == 4
            assert len(request("GET", "/api/activities?month=2026-12", 200)) == 4
            assert len(request("GET", "/api/activities", 200)) == 5
            request("GET", "/api/activities?date=2026-12-05&month=2026-12", 400)
            request("GET", "/api/activities?month=2026-13", 400)
            request("GET", "/api/activities?date=2026-02-29", 400)

            request("PUT", f"/api/exercises/{e1['id']}", 200, {**e, "isActive": False})
            assert [item["id"] for item in request("GET", "/api/exercises?activeOnly=true", 200)] == [e2["id"]]
            request("POST", "/api/activities", 400, {**a, "date": "2026-12-06"})
            request("PUT", f"/api/activities/{a1['id']}", 409, {**a, "exerciseId": e2["id"]})
            request("PUT", f"/api/activities/{a1['id']}", 200, {**a, "minutes": 25, "notes": "Упражнение сохранено"})
            request("DELETE", f"/api/exercises/{e1['id']}", 409)
            request("DELETE", f"/api/activities/{a2['id']}", 204)
            request("GET", f"/api/activities/{a2['id']}", 404)

            # Two independent requests cannot combine to exceed 1440.
            day = "2026-12-07"
            race = {**a, "date": day, "exerciseId": e2["id"], "minutes": 800}
            def add_one(_):
                return request("POST", "/api/activities", (201, 409), race)
            with concurrent.futures.ThreadPoolExecutor(2) as pool:
                assert sorted(pool.map(add_one, range(2))) == [201, 409]
            assert summary(day)["totalMinutes"] == 800

            p3 = request("POST", "/api/programs", 201, p)
            e3 = request("POST", "/api/exercises", 201, {**e, "programId": p3["id"]})
            request("DELETE", f"/api/exercises/{e3['id']}", 204)
            request("DELETE", f"/api/programs/{p3['id']}", 204)
            print(f"PASS: {COUNT} HTTP checks; real ASP.NET Core / EF Core / SQLite.")
        except Exception:
            logs.seek(0)
            print(logs.read().decode(errors="replace")[-14000:])
            raise
        finally:
            app.terminate()
            try:
                app.wait(5)
            except subprocess.TimeoutExpired:
                app.kill()


if __name__ == "__main__":
    main()
