"""Mends one Godot 4.7.2 fault in the ready-made Android engine, no engine build needed.

    python android_engine_patch.py [-o patched.apk]     template -> patched template (for custom_template/release)
    python android_engine_patch.py --check game.apk     is the mended engine in this game?
    python android_engine_patch.py --selftest           runs the stock and the mended function on an emulated ARM chip (pip install unicorn)

The fault (Galaxy A54 crashes 2026-12-26 and 12-27): C#'s memory clean-up stops every thread with a signal, also one waiting inside
Godot for the graphics chip (Mono: hybrid suspend). On Mali chips that endless wait can then end early with VK_TIMEOUT.
RenderingDeviceDriverVulkan::fence_wait returns an error nobody looks at, _wait_for_transfer_worker reuses or frees memory the
chip still reads, and the graphics device is lost. Mended: after VK_TIMEOUT the error is still logged, then it waits again.
Every other result does what it did. Another engine version: the build id below stops this script; look whether Godot fixed it
(fence_wait in drivers/vulkan/rendering_device_driver_vulkan.cpp), or find the new addresses.
"""
import os, struct, sys, zipfile

LIB = "lib/arm64-v8a/libgodot_android.so"
BUILD = bytes.fromhex("f783cc0359d9e2a8fdee6230a57cad815048c7ce")   # 4.7.2.stable.mono, android_release.apk
TEMPLATE = os.path.expandvars(r"%APPDATA%\Godot\export_templates\4.7.2.stable.mono\android_release.apk")
START, END = 0x218EDCC, 0x218F174   # fence_wait; file offset = address in this part of the library


def b(at, to): return 0x14000000 | ((to - at) // 4 & 0x3FFFFFF)
def beq(at, to): return 0x54000000 | ((to - at) // 4 & 0x7FFFF) << 5


# address: (word in Godot's build, word in ours)
EDITS = {
    0x218F040: (0x2A0003F3, 0x2A0003F5),               # reset failed: keep the error in w21, not w19 (x19 = the fence, needed again)
    0x218F054: (0x2A1303E1, 0x2A1503E1),
    0x218F0C4: (0x2A0003F3, 0x2A0003F5),               # wait failed: the same
    0x218F0D8: (0x2A1303E1, 0x2A1503E1),
    0x218F15C: (0x52800020, 0x71000ABF),               # cmp w21, #2 (VK_TIMEOUT)
    0x218F160: (0xF9401748, beq(0x218F160, 0x218EE20)),   # yes: vkWaitForFences again
    0x218F164: (0xF85F83A9, 0x52800020),               # no: return FAILED ...
    0x218F168: (0xEB09011F, b(0x218F168, 0x218EFC0)),  # ... through the function's other way out (same stack check)
    0x218F16C: (0x54FFF320, 0xD503201F),               # nop
}


def word(lib, at): return struct.unpack_from("<I", lib, at)[0]


def patch(lib):
    if BUILD not in lib[:4096]: sys.exit("another Godot build: not patched, see the top of this script")
    out = bytearray(lib)
    for at, (old, new) in EDITS.items():
        if word(lib, at) != old: sys.exit(f"unexpected code at {at:#x}: {word(lib, at):08x}")
        struct.pack_into("<I", out, at, new)
    return bytes(out)


def run(lib, status, wait, reset):
    """Calls fence_wait; the three Vulkan calls answer from these lists. -> (returned, calls made)"""
    from unicorn import Uc, UC_ARCH_ARM64, UC_MODE_ARM, UC_HOOK_CODE
    from unicorn import arm64_const as R
    u = Uc(UC_ARCH_ARM64, UC_MODE_ARM); page = START & ~0xFFF
    u.mem_map(page, 0x2000); u.mem_write(page, lib[page:page + 0x2000])
    u.mem_map(0x10000000, 0x100000); u.mem_map(0x43FC000, 0x1000); u.mem_map(0x20000000, 0x1000)
    fence, this, idp, tls = 0x10001000, 0x10002000, 0x10003000, 0x10004000
    q = lambda a, v: u.mem_write(a, struct.pack("<Q", v))
    for i, slot in enumerate((0x7A8, 0x810, 0x7F8)):   # vkGetFenceStatus, vkWaitForFences, vkResetFences
        q(0x43FC000 + slot, 0x10005000 + i * 8); q(0x10005000 + i * 8, 0x20000000 + i * 16)
    q(fence, 0xF00D); q(this + 0x100, 0xDE71CE); q(idp, fence); q(tls + 0x28, 0xCA9A97)
    saved = {getattr(R, f"UC_ARM64_REG_X{n}"): 0x1000 + n for n in range(19, 29)}
    for r, v in saved.items(): u.reg_write(r, v)
    sp, back = 0x10080000, 0x20000F00
    u.reg_write(R.UC_ARM64_REG_SP, sp); u.reg_write(R.UC_ARM64_REG_X29, 0x77); u.reg_write(R.UC_ARM64_REG_X30, back)
    u.reg_write(R.UC_ARM64_REG_TPIDR_EL0, tls); u.reg_write(R.UC_ARM64_REG_X0, this); u.reg_write(R.UC_ARM64_REG_X1, idp)
    calls, answers = [], [list(status), list(wait), list(reset)]

    def hook(u, at, size, _):
        if 0x20000000 <= at < 0x20000030:
            i = (at - 0x20000000) // 16; calls.append(("status", "wait", "reset")[i])
            f = u.reg_read(R.UC_ARM64_REG_X1) if i == 0 else struct.unpack("<Q", u.mem_read(u.reg_read(R.UC_ARM64_REG_X2), 8))[0]
            assert f == 0xF00D and u.reg_read(R.UC_ARM64_REG_X0) == 0xDE71CE, "wrong fence or device"
            u.reg_write(R.UC_ARM64_REG_X0, answers[i].pop(0) & 0xFFFFFFFF)
        elif START <= at < END:
            w = word(lib, at)
            if w >> 26 != 0x25: return   # not a call: Godot's own text and log functions are left out
            to = at + (((w & 0x3FFFFFF) ^ 0x2000000) - 0x2000000) * 4
            assert to != 0x42846A0, "stack check failed"
            if to == 0x120C618: q(u.reg_read(R.UC_ARM64_REG_X0), 0)      # String(text)
            elif to == 0x1249BA4: q(u.reg_read(R.UC_ARM64_REG_X8), 0); calls.append(f"text {struct.unpack('<i', struct.pack('<I', u.reg_read(R.UC_ARM64_REG_W1)))[0]}")
            elif to == 0x4081DAC: calls.append("log")
            else: raise AssertionError(f"unexpected call to {to:#x}")
            for n in range(0, 18): u.reg_write(getattr(R, f"UC_ARM64_REG_X{n}"), 0xBAD)   # a call may spoil these
            u.reg_write(R.UC_ARM64_REG_PC, at + 4); return
        else: return
        for n in range(1, 18): u.reg_write(getattr(R, f"UC_ARM64_REG_X{n}"), 0xBAD)
        u.reg_write(R.UC_ARM64_REG_PC, u.reg_read(R.UC_ARM64_REG_X30))
    u.hook_add(UC_HOOK_CODE, hook)
    u.emu_start(START, back, count=5000)
    assert u.reg_read(R.UC_ARM64_REG_PC) == back and u.reg_read(R.UC_ARM64_REG_SP) == sp and u.reg_read(R.UC_ARM64_REG_X29) == 0x77, "did not come back cleanly"
    for r, v in saved.items(): assert u.reg_read(r) == v, "a saved register was lost"
    return u.reg_read(R.UC_ARM64_REG_W0), calls


def selftest(stock):
    ours = patch(stock); NOT_READY, TIMEOUT, LOST = 1, 2, -4
    same = [([0], [], [0]), ([NOT_READY], [0], [0]), ([NOT_READY], [LOST], []), ([LOST], [], [0]), ([0], [], [-1]), ([NOT_READY], [0], [-1])]
    for case in same:
        a, z = run(stock, *case), run(ours, *case); print("unchanged", case, a); assert a == z, z
    got = run(stock, [NOT_READY], [TIMEOUT], []); print("stock, cut off ", got); assert got[0] == 1 and "reset" not in got[1]   # the fault
    got = run(ours, [NOT_READY], [TIMEOUT, TIMEOUT, 0], [0])
    print("mended, cut off", got); assert got == (0, ["status"] + ["wait", "text 2", "log"] * 2 + ["wait", "reset"])
    got = run(ours, [NOT_READY], [TIMEOUT, LOST], []); print("mended, then lost", got); assert got[0] == 1
    print("selftest ok")


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[:1] == ["--check"]:
        lib = zipfile.ZipFile(a[1]).read(LIB); ok = all(word(lib, at) == new for at, (_, new) in EDITS.items())
        print("mended engine" if ok else "STOCK engine: the A54 crash is in this APK"); sys.exit(not ok)
    src = zipfile.ZipFile(TEMPLATE)
    if a[:1] == ["--selftest"]: selftest(src.read(LIB)); sys.exit()
    out = a[1] if a[:1] == ["-o"] else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out", "android_release_mended.apk")
    with zipfile.ZipFile(out + ".part", "w") as z:
        for i in src.infolist(): z.writestr(i, patch(src.read(i)) if i.filename == LIB else src.read(i))
    os.replace(out + ".part", out); print("written", os.path.abspath(out))
