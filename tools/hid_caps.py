r"""
Read-only: lists the HID interfaces of a USB ID with their report sizes, the first check for a new model
(the D3's vendor interface is MI_00 with 1025-byte output and 513-byte input reports, report ID included).

    python tools\hid_caps.py [VVVV:PPPP]        default 0600:3002 (the D3)

Windows only, no packages needed. Opens the interfaces without access rights: nothing is sent.
"""
import ctypes as C, sys
from ctypes import wintypes as W

vid, pid = (sys.argv[1] if len(sys.argv) > 1 else '0600:3002').lower().split(':')
setupapi, hid, k32 = C.WinDLL('setupapi'), C.WinDLL('hid'), C.WinDLL('kernel32')


class GUID(C.Structure):
    _fields_ = [('a', C.c_ulong), ('b', C.c_ushort), ('c', C.c_ushort), ('d', C.c_ubyte * 8)]


class IFACE(C.Structure):
    _fields_ = [('cbSize', W.DWORD), ('guid', GUID), ('flags', W.DWORD), ('rsv', C.c_void_p)]


class ATTR(C.Structure):
    _fields_ = [('Size', W.ULONG), ('VendorID', W.USHORT), ('ProductID', W.USHORT), ('Version', W.USHORT)]


class CAPS(C.Structure):
    _fields_ = [('Usage', W.USHORT), ('UsagePage', W.USHORT), ('In', W.USHORT), ('Out', W.USHORT), ('Feature', W.USHORT), ('rest', W.USHORT * 27)]


setupapi.SetupDiGetClassDevsW.restype = C.c_void_p
setupapi.SetupDiEnumDeviceInterfaces.argtypes = [C.c_void_p, C.c_void_p, C.POINTER(GUID), W.DWORD, C.POINTER(IFACE)]
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes = [C.c_void_p, C.POINTER(IFACE), C.c_void_p, W.DWORD, C.POINTER(W.DWORD), C.c_void_p]
k32.CreateFileW.restype = W.HANDLE
k32.CreateFileW.argtypes = [W.LPCWSTR, W.DWORD, W.DWORD, C.c_void_p, W.DWORD, W.DWORD, W.HANDLE]
hid.HidD_GetPreparsedData.argtypes = [W.HANDLE, C.POINTER(C.c_void_p)]
hid.HidP_GetCaps.argtypes = [C.c_void_p, C.POINTER(CAPS)]
hid.HidD_FreePreparsedData.argtypes = [C.c_void_p]
hid.HidD_GetAttributes.argtypes = [W.HANDLE, C.POINTER(ATTR)]

g = GUID(); hid.HidD_GetHidGuid(C.byref(g))
info = setupapi.SetupDiGetClassDevsW(C.byref(g), None, None, 0x12)
found = 0
i = 0
while True:
    d = IFACE(); d.cbSize = C.sizeof(d)
    if not setupapi.SetupDiEnumDeviceInterfaces(info, None, C.byref(g), i, C.byref(d)): break
    i += 1
    need = W.DWORD(); setupapi.SetupDiGetDeviceInterfaceDetailW(info, C.byref(d), None, 0, C.byref(need), None)
    buf = C.create_string_buffer(need.value); C.cast(buf, C.POINTER(W.DWORD))[0] = 8
    setupapi.SetupDiGetDeviceInterfaceDetailW(info, C.byref(d), buf, need, None, None)
    path = C.wstring_at(C.addressof(buf) + 4)
    if f'vid_{vid}&pid_{pid}' not in path.lower(): continue
    h = k32.CreateFileW(path, 0, 3, None, 3, 0, None)
    a = ATTR(); a.Size = C.sizeof(a); hid.HidD_GetAttributes(h, C.byref(a))
    pp = C.c_void_p(); hid.HidD_GetPreparsedData(h, C.byref(pp))
    caps = CAPS(); hid.HidP_GetCaps(pp, C.byref(caps)); hid.HidD_FreePreparsedData(pp)
    k32.CloseHandle(h)
    found += 1
    print(path)
    print(f'  version=0x{a.Version:04x} usage page=0x{caps.UsagePage:04x} usage=0x{caps.Usage:04x} in={caps.In} out={caps.Out} feature={caps.Feature}')
if not found:
    print(f'No HID interface for {vid}:{pid}. Check the ID in Device Manager and that the screen is on.')
