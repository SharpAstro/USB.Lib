#!/usr/bin/env python3
"""One USB device made of software, plugged into the Linux kernel's own virtual USB controller (vhci_hcd).

    virtual-device.py <port> <serial number> <seconds>

The port counts from 0, as the controller's attach file does. The device says who it is and does nothing else. It is
pulled when its time is up or this program ends. Needs root, for the attach file.

The kernel talks USB/IP to it over a socket, as it would to a device on another computer: Documentation/usb/usbip_protocol.rst.
"""
import errno
import select
import socket
import struct
import sys
import time

ATTACH = "/sys/devices/platform/vhci_hcd.0/attach"
HIGH_SPEED = 3
SUBMIT, UNLINK, SUBMITTED, UNLINKED = 1, 2, 3, 4
REFUSED = -32  # EPIPE, a stall

port, serial, seconds = int(sys.argv[1]), sys.argv[2], float(sys.argv[3])

# 1209:0001 is pid.codes' id for tests. One configuration with one interface, which no driver wants.
DEVICE = struct.pack("<BBHBBBBHHHBBBB", 18, 1, 0x0200, 0xFF, 0, 0, 64, 0x1209, 0x0001, 0x0100, 1, 2, 3, 1)
CONFIGURATION = struct.pack("<BBHBBBBB", 9, 2, 18, 1, 1, 0, 0x80, 50) + struct.pack("<9B", 9, 4, 0, 0, 0, 0xFF, 0, 0, 0)
TEXTS = ["SharpAstro", "Virtual device", serial]


def descriptor(kind, index):
    if kind == 1:
        return DEVICE
    if kind == 2:
        return CONFIGURATION
    if kind == 3 and index == 0:
        return struct.pack("<BBH", 4, 3, 0x0409)  # English is its one language
    if kind == 3 and index <= len(TEXTS):
        text = TEXTS[index - 1].encode("utf-16-le")
        return struct.pack("<BB", 2 + len(text), 3) + text
    return None


def answer(setup):
    """What the device says to a control request, or None to refuse it."""
    kind, request, value, _, length = struct.unpack("<BBHHH", setup)
    if not kind & 0x80:
        return b""  # it was told something, such as which configuration to use
    if request == 6:
        found = descriptor(value >> 8, value & 0xFF)
        return None if found is None else found[:length]
    if request == 0:
        return bytes(2)[:length]  # its status: nothing to report
    return None


def receive(link, size):
    data = b""
    while len(data) < size:
        more = link.recv(size - len(data))
        if not more:
            sys.exit(0)  # the controller itself has gone
        data += more
    return data


def serve(link):
    head = receive(link, 48)
    command, sequence, _, is_input, _ = struct.unpack(">5I", head[:20])
    if command == UNLINK:
        # Every request is answered before the next is read, so there is never one left to take back.
        link.sendall(struct.pack(">5Ii24x", UNLINKED, sequence, 0, 0, 0, 0))
    elif command == SUBMIT:
        length = struct.unpack(">I", head[24:28])[0]
        if not is_input:
            receive(link, length)
        said = answer(head[40:48])
        status, data = (REFUSED, b"") if said is None else (0, said)
        done = len(data) if is_input else length
        link.sendall(struct.pack(">5Ii4I8x", SUBMITTED, sequence, 0, 0, 0, status, done, 0, 0, 0) + data)
    else:
        sys.exit(f"the kernel sent command {command}, which USB/IP does not have")


def plug_in(link):
    until = time.monotonic() + 2
    while True:
        try:
            with open(ATTACH, "w") as attach:
                attach.write(f"{port} {link.fileno()} 1 {HIGH_SPEED}")
            return
        except OSError as refused:
            # A port is still taken for a moment after the last device was pulled from it.
            if refused.errno != errno.EBUSY or time.monotonic() > until:
                raise
            time.sleep(0.05)


device, controller = socket.socketpair()
plug_in(controller)
controller.close()  # the kernel holds on to it by itself

end = time.monotonic() + seconds
while (left := end - time.monotonic()) > 0 and select.select([device], [], [], left)[0]:
    serve(device)
