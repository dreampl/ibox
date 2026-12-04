"""ADB driver for the isolated, explicitly instrumented IBOX review package."""
import argparse
import base64
import json
from pathlib import Path
import subprocess
import time


class ReviewDevice:
    package = "com.jacki.vpn.review"
    activity = "crc648bf16a617863dc5a.MainActivity"

    def __init__(self, adb, serial, output):
        self.adb = str(adb)
        self.serial = serial
        self.output = Path(output)
        self.output.mkdir(parents=True, exist_ok=True)

    def call(self, *args, check=True):
        result = subprocess.run([self.adb, "-s", self.serial, *args], capture_output=True, text=True)
        if check and result.returncode:
            raise RuntimeError(result.stderr.strip() or result.stdout.strip())
        return result.stdout

    def start(self):
        self.call("shell", "am", "force-stop", self.package)
        self.call("shell", "am", "start", "--user", "0", "-n", self.package + "/" + self.activity)

    def action(self, name, timeout=90):
        self.call("shell", "run-as", self.package, "mkdir", "-p", "files")
        self.call("shell", "run-as", self.package, "rm", "-f", "files/review-result.json")
        encoded = base64.b64encode(name.encode()).decode()
        self.call("shell", "run-as", self.package, "sh", "-c", "'echo " + encoded + " | base64 -d > files/review-action.tmp && mv files/review-action.tmp files/review-action.txt'")
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            time.sleep(.25)
            raw = self.call("shell", "run-as", self.package, "cat", "files/review-result.json", check=False)
            try:
                result = json.loads(raw)
            except (ValueError, TypeError):
                continue
            if isinstance(result, dict) and "error" in result:
                raise RuntimeError(result["error"])
            return result
        raise TimeoutError("Review command timed out: " + name)

    def capture(self, name):
        remote = "/sdcard/ibox-review-capture.png"
        target = self.output / (name + ".png")
        self.call("shell", "screencap", "-p", remote)
        self.call("pull", remote, str(target))
        return str(target)

    def save(self, name, value):
        (self.output / (name + ".json")).write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding="utf-8")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--adb", required=True)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--output", required=True)
    parser.add_argument("--action", default="startup-state")
    parser.add_argument("--capture")
    args = parser.parse_args()
    device = ReviewDevice(args.adb, args.serial, args.output)
    result = device.action(args.action)
    device.save(args.action.replace(":", "-"), result)
    print(json.dumps(result, ensure_ascii=False))
    if args.capture:
        device.capture(args.capture)


if __name__ == "__main__":
    main()
