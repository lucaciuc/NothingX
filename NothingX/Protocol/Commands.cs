namespace NothingX.Protocol;

/// <summary>
/// All Nothing earbuds protocol command constants.
/// Reverse-engineered from com.nothing.base.protocol.constant.ProtocolConstant
/// </summary>
public static class Commands
{
    /// <summary>Query commands — read device state (base 0xC000)</summary>
    public static class Query
    {
        public const int BASE = 0xC000;
        public const int GET_PROTOCOL_VERSION = 0xC001;
        public const int GET_FIND_EAR_STATE = 0xC002;
        public const int GET_REMOTE_MTU = 0xC003;
        public const int GET_REMOTE_VID = 0xC004;
        public const int GET_REMOTE_DEVICE_IDENTIFICATION = 0xC005;
        public const int GET_REMOTE_CONFIGURATION = 0xC006;
        public const int GET_REMOTE_BATTERY_LEVEL = 0xC007;
        public const int GET_UPGRADE_CAPABILITY = 0xC008;
        public const int GET_SUPPORTED_GESTURE = 0xC009;
        public const int GET_EARPHONE_STATUS = 0xC00A;
        public const int GET_REMOTE_EXTRA_VERSION_CODE = 0xC00B;
        public const int GET_REMOTE_COLOR_ID = 0xC00C;
        public const int GET_SUPPORTED_FEATURE = 0xC00D;
        public const int GET_EXTRA_FEATURE_STATUS = 0xC00E;
        public const int GET_EQ_ID = 0xC00F;
        public const int GET_HIGH_VOLUME_GAIN_LEVEL = 0xC010;
        public const int GET_AUTO_POWER_OFF_TIME = 0xC011;
        public const int GET_EARPHONE_CONNECTED_STATUS = 0xC013;
        public const int GET_VOLUME = 0xC014;
        public const int GET_CODEC_CAPABILITY = 0xC015;
        public const int GET_MANUFACTURE = 0xC016;
        public const int GET_BOX_LED_COLOR = 0xC017;
        public const int GET_KEY_CONFIGURATION = 0xC018;
        public const int GET_DEVICE_WORKING_STATUS = 0xC019;
        public const int GET_DEVICE_MODEL = 0xC01C;
        public const int GET_NOISE_REDUCTION_CONFIGURATION = 0xC01D;
        public const int GET_HIGH_QUALITY_AUDIO = 0xC01D; // Alias: LDAC status (confirmed via btsnoop)
        public const int GET_CURRENT_NOISE_REDUCTION = 0xC01E;
        public const int GET_EQ_MODE = 0xC01F;
        public const int GET_PERSONALIZED_ANC = 0xC020;
        public const int GET_PERSONALIZED_NOISE_VALUE = 0xC021;
        public const int GET_MIMI_ENABLE = 0xC022;
        public const int GET_MIMI_INTENSITY = 0xC023;
        public const int GET_MIMI_PRESET_ID = 0xC024;
        public const int GET_MIMI_FITTING_TECH_LEVEL = 0xC025;
        public const int GET_3D_MODE = 0xC026;
        public const int GET_DUAL_ENABLE = 0xC027;
        public const int GET_DUAL_DEVICE_LIST = 0xC028;
        public const int GET_LHDC_COMMANDS = 0xC029;
        public const int GET_SUPPORTED_NOTIFICATION = 0xC03D;
        public const int GET_REGISTERED_NOTIFICATION = 0xC03E;
        public const int GET_HOST_UTC_TIME = 0xC03F;
        public const int GET_HOST_LAG_MODE = 0xC041;
        public const int GET_HOST_VERSION_DEVICE = 0xC042; // Firmware version string (e.g. "1.0.1.54")
        public const int GET_ADAPTIVE_EQ_MODE = 0xC043;
        public const int GET_SIMPLE_CUSTOM_EQ = 0xC044; // 3-band custom EQ (44 bytes)
        public const int GET_ADVANCE_CUSTOM_EQ_MODE = 0xC04C; // Verified from Nothing X 3.10.7 TWSDeviceExtKt
        public const int GET_ADVANCE_CUSTOM_EQ_VALUE = 0xC04D; // Verified from Nothing X 3.10.7 TWSDeviceExtKt (2B LE profile index)
        public const int GET_BASS_BOOST = 0xC04E;
        public const int GET_SPATIAL_AUDIO = 0xC04F;
        public const int GET_DIRAC_OPTEO_EQ = 0xC050; // CMF Buds 2 Plus Dirac Opteo EQ preset
        public const int GET_ANC_FIR_MODE = 0xC051;
        public const int GET_BASS_ENHANCER_MODE = 0xC053;
        public const int GET_SMART_FREE_MODE = 0xC054;
        public const int GET_SMART_ANC_MODE = 0xC055;
        public const int GET_LE_SWITCH = 0xC056;
        public const int GET_SYSTEM_AUDIO = 0xC057;
        public const int GET_HEADTRACK_START = 0xC058;
        public const int GET_LE_AUDIO_CONNECT_MODE = 0xC059;
        public const int GET_PERSONAL_SOUND_ENABLE = 0xC05A; // Verified in libapp.so @ 0x028a2b3c (getAudiodoProfileOn): [0x01]=On, [0x00]=Off
        public const int GET_AUDIODO_CONNECT_STATUS = 0xC05B; // Verified in libapp.so @ 0x028a2c3c (getAudiodoConnectStatus): [0x01]=Audiodo ASPEN attached, [0x00]=detached
        public const int GET_EXTRA_FEATURE_STATUS_INFO = 0xC05A; // Legacy alias
        public const int GET_SUPPORTED_BASS_BOOST = 0xC05B; // Legacy alias
        public const int GET_BOX_VERSION = 0xC05C;
        public const int GET_MUTUALLY_EXCLUSIVE = 0xC062;
        public const int GET_SKYWALK_SUPPORT = 0xC063;
        public const int GET_STUDIO_MODE = 0xC068;
        public const int GET_DETAIL_ENHANCEMENT = 0xC069;
        public const int GET_THIRD_DRIVER_ADVANCE_CUSTOM_EQ_MODE = 0xC06C;
        public const int GET_THIRD_DRIVER_ADVANCE_CUSTOM_EQ_VALUE = 0xC06D;
        public const int GET_SCENARIO_MODE = 0xC071;
        public const int GET_SOUND_MODE = 0xC072;
    }

    /// <summary>Set commands — write device settings (base 0xF000)</summary>
    public static class Set
    {
        public const int BASE = 0xF000;
        public const int SET_PROTOCOL_ACTIVATED = 0xF001;
        public const int SET_WHERE_AM_I = 0xF002;
        public const int SET_KEY_CONFIGURATION = 0xF003;
        public const int SET_EXTRA_FEATURE_STATUS = 0xF004;
        public const int SET_EQ_STATUS = 0xF005;
        public const int SET_HIGH_VOLUME_GAIN_LEVEL = 0xF006;
        public const int SET_BOX_LED_COLOR = 0xF009;
        public const int SET_UTC_TIME = 0xF00A; // Verified from Nothing X 3.10.7 TWSDevice.sendUtcTime (4B timestamp)
        public const int SET_AUTO_POWER_OFF_TIME = 0xF00B;
        public const int SET_NOISE_REDUCTION_CONFIGURATION = 0xF00E;
        public const int SET_CURRENT_NOISE_REDUCTION = 0xF00F;
        public const int SET_EQ_MODE = 0xF010;
        public const int SET_PERSONALIZED_ANC = 0xF011; // Verified from Nothing X 3.10.7 TWSDeviceExtKt.personalizedAnc
        public const int SET_CALIBRATION = 0xF012; // Verified from Nothing X 3.10.7 TWSDeviceExtKt.calibration (NOT notification registration)
        public const int UNREGISTER_NOTIFICATION = 0xF013;
        public const int SET_LEAK_DETECT = 0xF014; // Ear Tip Fit Test (0x01=start, 0x00=stop)
        public const int SET_MIMI_SWITCH = 0xF015;
        public const int SET_MIMI_INTENSITY = 0xF016;
        public const int SET_MIMI_PRESET_PAYLOAD = 0xF017;
        public const int SET_MIMI_PRESET = 0xF018;
        public const int SET_THIRD_SOUND = 0xF019;
        public const int SET_DUAL_ENABLE = 0xF01A;
        public const int SET_DUAL_DEVICE = 0xF01B;
        public const int SET_HIGH_QUALITY_AUDIO = 0xF01C; // LDAC/LHDC toggle (2B LE: 02=LDAC, 01=LHDC, 00=Off)
        public const int SET_DIRAC_OPTEO_EQ = 0xF01D; // CMF Buds 2 Plus EQ preset (payload: [preset, 0x00])
        public const int SET_LAG_MODE = 0xF040;
        public const int SET_SIMPLE_CUSTOM_EQ = 0xF041;
        public const int OTA_FIND_NEW_VERSION = 0xF044;
        public const int OTA_DOWNLOADED_NEW_VERSION = 0xF045;
        public const int OTA_STOP_ERROR = 0xF046;
        public const int SET_ADVANCE_CUSTOM_EQ_MODE = 0xF04F; // Verified from Nothing X 3.10.7 TWSDeviceExtKt
        public const int SET_ADVANCE_CUSTOM_EQ_VALUE = 0xF050; // Verified from Nothing X 3.10.7 TWSDeviceExtKt
        public const int SET_BASS_ENHANCER = 0xF051; // Bass Boost / Ultra Bass (byte0=enable, byte1=scaled level)
        public const int SET_SPATIAL_AUDIO = 0xF052;
        public const int SET_BASS_ENHANCER_MODE = 0xF057;
        public const int SET_SMART_FREE_MODE = 0xF058;
        public const int SET_SMART_ANC_MODE = 0xF059;
        public const int SET_PERSONAL_SOUND_ENABLE = 0xF05C; // Verified in libapp.so @ 0x01c2d4b8 (setAudiodoProfileOn): [0x01]=On, [0x00]=Off
        public const int SET_AUDIODO_CONNECT = 0xF05D; // Verified in libapp.so @ 0x01ba6ab8 (setAudiodoConnect): [0x01]=ASPEN connected, [0x00]=disconnected
        public const int SET_ESSENTIAL_RECORDING = 0xF062;
        public const int SET_DETAIL_ENHANCEMENT = 0xF069;
        public const int SET_THIRD_DRIVER_ADVANCE_CUSTOM_EQ_MODE = 0xF06C;
        public const int SET_THIRD_DRIVER_ADVANCE_CUSTOM_EQ_VALUE = 0xF06D;
        public const int SET_SCENARIO_MODE = 0xF075;
        public const int SET_SOUND_MODE_NORMAL = 0xF076;
        public const int SET_TIMEZONE = 0xF070; // Observed live in Nothing X 3.10.7 (4B UTC timestamp + 1B TZ code)
        public const int REGISTER_NOTIFICATION = 0xF03E; // Verified in ProtocolConstant$Set
        public const int UNREGISTER_NOTIFICATION_V2 = 0xF03F; // Verified in ProtocolConstant$Set
    }

    /// <summary>Notification commands — events pushed from earbuds (base 0xE000)</summary>
    public static class Notification
    {
        public const int BASE = 0xE000;
        public const int EVENT_BATTERY_CHANGED = 0xE001;
        public const int EVENT_DEVICE_STATUS_CHANGED = 0xE002;
        public const int EVENT_NOISE_REDUCTION_LEVEL_CHANGED = 0xE003;
        public const int EVENT_GAME_MODE_CHANGED = 0xE005;
        public const int EVENT_DUAL_DEVICE_SWITCH_STATE = 0xE006;
        public const int EVENT_WORKING_STATUS_CHANGE = 0xE009;
        public const int EVENT_LED_COLOR_SYNC_NOTIFICATION = 0xE00B;
        public const int EVENT_PERSONALIZE_SYNC_NOTIFICATION = 0xE00C;
        public const int EVENT_TIP_FIT_RESULT = 0xE00D;
        public const int EVENT_DUAL_DEVICE_CONNECT_STATE = 0xE00E;
        public const int NOTIFY_DISCONNECT_PROFILE = 0xE00F;
        public const int NOTIFY_REQUEST_START_OTA = 0xE010;
        public const int NOTIFY_REQUEST_STOP_OTA = 0xE011;
        public const int EVENT_MAGIC_BUTTON = 0xE014;
        public const int EVENT_HEAD_TRACK = 0xE015;
        public const int EVENT_LE_AUDIO_CONNECT = 0xE016;
        public const int EVENT_RECORDING = 0xE018;
        public const int EVENT_PERSONAL_SOUND_CHANGED = 0xE019; // Verified in libapp.so @ 0x02b73930: [profileOn (0xC05A), audiodoConnected (0xC05B)]
        public const int EVENT_STUDIO_MODE = 0xE01C;
    }

    /// <summary>Debug commands (base 0xFC00)</summary>
    public static class Debug
    {
        public const int BASE = 0xFC00;
        public const int ENTER_TEST_MODE = 0xFC01;
        public const int PARAMETER_NEGOTIATION = 0xFC02;
        public const int GET_FILE_LIST = 0xFC03;
        public const int QUERY_SINGLE_FILE_INFO = 0xFC04;
        public const int REQUEST_SINGLE_FILE_INFO = 0xFC05;
        public const int DEVICE_SEND_DATA = 0xFC06;
        public const int EXIT_TEST_MODE = 0xFC07;
        public const int CHANGE_LEVEL = 0xFC08;
        public const int GET_DEBUG_INFO = 0xFC09;
    }

    /// <summary>Get the human-readable name for a command ID</summary>
    public static string GetName(int commandId)
    {
        return commandId switch
        {
            Query.GET_REMOTE_BATTERY_LEVEL => "GetBattery",
            Query.GET_FIND_EAR_STATE => "GetFindEarState",
            Query.GET_UPGRADE_CAPABILITY => "GetUpgradeCapability",
            Query.GET_CURRENT_NOISE_REDUCTION => "GetAncMode",
            Query.GET_EQ_MODE => "GetEqMode",
            Query.GET_SIMPLE_CUSTOM_EQ => "GetSimpleCustomEq",
            Query.GET_ADVANCE_CUSTOM_EQ_VALUE => "GetAdvancedCustomEq",
            Query.GET_ADVANCE_CUSTOM_EQ_MODE => "GetAdvancedCustomEqMode",
            Query.GET_DIRAC_OPTEO_EQ => "GetDiracOpteoEq",
            Query.GET_HOST_VERSION_DEVICE => "GetFirmwareVersion",
            Query.GET_DEVICE_MODEL => "GetDeviceModel",
            Query.GET_PROTOCOL_VERSION => "GetProtocolVersion",
            Query.GET_EARPHONE_STATUS => "GetEarphoneStatus",
            Query.GET_SUPPORTED_FEATURE => "GetSupportedFeature",
            Query.GET_KEY_CONFIGURATION => "GetGestures",
            Query.GET_SPATIAL_AUDIO => "GetSpatialAudio",
            Query.GET_HOST_LAG_MODE => "GetLowLatency",
            Query.GET_REMOTE_CONFIGURATION => "GetConfig/SN",
            Query.GET_REMOTE_COLOR_ID => "GetColorId",
            Query.GET_BASS_BOOST => "GetUltraBass",
            Query.GET_DUAL_ENABLE => "GetDualConnection",
            Query.GET_DUAL_DEVICE_LIST => "GetDualDevices",
            Query.GET_LHDC_COMMANDS => "GetHighQualityAudio",
            Query.GET_EXTRA_FEATURE_STATUS => "GetExtraFeatures",
            Query.GET_PERSONAL_SOUND_ENABLE => "GetPersonalSoundOn",
            Query.GET_AUDIODO_CONNECT_STATUS => "GetAudiodoConnectStatus",
            Set.SET_PROTOCOL_ACTIVATED => "Activate",
            Set.SET_UTC_TIME => "SyncUtcTime",
            Set.SET_TIMEZONE => "SyncTimezone",
            Set.SET_BASS_ENHANCER => "SetUltraBass",
            Set.SET_DUAL_ENABLE => "SetDualConnection",
            Set.SET_DUAL_DEVICE => "SetDualDevice",
            Set.SET_HIGH_QUALITY_AUDIO => "SetHighQualityAudio",
            Set.SET_CURRENT_NOISE_REDUCTION => "SetAncMode",
            Set.SET_EQ_MODE => "SetEqMode",
            Set.SET_DIRAC_OPTEO_EQ => "SetDiracOpteoEq",
            Set.SET_SIMPLE_CUSTOM_EQ => "SetSimpleCustomEq",
            Set.SET_ADVANCE_CUSTOM_EQ_MODE => "SetAdvancedCustomEqMode",
            Set.SET_ADVANCE_CUSTOM_EQ_VALUE => "SetAdvancedCustomEq",
            Set.SET_WHERE_AM_I => "FindEarbuds",
            Set.SET_LAG_MODE => "SetLowLatency",
            Set.SET_SPATIAL_AUDIO => "SetSpatialAudio",
            Set.SET_KEY_CONFIGURATION => "SetGestures",
            Set.SET_EXTRA_FEATURE_STATUS => "SetExtraFeatures",
            Set.SET_LEAK_DETECT => "SetLeakDetect",
            Set.SET_CALIBRATION => "SetCalibration",
            Set.SET_PERSONAL_SOUND_ENABLE => "SetPersonalSoundOn",
            Set.SET_AUDIODO_CONNECT => "SetAudiodoConnect",
            Notification.EVENT_BATTERY_CHANGED => "BatteryChanged",
            Notification.EVENT_NOISE_REDUCTION_LEVEL_CHANGED => "AncChanged",
            Notification.EVENT_TIP_FIT_RESULT => "EarTipFitResult",
            Notification.EVENT_DEVICE_STATUS_CHANGED => "DeviceStatusChanged",
            Notification.EVENT_PERSONAL_SOUND_CHANGED => "PersonalSoundChanged",
            Notification.EVENT_DUAL_DEVICE_SWITCH_STATE => "DualSwitchChanged",
            Notification.EVENT_DUAL_DEVICE_CONNECT_STATE => "DualConnectChanged",
            _ => $"0x{commandId:X4}"
        };
    }
}
