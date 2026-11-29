r"""
Finds where the official app builds each CRT command and names the function, using the debug symbols (.pdb) that
RayCue ships next to the exe. This is how GUI, fix, KEYNUM, sleep and LBLIG were identified.

    python tools/find_commands.py ["C:\Program Files (x86)\RayCue_CyberAxon\RayCue CyberAxon.exe"]

Windows only (dbghelp). Reads files, runs nothing. For the argument bytes, disassemble around the offsets it prints
(pip install capstone; see docs/porting-a-new-model.md).
"""
import ctypes as C, re, struct, sys
from ctypes import wintypes as W

EXE = sys.argv[1] if len(sys.argv) > 1 else r'C:\Program Files (x86)\RayCue_CyberAxon\RayCue CyberAxon.exe'
with open(EXE, 'rb') as f:
    data = f.read()
pe = struct.unpack_from('<I', data, 0x3C)[0]
nsec = struct.unpack_from('<H', data, pe + 6)[0]
optsize = struct.unpack_from('<H', data, pe + 20)[0]
imagebase = struct.unpack_from('<Q', data, pe + 24 + 24)[0]
secs = []
for i in range(nsec):
    o = pe + 24 + optsize + 40 * i
    va, vsize, rawsize, rawptr = struct.unpack_from('<IIII', data, o + 12)[0], struct.unpack_from('<I', data, o + 8)[0], struct.unpack_from('<I', data, o + 16)[0], struct.unpack_from('<I', data, o + 20)[0]
    secs.append((va, rawptr, rawsize))
def rva(off):
    for va, raw, size in secs:
        if raw <= off < raw + size: return va + off - raw

dbg = C.WinDLL('dbghelp')
proc = C.c_void_p(1)
dbg.SymSetOptions(0x2 | 0x10)  # UNDNAME | LOAD_LINES
import os
dbg.SymInitializeW(proc, os.path.dirname(EXE), False)
dbg.SymLoadModuleExW.restype = C.c_uint64
dbg.SymLoadModuleExW.argtypes = [C.c_void_p, C.c_void_p, W.LPCWSTR, W.LPCWSTR, C.c_uint64, W.DWORD, C.c_void_p, W.DWORD]
base = dbg.SymLoadModuleExW(proc, None, EXE, None, imagebase, len(data), None, 0)

class SYMBOL_INFOW(C.Structure):
    _fields_ = [('SizeOfStruct', W.ULONG), ('TypeIndex', W.ULONG), ('Reserved', C.c_uint64 * 2), ('Index', W.ULONG),
                ('Size', W.ULONG), ('ModBase', C.c_uint64), ('Flags', W.ULONG), ('Value', C.c_uint64), ('Address', C.c_uint64),
                ('Register', W.ULONG), ('Scope', W.ULONG), ('Tag', W.ULONG), ('NameLen', W.ULONG), ('MaxNameLen', W.ULONG), ('Name', W.WCHAR * 1024)]
def name(addr):
    s = SYMBOL_INFOW(); s.SizeOfStruct = 88; s.MaxNameLen = 1000
    disp = C.c_uint64()
    if dbg.SymFromAddrW(proc, C.c_uint64(addr), C.byref(disp), C.byref(s)): return f'{s.Name} +{disp.value:#x}'
    return '?'

# every place that writes "CRT\0" as an immediate (mov dword ptr [...], 0x545243)
for m in re.finditer(rb'\xc7[\x40-\x8f].{1,4}\x43\x52\x54\x00', data, re.S):
    off = m.start()
    tail = data[off:off + 40]
    words = re.findall(rb'[A-Za-z]{3,}', tail)
    print(f'{off:#x}', name(imagebase + rva(off)), [w.decode() for w in words][:4])
