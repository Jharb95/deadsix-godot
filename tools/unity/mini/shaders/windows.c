// Hands a file to Microsoft's shader compiler, for check_shaders.py: windows.exe FILE FUNCTION KIND, next to d3dcompiler_47.dll
#include <windows.h>
#include <d3dcommon.h>
#include <stdio.h>
#include <stdlib.h>

typedef HRESULT(WINAPI *Read)(LPCVOID, SIZE_T, UINT, LPCSTR, ID3DBlob **);
typedef HRESULT(WINAPI *Compile)(LPCVOID, SIZE_T, LPCSTR, const void *, void *, LPCSTR, LPCSTR, UINT, UINT, ID3DBlob **, ID3DBlob **);

int main(int n, char **a)
{
    HMODULE all = LoadLibraryA("d3dcompiler_47.dll");
    FILE *f = n > 3 ? fopen(a[1], "rb") : NULL;
    if (!all || !f)
        return puts("error: no compiler or no file"), 2;
    fseek(f, 0, SEEK_END);
    long size = ftell(f);
    rewind(f);
    char *code = malloc(size);
    size = fread(code, 1, size, f);
    ID3DBlob *made = NULL, *said = NULL;
    const UINT oldNamesToo = 1 << 12, best = 1 << 15;
    HRESULT how = ((Compile)GetProcAddress(all, "D3DCompile"))(code, size, "shader", NULL, NULL, a[2], a[3], oldNamesToo | best, 0, &made, &said);
    if (said)
        fwrite(said->lpVtbl->GetBufferPointer(said), 1, said->lpVtbl->GetBufferSize(said), stdout);
    ID3DBlob *text = NULL;          // which pictures and samplers it really uses, in the comments at the top
    if (made && SUCCEEDED(((Read)GetProcAddress(all, "D3DDisassemble"))(made->lpVtbl->GetBufferPointer(made), made->lpVtbl->GetBufferSize(made), 0, NULL, &text)))
        fwrite(text->lpVtbl->GetBufferPointer(text), 1, text->lpVtbl->GetBufferSize(text), stdout);
    puts(FAILED(how) ? "\nerror: not made" : "\nfine");
    return FAILED(how);
}
