/* fprintf and printf that write a line with a single write call.
 *
 * The runtime turns the buffering of stdout and stderr off, so that no line is
 * missing after a crash. The C library's version then writes every character to
 * the file by itself: 17 to 32 ms for a long line of statistics, in the middle
 * of the graphics thread (every 32 frames and again every 5 seconds). */
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>

static int emit(FILE *f, const char *fmt, va_list ap)
{
    char small[4096], *p = small;
    va_list left;
    va_copy(left, ap);
    int n = vsnprintf(small, sizeof small, fmt, ap);
    if (n >= (int)sizeof small && (p = malloc((size_t)n + 1))) vsnprintf(p, (size_t)n + 1, fmt, left);
    va_end(left);
    if (!p) { p = small; n = (int)sizeof small - 1; }
    if (n > 0) fwrite(p, 1, (size_t)n, f);
    if (p != small) free(p);
    return n;
}

int fprintf(FILE *f, const char *fmt, ...)
{
    va_list ap;
    va_start(ap, fmt);
    const int n = emit(f, fmt, ap);
    va_end(ap);
    return n;
}

int printf(const char *fmt, ...)
{
    va_list ap;
    va_start(ap, fmt);
    const int n = emit(stdout, fmt, ap);
    va_end(ap);
    return n;
}
