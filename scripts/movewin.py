#!/usr/bin/env python3
# movewin.py WINDOW_ID X Y: asks the window manager to move an X window
# (for start-wall-test.sh, on machines without xdotool or wmctrl).
import ctypes
import sys

x11 = ctypes.cdll.LoadLibrary("libX11.so.6")
x11.XOpenDisplay.restype = ctypes.c_void_p
d = x11.XOpenDisplay(None)
if not d:
    sys.exit("cannot open display")
x11.XMoveWindow(ctypes.c_void_p(d), ctypes.c_ulong(int(sys.argv[1], 0)), int(sys.argv[2]), int(sys.argv[3]))
x11.XFlush(ctypes.c_void_p(d))
x11.XCloseDisplay(ctypes.c_void_p(d))
