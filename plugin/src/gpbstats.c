/*
 * gpbstats: GP Bikes plugin that records official lap and split times.
 *
 * Phase 1a: no telemetry yet. Every event (track + bike loaded) gets its own
 * JSON Lines file in <GP Bikes save folder>\gpbstats\, one record per line, so a
 * crash never leaves a half-written document behind. Problems go to
 * gpbstats\gpbstats.log.
 *
 * Built freestanding (no C runtime): only kernel32 is imported, so the DLL
 * needs nothing installed on the player's machine.
 */
#include "gpb_api.h"

/* --- Minimal kernel32 declarations (no Windows SDK needed) --------------- */

typedef void *HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
typedef unsigned short WORD;

typedef struct
{
	WORD wYear, wMonth, wDayOfWeek, wDay, wHour, wMinute, wSecond, wMilliseconds;
} SYSTEMTIME;

#define INVALID_HANDLE_VALUE ((HANDLE)(long long)-1)
#define FILE_APPEND_DATA 0x0004
#define FILE_SHARE_READ_WRITE 0x0003
#define OPEN_ALWAYS 4
#define FILE_ATTRIBUTE_NORMAL 0x80

__declspec(dllimport) BOOL __stdcall CreateDirectoryA(const char *path, void *security);
__declspec(dllimport) HANDLE __stdcall CreateFileA(const char *name, DWORD access, DWORD share, void *security,
                                                   DWORD disposition, DWORD flags, HANDLE templ);
__declspec(dllimport) BOOL __stdcall WriteFile(HANDLE file, const void *buf, DWORD len, DWORD *written, void *overlapped);
__declspec(dllimport) BOOL __stdcall CloseHandle(HANDLE h);
__declspec(dllimport) void __stdcall GetLocalTime(SYSTEMTIME *st);

/* The compiler may emit calls to these for struct copies and zeroing */
void *memset(void *dst, int c, unsigned long long n)
{
	unsigned char *d = dst;
	while (n--) *d++ = (unsigned char)c;
	return dst;
}
void *memcpy(void *dst, const void *src, unsigned long long n)
{
	unsigned char *d = dst;
	const unsigned char *s = src;
	while (n--) *d++ = *s++;
	return dst;
}
int _fltused = 0;

BOOL __stdcall DllMain(HANDLE inst, DWORD reason, void *reserved)
{
	(void)inst; (void)reason; (void)reserved;
	return 1;
}

/* --- Line builder --------------------------------------------------------- */

typedef struct
{
	char s[2048];
	int n;
} Line;

static void put(Line *l, char c)
{
	if (l->n < (int)sizeof l->s - 1) l->s[l->n++] = c;
}

static void puts_(Line *l, const char *s)
{
	while (*s) put(l, *s++);
}

static void put_int(Line *l, long long v)
{
	char tmp[24];
	int i = 0;
	unsigned long long u = v < 0 ? 0ull - (unsigned long long)v : (unsigned long long)v;
	if (v < 0) put(l, '-');
	do { tmp[i++] = (char)('0' + u % 10); u /= 10; } while (u);
	while (i) put(l, tmp[--i]);
}

/* Fixed-point float; NaN and infinities become null so the JSON stays valid */
static void put_float(Line *l, float f, int decimals)
{
	long long scale = 1, v;
	int i;
	if (f != f || f > 1e15f || f < -1e15f) { puts_(l, "null"); return; }
	for (i = 0; i < decimals; i++) scale *= 10;
	v = (long long)(f * (float)scale + (f < 0 ? -0.5f : 0.5f));
	if (v < 0) { put(l, '-'); v = -v; }
	put_int(l, v / scale);
	if (decimals) {
		long long frac = v % scale;
		put(l, '.');
		for (scale /= 10; scale; scale /= 10) { put(l, (char)('0' + frac / scale)); frac %= scale; }
	}
}

/* Game strings are fixed-size ANSI buffers: stop at the buffer end even without
   a terminator, escape for JSON and turn Latin-1 bytes into UTF-8 */
static void put_str(Line *l, const char *s, int max)
{
	int i;
	put(l, '"');
	for (i = 0; i < max && s[i]; i++) {
		unsigned char c = (unsigned char)s[i];
		if (c == '"' || c == '\\') { put(l, '\\'); put(l, (char)c); }
		else if (c < 0x20) put(l, ' ');
		else if (c < 0x80) put(l, (char)c);
		else { put(l, (char)(0xC0 | (c >> 6))); put(l, (char)(0x80 | (c & 0x3F))); }
	}
	put(l, '"');
}

static void put_key(Line *l, const char *key)
{
	if (l->n > 1) put(l, ',');
	put(l, '"');
	puts_(l, key);
	puts_(l, "\":");
}

static void put_2d(Line *l, int v)
{
	put(l, (char)('0' + v / 10 % 10));
	put(l, (char)('0' + v % 10));
}

/* Local wall-clock time as YYYY-MM-DDThh:mm:ss, optionally as a JSON string */
static void put_now(Line *l, int quoted)
{
	SYSTEMTIME st;
	GetLocalTime(&st);
	if (quoted) put(l, '"');
	put_int(l, st.wYear); put(l, '-'); put_2d(l, st.wMonth); put(l, '-'); put_2d(l, st.wDay);
	put(l, 'T'); put_2d(l, st.wHour); put(l, ':'); put_2d(l, st.wMinute); put(l, ':'); put_2d(l, st.wSecond);
	if (quoted) put(l, '"');
}

/* --- Files ---------------------------------------------------------------- */

static char g_dir[300];          /* <save path>\gpbstats\ */
static HANDLE g_log = INVALID_HANDLE_VALUE;
static HANDLE g_session = INVALID_HANDLE_VALUE;

static HANDLE open_append(const char *path)
{
	return CreateFileA(path, FILE_APPEND_DATA, FILE_SHARE_READ_WRITE, 0, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, 0);
}

static void write_line(HANDLE h, Line *l)
{
	DWORD written;
	if (h == INVALID_HANDLE_VALUE) return;
	put(l, '\n');
	WriteFile(h, l->s, (DWORD)l->n, &written, 0);
}

static void log_msg(const char *msg)
{
	Line l = {0};
	put_now(&l, 0);
	put(&l, ' ');
	puts_(&l, msg);
	write_line(g_log, &l);
}

/* Logs when the game hands over a structure of another size than expected:
   the sign of a game update that changed the interface */
static void check_size(const char *what, int got, int expected)
{
	Line l = {0};
	if (got == expected) return;
	put_now(&l, 0);
	puts_(&l, " size mismatch in ");
	puts_(&l, what);
	puts_(&l, ": got ");
	put_int(&l, got);
	puts_(&l, ", expected ");
	put_int(&l, expected);
	write_line(g_log, &l);
}

/* Copies at most sizeof(dst) bytes into a zeroed struct, so a shorter or longer
   structure from another game version can never be read out of bounds */
static void copy_in(void *dst, int dst_size, const void *src, int src_size)
{
	int n = src_size < dst_size ? src_size : dst_size;
	memset(dst, 0, (unsigned long long)dst_size);
	if (src && n > 0) memcpy(dst, src, (unsigned long long)n);
}

static void close_session(void)
{
	if (g_session != INVALID_HANDLE_VALUE) CloseHandle(g_session);
	g_session = INVALID_HANDLE_VALUE;
}

/* One file per event, named after the local time it started */
static void open_session(void)
{
	char path[400];
	SYSTEMTIME st;
	Line name = {0};
	int i, n = 0;
	close_session();
	GetLocalTime(&st);
	put_int(&name, st.wYear); put(&name, '-'); put_2d(&name, st.wMonth); put(&name, '-'); put_2d(&name, st.wDay);
	put(&name, '_'); put_2d(&name, st.wHour); put(&name, '-'); put_2d(&name, st.wMinute); put(&name, '-'); put_2d(&name, st.wSecond);
	puts_(&name, ".jsonl");
	for (i = 0; g_dir[i] && n < (int)sizeof path - 1; i++) path[n++] = g_dir[i];
	for (i = 0; i < name.n && n < (int)sizeof path - 1; i++) path[n++] = name.s[i];
	path[n] = 0;
	g_session = open_append(path);
	if (g_session == INVALID_HANDLE_VALUE) log_msg("could not create the session file");
}

/* Starts a record: {"type":"<type>","at":"<local time>" */
static void begin(Line *l, const char *type)
{
	l->n = 0;
	put(l, '{');
	put_key(l, "type"); put(l, '"'); puts_(l, type); put(l, '"');
	put_key(l, "at"); put_now(l, 1);
}

static void end(Line *l)
{
	put(l, '}');
	write_line(g_session, l);
}

/* --- Plugin API ----------------------------------------------------------- */

__declspec(dllexport) char *GetModID(void)
{
	static char id[] = "gpbikes";
	return id;
}

__declspec(dllexport) int GetModDataVersion(void) { return GPB_MOD_DATA_VERSION; }
__declspec(dllexport) int GetInterfaceVersion(void) { return GPB_INTERFACE_VERSION; }

__declspec(dllexport) int Startup(char *save_path)
{
	char path[400];
	int n = 0, i;
	const char *sub = "gpbstats\\";
	for (i = 0; save_path && save_path[i] && n < (int)sizeof g_dir - 16; i++) g_dir[n++] = save_path[i];
	if (n && g_dir[n - 1] != '\\' && g_dir[n - 1] != '/') g_dir[n++] = '\\';
	for (i = 0; sub[i]; i++) g_dir[n++] = sub[i];
	g_dir[n] = 0;
	CreateDirectoryA(g_dir, 0); /* fails harmlessly if it exists */

	for (n = 0; g_dir[n]; n++) path[n] = g_dir[n];
	for (i = 0, sub = "gpbstats.log"; sub[i]; i++) path[n++] = sub[i];
	path[n] = 0;
	g_log = open_append(path);
	log_msg("gpbstats loaded (phase 1a: laps and splits)");
	/* No RunTelemetry export yet, so the rate does not matter */
	return GPB_TELEMETRY_10HZ;
}

__declspec(dllexport) void Shutdown(void)
{
	close_session();
	log_msg("gpbstats unloaded");
	if (g_log != INVALID_HANDLE_VALUE) CloseHandle(g_log);
	g_log = INVALID_HANDLE_VALUE;
}

__declspec(dllexport) void EventInit(void *data, int size)
{
	SPluginsGPBBikeEvent_t e;
	Line l;
	check_size("EventInit", size, (int)sizeof e);
	copy_in(&e, (int)sizeof e, data, size);
	open_session();
	begin(&l, "event");
	put_key(&l, "plugin"); puts_(&l, "\"gpbstats 0.1\"");
	put_key(&l, "rider"); put_str(&l, e.m_szRiderName, 100);
	put_key(&l, "bikeId"); put_str(&l, e.m_szBikeID, 100);
	put_key(&l, "bike"); put_str(&l, e.m_szBikeName, 100);
	put_key(&l, "category"); put_str(&l, e.m_szCategory, 100);
	put_key(&l, "trackId"); put_str(&l, e.m_szTrackID, 100);
	put_key(&l, "track"); put_str(&l, e.m_szTrackName, 100);
	put_key(&l, "trackLength"); put_float(&l, e.m_fTrackLength, 2);
	put_key(&l, "eventType"); put_int(&l, e.m_iType);
	put_key(&l, "gears"); put_int(&l, e.m_iNumberOfGears);
	put_key(&l, "maxRpm"); put_int(&l, e.m_iMaxRPM);
	put_key(&l, "limiter"); put_int(&l, e.m_iLimiter);
	put_key(&l, "shiftRpm"); put_int(&l, e.m_iShiftRPM);
	put_key(&l, "dataSize"); put_int(&l, size);
	end(&l);
}

__declspec(dllexport) void EventDeinit(void)
{
	Line l;
	begin(&l, "eventEnd");
	end(&l);
	close_session();
}

/* Called each time the bike goes on track */
__declspec(dllexport) void RunInit(void *data, int size)
{
	SPluginsGPBBikeSession_t s;
	Line l;
	check_size("RunInit", size, (int)sizeof s);
	copy_in(&s, (int)sizeof s, data, size);
	begin(&l, "run");
	put_key(&l, "session"); put_int(&l, s.m_iSession);
	put_key(&l, "conditions"); put_int(&l, s.m_iConditions);
	put_key(&l, "airTemp"); put_float(&l, s.m_fAirTemperature, 1);
	put_key(&l, "trackTemp"); put_float(&l, s.m_fTrackTemperature, 1);
	put_key(&l, "setup"); put_str(&l, s.m_szSetupFileName, 100);
	put_key(&l, "dataSize"); put_int(&l, size);
	end(&l);
}

__declspec(dllexport) void RunDeinit(void)
{
	Line l;
	begin(&l, "runEnd");
	end(&l);
}

__declspec(dllexport) void RunLap(void *data, int size)
{
	SPluginsGPBBikeLap_t lap;
	Line l;
	check_size("RunLap", size, (int)sizeof lap);
	copy_in(&lap, (int)sizeof lap, data, size);
	begin(&l, "lap");
	put_key(&l, "lap"); put_int(&l, lap.m_iLapNum);
	put_key(&l, "timeMs"); put_int(&l, lap.m_iLapTime);
	put_key(&l, "invalid"); put_int(&l, lap.m_iInvalid);
	put_key(&l, "best"); put_int(&l, lap.m_iBest);
	end(&l);
}

__declspec(dllexport) void RunSplit(void *data, int size)
{
	SPluginsGPBBikeSplit_t sp;
	Line l;
	check_size("RunSplit", size, (int)sizeof sp);
	copy_in(&sp, (int)sizeof sp, data, size);
	begin(&l, "split");
	put_key(&l, "split"); put_int(&l, sp.m_iSplit);
	put_key(&l, "timeMs"); put_int(&l, sp.m_iSplitTime);
	put_key(&l, "bestDiffMs"); put_int(&l, sp.m_iBestDiff);
	end(&l);
}
