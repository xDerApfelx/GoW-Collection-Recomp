/* ps3kit (boot_main.cpp) only replaces the import entry __imp_getenv with its
 * cache. MinGW calls getenv directly; without this definition the linker adds
 * the import library's version, and __imp_getenv exists twice. */
extern char *(*__imp_getenv)(const char *);

char *getenv(const char *name) { return __imp_getenv(name); }
