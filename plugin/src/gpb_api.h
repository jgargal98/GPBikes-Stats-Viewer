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
	int m_iRPM;                     /* engine rpm */
	float m_fEngineTemperature;     /* degrees Celsius */
	float m_fWaterTemperature;      /* degrees Celsius */
	int m_iGear;                    /* 0 = Neutral */
	float m_fFuel;                  /* liters */
	float m_fSpeedometer;           /* meters/second */
	float m_fPosX, m_fPosY, m_fPosZ; /* world position of a reference point attached to chassis (not CG). Y is up */
	float m_fVelocityX, m_fVelocityY, m_fVelocityZ; /* velocity of CG in world coordinates. meters/second */
	float m_fAccelerationX, m_fAccelerationY, m_fAccelerationZ; /* acceleration of CG local to chassis rotation, in G, averaged over the latest 10 ms */
	float m_aafRot[3][3];           /* rotation matrix of the chassis. It incorporates lean and wheeling */
	float m_fYaw, m_fPitch, m_fRoll; /* degrees, -180 to 180 */
	float m_fYawVelocity, m_fPitchVelocity, m_fRollVelocity; /* degrees / second */
	float m_fPitchRel, m_fRollRel;  /* angles relative to the ground. degrees */
	float m_afSuspLength[2];        /* shocks length. meters. 0 = front; 1 = rear */
	float m_afSuspVelocity[2];      /* shocks velocity. meters/second */
	int m_iCrashed;                 /* 1 = rider is detached from bike */
	float m_fSteer;                 /* degrees. Negative = right */
	float m_fInputThrottle;         /* 0 to 1 */
	float m_fThrottle;              /* 0 to 1 */
	float m_fFrontBrake;            /* 0 to 1 */
	float m_fRearBrake;             /* 0 to 1 */
	float m_fClutch;                /* 0 to 1. 0 = fully engaged */
	float m_afWheelSpeed[2];        /* meters/second. 0 = front; 1 = rear */
	int m_aiWheelMaterial[2];       /* material index. 0 = not in contact */
	float m_aafTreadTemperature[2][3]; /* degrees Celsius. 0 = left; 1 = middle; 2 = right */
	float m_afBrakePressure[2];     /* kPa */
	float m_fSteerTorque;           /* Nm */
	int m_iPitLimiter;              /* 1 = pit limiter is activated */
	int m_iECUMode;                 /* 0 = engine mapping; 1 = traction control; 2 = engine braking */
	char m_szEngineMapping[3];
	int m_iTractionControl;
	int m_iEngineBraking;
	int m_iAntiWheeling;
	int m_iECUState;                /* bit field. Bit 1 = TC active; bit 2 = engine braking active; bit 3 = antiwheeling active */
	float m_fRiderLRLean;           /* rider lateral lean. -1 to 1 */
} SPluginsGPBBikeData_t;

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

/* Track centre line, as consecutive straight and curved segments */
typedef struct
{
	int m_iType;       /* 0 = straight; 1 = curve */
	float m_fLength;   /* meters */
	float m_fRadius;   /* curve radius in meters. < 0 for left curves; 0 for straights */
	float m_fAngle;    /* start angle in degrees. 0 = north */
	float m_afStart[2]; /* start position in meters */
	float m_fHeight;   /* start height in meters */
} SPluginsGPBTrackSegment_t;

/* Race data: sent for every rider in the event, including the player */

typedef struct
{
	int m_iRaceNum;              /* unique race number */
	char m_szName[100];
	char m_szBikeName[100];
	char m_szBikeShortName[100];
	char m_szCategory[100];
	int m_iUnactive;             /* if set to 1, the rider left the event and the following fields are not set */
	int m_iNumberOfGears;
	int m_iMaxRPM;
} SPluginsGPBRaceAddEntry_t;

typedef struct
{
	int m_iSession;  /* testing: 0 = waiting; 1 = in progress. Race: 0 = waiting; 1 = practice; 2 = qualify; 3 = warmup; 4 = race */
	int m_iRaceNum;  /* race number */
	int m_iLapNum;   /* lap index */
	float m_fSpeed;  /* meters/second */
} SPluginsGPBRaceSpeed_t;

#endif
