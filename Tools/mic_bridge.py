"""Streams a microphone to Unity over UDP, for when Unity itself is denied the mic by macOS.

The VoicePitchTracker (with "From Bridge" ticked) listens on 127.0.0.1:5060. Run with the tracking
environment's Python (sounddevice ships with mediapipe):

    DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py                # system default input
    DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py --device Scarlett --channel 1
    DigiPhantStarter/Tracking/.venv/bin/python Tools/mic_bridge.py --list

Each datagram is the sample rate (int32) followed by mono float32 samples, little-endian.
Nothing is recorded or stored; audio only goes to localhost.
"""
import argparse
import socket
import struct
import sys
import time

import numpy as np
import sounddevice as sd


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--device', default=None, help='input device, or part of its name (default: system input)')
    ap.add_argument('--channel', type=int, default=1, help='interface input to send, 1-based (default 1)')
    ap.add_argument('--rate', type=int, default=44100)
    ap.add_argument('--port', type=int, default=5060)
    ap.add_argument('--block', type=int, default=512, help='samples per datagram')
    ap.add_argument('--list', action='store_true', help='list input devices and exit')
    a = ap.parse_args()

    if a.list:
        for i, d in enumerate(sd.query_devices()):
            if d['max_input_channels'] > 0:
                print(f"{i}: {d['name']} ({d['max_input_channels']} in)")
        return

    dev = a.device
    if dev is not None and not dev.isdigit():
        match = [i for i, d in enumerate(sd.query_devices())
                 if d['max_input_channels'] > 0 and dev.lower() in d['name'].lower()]
        if not match:
            sys.exit(f'no input device matching "{dev}" (try --list)')
        dev = match[0]
    elif dev is not None:
        dev = int(dev)
    info = sd.query_devices(dev, 'input')
    channels = info['max_input_channels']
    ch = min(max(a.channel, 1), channels) - 1

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    target = ('127.0.0.1', a.port)
    header = struct.pack('<i', a.rate)
    level = [0.0]

    def callback(indata, frames, t, status):
        mono = np.ascontiguousarray(indata[:, ch], dtype='<f4')
        level[0] = max(level[0], float(np.abs(mono).max()))
        try:
            sock.sendto(header + mono.tobytes(), target)
        except OSError:
            pass

    print(f"mic bridge: {info['name']} input {ch + 1}/{channels} at {a.rate} Hz -> udp {a.port}  (Ctrl+C to stop)")
    with sd.InputStream(device=dev, channels=channels, samplerate=a.rate, blocksize=a.block,
                        dtype='float32', callback=callback):
        try:
            while True:
                time.sleep(0.25)
                bar = '#' * int(min(level[0], 1) * 40)
                print(f'\rpeak {level[0]:.4f} {bar:<40}', end='', flush=True)
                level[0] = 0.0
        except KeyboardInterrupt:
            print()


if __name__ == '__main__':
    main()
