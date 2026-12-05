"""Non-destructive UI checks against the isolated review app, with local evidence."""
import argparse
import json
import time
from mobile_review import ReviewDevice


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--adb", required=True)
    parser.add_argument("--serial", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()
    device = ReviewDevice(args.adb, args.serial, args.output)
    results = []

    def action(name):
        result = device.action(name)
        device.save(name.replace(":", "-"), result)
        results.append({"action": name, "result": result})
        print(name, json.dumps(result, ensure_ascii=True)[:200], flush=True)
        return result

    action("seed-profiles")
    action("servers-refresh")
    for theme, language in [("Light", "en"), ("Light", "fa"), ("Dark", "fa"), ("Dark", "en")]:
        action("cfg:" + theme + ":" + language)
        for tab in range(4):
            action("tab:" + str(tab))
            time.sleep(.7)
            name = theme + "-" + language + "-" + str(tab)
            device.capture(name)
            device.save(name + "-audit", device.action("audit"))
    action("tabs")
    action("tab:0")
    device.save("case-results", results)


if __name__ == "__main__":
    main()
