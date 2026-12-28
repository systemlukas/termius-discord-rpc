"""Opens an X11 window that looks like Termius, for trying the Linux version: fake-termius.py TITLE SECONDS"""
import ctypes, sys, time
from ctypes import c_char_p, c_int, c_long, c_uint, c_ulong, c_void_p
x = ctypes.CDLL("libX11.so.6")
x.XOpenDisplay.restype = c_void_p
x.XDefaultRootWindow.argtypes = [c_void_p]; x.XDefaultRootWindow.restype = c_ulong
x.XCreateSimpleWindow.argtypes = [c_void_p, c_ulong, c_int, c_int, c_uint, c_uint, c_uint, c_ulong, c_ulong]; x.XCreateSimpleWindow.restype = c_ulong
x.XInternAtom.argtypes = [c_void_p, c_char_p, c_int]; x.XInternAtom.restype = c_ulong
x.XChangeProperty.argtypes = [c_void_p, c_ulong, c_ulong, c_ulong, c_int, c_int, c_char_p, c_int]
x.XMapWindow.argtypes = [c_void_p, c_ulong]; x.XSync.argtypes = [c_void_p, c_int]
d = x.XOpenDisplay(None)
w = x.XCreateSimpleWindow(d, x.XDefaultRootWindow(d), 0, 0, 300, 200, 0, 0, 0)
title, wm_class = sys.argv[1].encode(), b"termius-app\0Termius\0"
x.XChangeProperty(d, w, x.XInternAtom(d, b"_NET_WM_NAME", 0), x.XInternAtom(d, b"UTF8_STRING", 0), 8, 0, title, len(title))
x.XChangeProperty(d, w, 67, 31, 8, 0, wm_class, len(wm_class))
x.XMapWindow(d, w); x.XSync(d, 0)
time.sleep(float(sys.argv[2]))
