/*
 * GP Bikes plugin API, interface version 9, data version 12.
 *
 * Only the structures this plugin reads are declared here. Layouts follow the
 * GP Bikes plugin SDK by PiBoSo, as transcribed in mxbmrp3
 * (https://github.com/thomas4f/mxbmrp3, MIT License, Copyright (c) 2025-2026 thomas4f).
 */
#ifndef GPB_API_H
#define GPB_API_H

#define GPB_MOD_DATA_VERSION 12
#define GPB_INTERFACE_VERSION 9

/* Return values of Startup(): rate at which RunTelemetry is called */
#define GPB_TELEMETRY_100HZ 0
#define GPB_TELEMETRY_50HZ 1
#define GPB_TELEMETRY_20HZ 2
#define GPB_TELEMETRY_10HZ 3

typedef struct
{
	char m_szRiderName[100];
	char m_szBikeID[100];
	char m_szBikeName[100];
	int m_iNumberOfGears;
	int m_iMaxRPM;
	int m_iLimiter;
	int m_iShiftRPM;
	float m_fEngineOptTemperature;       /* degrees Celsius */
	float m_afEngineTemperatureAlarm[2]; /* degrees Celsius. Lower and upper limits */
	float m_fMaxFuel;                    /* liters */
	float m_afSuspMaxTravel[2];          /* meters. 0 = front; 1 = rear */
	float m_fSteerLock;                  /* degrees */
	char m_szCategory[100];
	char m_szTrackID[100];
	char m_szTrackName[100];
	float m_fTrackLength;                /* centerline length. meters */
	int m_iType;                         /* 1 = testing; 2 = race */
} SPluginsGPBBikeEvent_t;

typedef struct
{
	int m_iSession;          /* testing: 0 = waiting; 1 = in progress. Race: 0 = waiting; 1 = practice; 2 = qualify; 3 = warmup; 4 = race */
	int m_iConditions;       /* 0 = sunny; 1 = cloudy; 2 = rainy */
	float m_fAirTemperature; /* degrees Celsius */
	float m_fTrackTemperature;
	char m_szSetupFileName[100];
} SPluginsGPBBikeSession_t;

typedef struct
{
	int m_iLapNum;  /* lap index */
	int m_iInvalid;
	int m_iLapTime; /* milliseconds */
	int m_iBest;    /* 1 = best lap */
} SPluginsGPBBikeLap_t;

typedef struct
{
	int m_iSplit;     /* split index */
	int m_iSplitTime; /* milliseconds */
	int m_iBestDiff;  /* milliseconds. Difference with best lap */
} SPluginsGPBBikeSplit_t;

#endif
