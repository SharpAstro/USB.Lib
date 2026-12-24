#!/usr/bin/env bash
# The Linux half against a real kernel, with no hardware: the kernel's own virtual USB controller, and a device made of
# software in its ports. The tests run on fakes, so this is where the netlink socket and sysfs are the real ones.
#
# It loads and unloads a kernel module, so it is for CI or a virtual machine. It needs sudo and python3, and the tool:
#   dotnet build -c Release && bench/linux.sh
set -euo pipefail
set -m # so that the watch below can be ended with SIGINT, which a script's background jobs otherwise ignore

here="$(cd "$(dirname "$0")" && pwd)"
tool="$here/../src/USB.Lib.Tool/bin/Release/net10.0/usbtree"
log="$(mktemp)"
device='1209:0001 Virtual device'

if [ -d /sys/module/vhci_hcd ]; then
    echo "vhci_hcd is loaded already, so something here may be using it, and this would unload it." >&2
    exit 2
fi
if ! modinfo vhci_hcd > /dev/null 2>&1; then
    sudo apt-get update -qq
    sudo apt-get install -y -qq "linux-modules-extra-$(uname -r)" > /dev/null
fi

fail() {
    echo "::error::$1"
    exit 1
}

# wait_for <what> <command...>: until the command succeeds, for ten seconds at most.
wait_for() {
    local what="$1" end=$((SECONDS + 10))
    shift
    until "$@"; do
        [ "$SECONDS" -lt "$end" ] || fail "not within 10 s: $what"
        sleep 0.1
    done
    echo "ok: $what"
}

reported() { [ "$(grep -cE "$2" "$log")" -ge "$1" ]; } # <times> <pattern>
in_port() { compgen -G "/sys/bus/usb/devices/*-$1" > /dev/null; }
port_empty() { ! in_port "$1"; }
controller_gone() { ! compgen -G "/sys/devices/platform/vhci_hcd.0/usb*" > /dev/null; }

# Every device's name, the number its bus gave it, and the inode number of its directory.
numbers() {
    local path
    for path in /sys/bus/usb/devices/*; do
        case "$path" in *:*) continue ;; esac
        echo "    $(basename "$path"): devnum $(cat "$path/devnum"), inode $(stat -Lc %i "$path")"
    done
}

# plug <port, from 1> <serial number> <seconds>: it is pulled when the time is up.
plug() { sudo python3 "$here/virtual-device.py" $(($1 - 1)) "$2" "$3" & }

echo "kernel $(uname -r)"
"$tool" > "$log" 2>&1 &
watch=$!
ended() {
    echo "--- what the watch said"
    cat "$log"
    kill -KILL "$watch" 2> /dev/null || true
    [ ! -d /sys/module/vhci_hcd ] || sudo modprobe -r vhci_hcd
}
trap ended EXIT
wait_for "the watch runs" reported 1 'Watching USB'

echo "--- a controller appears"
sudo modprobe vhci_hcd
wait_for "its USB 2 root hub arrives" reported 1 'Arrived 1d6b:0002 .*\(hub\)'
wait_for "its USB 3 root hub arrives" reported 1 'Arrived 1d6b:0003 .*\(hub\)'

echo "--- a device is plugged in"
plug 1 bench-1 30
wait_for "it arrives, in port 1" reported 1 "Arrived port 1: $device .*serial bench-1"

echo "--- the controller is taken from its driver and given back while the watch is not looking"
numbers
kill -STOP "$watch"
sudo tee /sys/bus/platform/drivers/vhci_hcd/unbind <<< vhci_hcd.0 > /dev/null
wait_for "all of it is gone" controller_gone
sudo tee /sys/bus/platform/drivers/vhci_hcd/bind <<< vhci_hcd.0 > /dev/null
plug 1 bench-1 5
wait_for "all of it is back" in_port 1
numbers
kill -CONT "$watch"
wait_for "the watch says that the device left" reported 1 "Left +port 1: $device .*serial bench-1"
wait_for "that the USB 2 root hub left" reported 1 'Left +1d6b:0002'
wait_for "that the USB 3 root hub left" reported 1 'Left +1d6b:0003'
wait_for "that the USB 2 root hub arrived again" reported 2 'Arrived 1d6b:0002 .*\(hub\)'
wait_for "that the USB 3 root hub arrived again" reported 2 'Arrived 1d6b:0003 .*\(hub\)'
wait_for "and that the device did" reported 2 "Arrived port 1: $device .*serial bench-1"
tree="$("$tool" --once)"
echo "$tree"
grep -qE "^  port 1: $device" <<< "$tree" || fail "the tree does not have it below its hub"
[ "$(grep -c ' at /sys/' <<< "$tree")" = "$(find /sys/bus/usb/devices/ -mindepth 1 ! -name '*:*' | wc -l)" ] || fail "the tree is not what sysfs lists"

echo "--- the device is pulled"
wait_for "it leaves" reported 2 "Left +port 1: $device .*serial bench-1"

echo "--- a device is pulled and put back while the watch is not looking"
plug 3 bench-2 2
wait_for "it arrives, in port 3" reported 1 "Arrived port 3: $device .*serial bench-2"
kill -STOP "$watch"
wait_for "it is gone" port_empty 3
plug 3 bench-2 30
wait_for "it is back" in_port 3
kill -CONT "$watch"
wait_for "the watch says that it left" reported 1 "Left +port 3: $device .*serial bench-2"
wait_for "and that it arrived again" reported 2 "Arrived port 3: $device .*serial bench-2"

echo "--- the controller goes, with that device on it"
sudo modprobe -r vhci_hcd
wait_for "the device leaves" reported 2 "Left +port 3: $device .*serial bench-2"
wait_for "the USB 2 root hub leaves" reported 2 'Left +1d6b:0002'
wait_for "the USB 3 root hub leaves" reported 2 'Left +1d6b:0003'

echo "--- the watch ends"
kill -INT "$watch"
wait "$watch" || fail "the watch ended with exit code $?"
[ "$(grep -cE ' (Arrived|Left) ' "$log")" = 16 ] || fail "there were sixteen changes, and the watch reported another number"
echo "ok: sixteen changes, each reported once"
