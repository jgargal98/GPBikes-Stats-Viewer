/*
 * gpbstats: GP Bikes plugin that records official lap and split times and
 * telemetry stamped with the game's own on-track clock.
 *
 * Every event (track + bike loaded) gets two files in <GP Bikes save folder>\gpbstats\:
 * a JSON Lines file (one record per line, so a crash never leaves a half-written
 * document behind) and a CSV with telemetry at 50 Hz. Problems go to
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
static HANDLE g_session = INVALID_HANDLE_VALUE; /* <stamp>.jsonl: events, runs, splits, laps */
static HANDLE g_csv = INVALID_HANDLE_VALUE;     /* <stamp>.csv: telemetry samples */

/* Telemetry goes through a buffer so the disk is touched every few seconds,
   not on every sample */
static char g_buf[65536];
static int g_buf_n;

/* Session state shared between callbacks */
static int g_run;           /* 1-based count of times the bike went on track in this event */
static int g_lap;           /* laps completed in the current run; 0 = out lap */
static float g_time;        /* latest on-track time, seconds */
static float g_dist;        /* latest position along the centreline, meters */
static float g_susp_max[2]; /* shock travel, meters: front, rear */

/* Track centre line, kept until the session file is open: the game may send it
   before or after EventInit */
#define MAX_SEGMENTS 4096
static SPluginsGPBTrackSegment_t g_segs[MAX_SEGMENTS];
static int g_nsegs;
static int g_track_pending;

/* Previous telemetry values, to log changes as events */
static int g_prev_valid;
static int g_prev_crashed, g_prev_pitlim, g_prev_tc, g_prev_eb, g_prev_aw;
static char g_prev_map[3];
static float g_track_len;   /* centreline length, meters */
static int g_tele_warned;   /* telemetry size mismatch already logged */

static HANDLE open_append(const char *path)
{
	return CreateFileA(path, FILE_APPEND_DATA, FILE_SHARE_READ_WRITE, 0, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, 0);
}

static void write_raw(HANDLE h, const char *s, int n)
{
	DWORD written;
	if (h != INVALID_HANDLE_VALUE && n > 0) WriteFile(h, s, (DWORD)n, &written, 0);
}

static void write_line(HANDLE h, Line *l)
{
	put(l, '\n');
	write_raw(h, l->s, l->n);
}

static void flush_csv(void)
{
	write_raw(g_csv, g_buf, g_buf_n);
	g_buf_n = 0;
}

static void buffer_csv(Line *l)
{
	int i;
	put(l, '\n');
	if (g_buf_n + l->n > (int)sizeof g_buf) flush_csv();
	for (i = 0; i < l->n; i++) g_buf[g_buf_n++] = l->s[i];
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
	flush_csv();
	if (g_session != INVALID_HANDLE_VALUE) CloseHandle(g_session);
	if (g_csv != INVALID_HANDLE_VALUE) CloseHandle(g_csv);
	g_session = g_csv = INVALID_HANDLE_VALUE;
}

static HANDLE open_in_dir(const char *stamp, int stamp_len, const char *ext)
{
	char path[400];
	int i, n = 0;
	for (i = 0; g_dir[i] && n < (int)sizeof path - 16; i++) path[n++] = g_dir[i];
	for (i = 0; i < stamp_len && n < (int)sizeof path - 16; i++) path[n++] = stamp[i];
	for (i = 0; ext[i]; i++) path[n++] = ext[i];
	path[n] = 0;
	return open_append(path);
}

/* One pair of files per event, named after the local time it started */
static void open_session(void)
{
	SYSTEMTIME st;
	Line stamp = {0}, header = {0};
	close_session();
	GetLocalTime(&st);
	put_int(&stamp, st.wYear); put(&stamp, '-'); put_2d(&stamp, st.wMonth); put(&stamp, '-'); put_2d(&stamp, st.wDay);
	put(&stamp, '_'); put_2d(&stamp, st.wHour); put(&stamp, '-'); put_2d(&stamp, st.wMinute); put(&stamp, '-'); put_2d(&stamp, st.wSecond);
	g_session = open_in_dir(stamp.s, stamp.n, ".jsonl");
	g_csv = open_in_dir(stamp.s, stamp.n, ".csv");
	if (g_session == INVALID_HANDLE_VALUE || g_csv == INVALID_HANDLE_VALUE) log_msg("could not create the session files");
	/* Same names and units as GP Bikes' own telemetry CSV, so the viewer can reuse its parser */
	puts_(&header, "Run,Lap,Time,Distance,PosX,PosY,Speed,Engine,Gear,Throttle,FrontBrake,RearBrake,Steer,LatAcc,LonAcc,"
	               "InputThrottle,Clutch,Lean,Pitch,PosZ,FrontSusp,RearSusp,FrontWheel,RearWheel,MatF,MatR,"
	               "CylHeadTemp,WaterTemp,Fuel,TyreFL,TyreFM,TyreFR,TyreRL,TyreRM,TyreRR,TC,EB,AW,ECU,Crashed,PitLim");
	write_line(g_csv, &header);
	g_run = g_lap = 0;
	g_time = 0;
}

/* Starts a record: {"type":"<type>","at":"<local time>" */
static void begin(Line *l, const char *type)
{
	l->n = 0;
	put(l, '{');
	put_key(l, "type"); put(l, '"'); puts_(l, type); put(l, '"');
	put_key(l, "at"); put_now(l, 1);
}

/* Adds where the record falls in the telemetry: run, on-track time and track position */
static void put_where(Line *l)
{
	put_key(l, "run"); put_int(l, g_run);
	put_key(l, "t"); put_float(l, g_time, 3);
	put_key(l, "d"); put_float(l, g_dist, 2);
}

static void end(Line *l)
{
	put(l, '}');
	write_line(g_session, l);
}

/* Writes the centre line as one record: {"type":"track","segments":[[type,length,
   radius,angle,x,y,height],...]}. It can run to many kilobytes, so the line is sent
   to the file in pieces as it fills */
static void write_track(void)
{
	Line l;
	int i;
	if (g_session == INVALID_HANDLE_VALUE || !g_nsegs) return;
	begin(&l, "track");
	put_key(&l, "segments");
	put(&l, '[');
	for (i = 0; i < g_nsegs; i++) {
		const SPluginsGPBTrackSegment_t *g = &g_segs[i];
		if (l.n > (int)sizeof l.s - 200) { write_raw(g_session, l.s, l.n); l.n = 0; }
		if (i) put(&l, ',');
		put(&l, '['); put_int(&l, g->m_iType);
		put(&l, ','); put_float(&l, g->m_fLength, 3);
		put(&l, ','); put_float(&l, g->m_fRadius, 3);
		put(&l, ','); put_float(&l, g->m_fAngle, 3);
		put(&l, ','); put_float(&l, g->m_afStart[0], 3);
		put(&l, ','); put_float(&l, g->m_afStart[1], 3);
		put(&l, ','); put_float(&l, g->m_fHeight, 3);
		put(&l, ']');
	}
	put(&l, ']');
	end(&l);
	g_track_pending = 0;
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
	log_msg("gpbstats 0.5 loaded (laps, splits, speed trap, events, track, telemetry at 50 Hz)");
	return GPB_TELEMETRY_50HZ;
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
	g_track_len = e.m_fTrackLength;
	g_susp_max[0] = e.m_afSuspMaxTravel[0];
	g_susp_max[1] = e.m_afSuspMaxTravel[1];
	begin(&l, "event");
	put_key(&l, "plugin"); puts_(&l, "\"gpbstats 0.5\"");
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
	put_key(&l, "maxFuel"); put_float(&l, e.m_fMaxFuel, 2);
	put_key(&l, "steerLock"); put_float(&l, e.m_fSteerLock, 1);
	put_key(&l, "dataSize"); put_int(&l, size);
	end(&l);
	if (g_track_pending) write_track();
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
	g_run++;
	g_lap = 0;
	g_prev_valid = 0; /* a new run starts without "changes" */
	begin(&l, "run");
	put_key(&l, "run"); put_int(&l, g_run);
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
	flush_csv();
	begin(&l, "runEnd");
	put_where(&l);
	end(&l);
}

/* Pausing is a natural moment to get buffered samples onto disk */
__declspec(dllexport) void RunStop(void)
{
	flush_csv();
}

__declspec(dllexport) void RunLap(void *data, int size)
{
	SPluginsGPBBikeLap_t lap;
	Line l;
	check_size("RunLap", size, (int)sizeof lap);
	copy_in(&lap, (int)sizeof lap, data, size);
	g_lap++;
	begin(&l, "lap");
	put_where(&l);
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
	put_where(&l);
	put_key(&l, "split"); put_int(&l, sp.m_iSplit);
	put_key(&l, "timeMs"); put_int(&l, sp.m_iSplitTime);
	put_key(&l, "bestDiffMs"); put_int(&l, sp.m_iBestDiff);
	end(&l);
}

static void put_csv_float(Line *l, float f, int decimals)
{
	put(l, ',');
	put_float(l, f, decimals);
}

static int same_map(const char *a, const char *b)
{
	int i;
	for (i = 0; i < 3; i++) {
		if (a[i] != b[i]) return 0;
		if (!a[i]) return 1;
	}
	return 1;
}

/* Writes an event record when something discrete changes between samples:
   crash, pit limiter, engine map, traction control, engine braking, anti-wheeling */
static void log_changes(const SPluginsGPBBikeData_t *b)
{
	Line l;
	if (g_prev_valid) {
		if (b->m_iCrashed != g_prev_crashed) {
			begin(&l, b->m_iCrashed ? "crash" : "crashEnd");
			put_where(&l);
			end(&l);
		}
		if (b->m_iPitLimiter != g_prev_pitlim) {
			begin(&l, "pitLimiter");
			put_where(&l);
			put_key(&l, "on"); put_int(&l, b->m_iPitLimiter);
			end(&l);
		}
	}
	/* ECU settings are logged once at the start of each run too, as a baseline */
	if (!g_prev_valid || b->m_iTractionControl != g_prev_tc || b->m_iEngineBraking != g_prev_eb ||
	    b->m_iAntiWheeling != g_prev_aw || !same_map(b->m_szEngineMapping, g_prev_map)) {
		begin(&l, "ecu");
		put_where(&l);
		put_key(&l, "map"); put_str(&l, b->m_szEngineMapping, 3);
		put_key(&l, "tc"); put_int(&l, b->m_iTractionControl);
		put_key(&l, "eb"); put_int(&l, b->m_iEngineBraking);
		put_key(&l, "aw"); put_int(&l, b->m_iAntiWheeling);
		end(&l);
	}
	g_prev_valid = 1;
	g_prev_crashed = b->m_iCrashed;
	g_prev_pitlim = b->m_iPitLimiter;
	g_prev_tc = b->m_iTractionControl;
	g_prev_eb = b->m_iEngineBraking;
	g_prev_aw = b->m_iAntiWheeling;
	g_prev_map[0] = b->m_szEngineMapping[0];
	g_prev_map[1] = b->m_szEngineMapping[1];
	g_prev_map[2] = b->m_szEngineMapping[2];
}

/* time: on-track time in seconds, as kept by the game. pos: 0 to 1 along the centreline */
__declspec(dllexport) void RunTelemetry(void *data, int size, float time, float pos)
{
	SPluginsGPBBikeData_t b;
	Line l;
	if (size != (int)sizeof b && !g_tele_warned) {
		check_size("RunTelemetry", size, (int)sizeof b);
		g_tele_warned = 1;
	}
	copy_in(&b, (int)sizeof b, data, size);
	g_time = time;
	g_dist = pos * g_track_len;
	l.n = 0;
	put_int(&l, g_run);
	put(&l, ','); put_int(&l, g_lap);
	put_csv_float(&l, time, 3);
	put_csv_float(&l, pos * g_track_len, 2);
	/* The map is the ground plane: world X and Z (Y is up) */
	put_csv_float(&l, b.m_fPosX, 2);
	put_csv_float(&l, b.m_fPosZ, 2);
	put_csv_float(&l, b.m_fSpeedometer * 3.6f, 2);
	put(&l, ','); put_int(&l, b.m_iRPM);
	put(&l, ','); put_int(&l, b.m_iGear);
	put_csv_float(&l, b.m_fThrottle * 100.0f, 1);
	/* Brake line pressure, kPa to bar as in the built-in plugin */
	put_csv_float(&l, b.m_afBrakePressure[0] / 100.0f, 2);
	put_csv_float(&l, b.m_afBrakePressure[1] / 100.0f, 2);
	put_csv_float(&l, b.m_fSteer, 2);
	put_csv_float(&l, b.m_fAccelerationX, 3);
	put_csv_float(&l, b.m_fAccelerationZ, 3);
	put_csv_float(&l, b.m_fInputThrottle * 100.0f, 1);
	put_csv_float(&l, b.m_fClutch * 100.0f, 1);
	put_csv_float(&l, b.m_fRoll, 2);
	put_csv_float(&l, b.m_fPitchRel, 2);
	put_csv_float(&l, b.m_fPosY, 2);
	/* Shock length as % of its travel, like the built-in plugin */
	put_csv_float(&l, g_susp_max[0] > 0 ? b.m_afSuspLength[0] / g_susp_max[0] * 100.0f : 0, 1);
	put_csv_float(&l, g_susp_max[1] > 0 ? b.m_afSuspLength[1] / g_susp_max[1] * 100.0f : 0, 1);
	put_csv_float(&l, b.m_afWheelSpeed[0], 2);
	put_csv_float(&l, b.m_afWheelSpeed[1], 2);
	put(&l, ','); put_int(&l, b.m_aiWheelMaterial[0]);
	put(&l, ','); put_int(&l, b.m_aiWheelMaterial[1]);
	put_csv_float(&l, b.m_fEngineTemperature, 1);
	put_csv_float(&l, b.m_fWaterTemperature, 1);
	put_csv_float(&l, b.m_fFuel, 2);
	{
		int w, k;
		for (w = 0; w < 2; w++)
			for (k = 0; k < 3; k++) put_csv_float(&l, b.m_aafTreadTemperature[w][k], 1);
	}
	put(&l, ','); put_int(&l, b.m_iTractionControl);
	put(&l, ','); put_int(&l, b.m_iEngineBraking);
	put(&l, ','); put_int(&l, b.m_iAntiWheeling);
	put(&l, ','); put_int(&l, b.m_iECUState);
	put(&l, ','); put_int(&l, b.m_iCrashed);
	put(&l, ','); put_int(&l, b.m_iPitLimiter);
	buffer_csv(&l);
	log_changes(&b);
}

/* Riders in the event, so speed records can be told apart by race number */
__declspec(dllexport) void RaceAddEntry(void *data, int size)
{
	SPluginsGPBRaceAddEntry_t e;
	Line l;
	check_size("RaceAddEntry", size, (int)sizeof e);
	copy_in(&e, (int)sizeof e, data, size);
	begin(&l, "entry");
	put_key(&l, "raceNum"); put_int(&l, e.m_iRaceNum);
	put_key(&l, "name"); put_str(&l, e.m_szName, 100);
	put_key(&l, "bike"); put_str(&l, e.m_szBikeName, 100);
	put_key(&l, "unactive"); put_int(&l, e.m_iUnactive);
	end(&l);
}

/* Speed trap crossed. The game does not say where the trap is: the time and
   track position of the latest telemetry sample place it */
__declspec(dllexport) void RaceSpeed(void *data, int size)
{
	SPluginsGPBRaceSpeed_t sp;
	Line l;
	check_size("RaceSpeed", size, (int)sizeof sp);
	copy_in(&sp, (int)sizeof sp, data, size);
	begin(&l, "speed");
	put_where(&l);
	put_key(&l, "raceNum"); put_int(&l, sp.m_iRaceNum);
	put_key(&l, "lap"); put_int(&l, sp.m_iLapNum);
	put_key(&l, "session"); put_int(&l, sp.m_iSession);
	put_key(&l, "kmh"); put_float(&l, sp.m_fSpeed * 3.6f, 2);
	end(&l);
}

/* Track centre line. Race data (start line and split positions) is ignored: it is
   known to be wrong in current GP Bikes builds */
__declspec(dllexport) void TrackCenterline(int count, SPluginsGPBTrackSegment_t *segs, void *race_data)
{
	int i;
	(void)race_data;
	if (!segs || count <= 0) return;
	if (count > MAX_SEGMENTS) { log_msg("track centre line has more segments than kept; truncated"); count = MAX_SEGMENTS; }
	for (i = 0; i < count; i++) g_segs[i] = segs[i];
	g_nsegs = count;
	g_track_pending = 1;
	write_track(); /* no-op until the session file is open */
}
