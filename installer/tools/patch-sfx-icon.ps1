param(
    [Parameter(Mandatory=$true)][string]$SourceSfx,
    [Parameter(Mandatory=$true)][string]$IconFile,
    [Parameter(Mandatory=$true)][string]$OutputSfx
)
$ErrorActionPreference = "Stop"
if (-not (Test-Path -LiteralPath $SourceSfx)) { throw "找不到 SFX：$SourceSfx" }
if (-not (Test-Path -LiteralPath $IconFile)) { throw "找不到图标：$IconFile" }
if (-not ("HtswSfxIconPatcher" -as [type])) {
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class HtswSfxIconPatcher
{
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr BeginUpdateResource(string pFileName, bool bDeleteExistingResources);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool UpdateResource(IntPtr hUpdate, IntPtr lpType, IntPtr lpName, ushort wLanguage, IntPtr lpData, uint cbData);
    [DllImport("kernel32.dll", SetLastError=true)]
    static extern bool EndUpdateResource(IntPtr hUpdate, bool fDiscard);

    public static void Patch(string sourceSfx, string iconFile, string outputSfx)
    {
        System.IO.File.Copy(sourceSfx, outputSfx, true);
        byte[] ico = System.IO.File.ReadAllBytes(iconFile);
        int count = BitConverter.ToUInt16(ico, 4);
        if (count <= 0) throw new Exception("ICO 帧数为 0");
        byte[][] images = new byte[count][];
        byte[][] dirs = new byte[count][];
        for (int i = 0; i < count; i++)
        {
            int off = 6 + i * 16;
            int size = (int)BitConverter.ToUInt32(ico, off + 8);
            int imgOff = (int)BitConverter.ToUInt32(ico, off + 12);
            images[i] = new byte[size];
            Buffer.BlockCopy(ico, imgOff, images[i], 0, size);
            byte[] d = new byte[16];
            Buffer.BlockCopy(ico, off, d, 0, 16);
            dirs[i] = d;
        }
        const ushort LANG = 1033;
        IntPtr h = BeginUpdateResource(outputSfx, false);
        if (h == IntPtr.Zero) throw new Exception("BeginUpdateResource 失败，错误码 " + Marshal.GetLastWin32Error());
        try
        {
            // 直接覆盖写入新图标帧 #1..#N（7zSD.sfx 原有 #1/#2，多余旧帧不会被图标组引用）
            for (int i = 0; i < count; i++)
            {
                GCHandle g = GCHandle.Alloc(images[i], GCHandleType.Pinned);
                try
                {
                    if (!UpdateResource(h, (IntPtr)3, (IntPtr)(i + 1), LANG, g.AddrOfPinnedObject(), (uint)images[i].Length))
                        throw new Exception("写入 RT_ICON #" + (i + 1) + " 失败：" + Marshal.GetLastWin32Error());
                }
                finally { g.Free(); }
            }
            // 构造 RT_GROUP_ICON（14 字节/项）
            byte[] grp = new byte[6 + count * 14];
            grp[0] = 0; grp[1] = 0; grp[2] = 1; grp[3] = 0;
            grp[4] = (byte)(count & 0xFF); grp[5] = (byte)((count >> 8) & 0xFF);
            for (int i = 0; i < count; i++)
            {
                int g = 6 + i * 14;
                byte w = dirs[i][0], hh = dirs[i][1], cc = dirs[i][2];
                ushort planes = BitConverter.ToUInt16(dirs[i], 4);
                ushort bpp = BitConverter.ToUInt16(dirs[i], 6);
                if (planes == 0) planes = 1;
                if (bpp == 0) bpp = 32;
                grp[g] = w; grp[g + 1] = hh; grp[g + 2] = cc; grp[g + 3] = 0;
                Buffer.BlockCopy(BitConverter.GetBytes(planes), 0, grp, g + 4, 2);
                Buffer.BlockCopy(BitConverter.GetBytes(bpp), 0, grp, g + 6, 2);
                Buffer.BlockCopy(BitConverter.GetBytes((uint)images[i].Length), 0, grp, g + 8, 4);
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)(i + 1)), 0, grp, g + 12, 2);
            }
            GCHandle gg = GCHandle.Alloc(grp, GCHandleType.Pinned);
            try
            {
                if (!UpdateResource(h, (IntPtr)14, (IntPtr)1, LANG, gg.AddrOfPinnedObject(), (uint)grp.Length))
                    throw new Exception("写入 RT_GROUP_ICON 失败：" + Marshal.GetLastWin32Error());
            }
            finally { gg.Free(); }
        }
        finally
        {
            if (!EndUpdateResource(h, false)) throw new Exception("EndUpdateResource 失败：" + Marshal.GetLastWin32Error());
        }
    }
}
"@
}
[HtswSfxIconPatcher]::Patch($SourceSfx, $IconFile, $OutputSfx)
Write-Output ("PATCHED_SFX {0} bytes {1}" -f (Get-Item -LiteralPath $OutputSfx).Length, (Get-FileHash -LiteralPath $OutputSfx -Algorithm SHA256).Hash)
