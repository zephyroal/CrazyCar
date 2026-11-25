﻿using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using UnityEngine;
using QFramework;

[Serializable]
public class SystemSettingsInfo : ISerializable {
    public string language;
    public bool isOnMusic;
    public bool isOnSound;
    public bool isOnVibration;
    private static string fileName = "settings.stf";

    public SystemSettingsInfo() {
    }

    private SystemSettingsInfo(SerializationInfo info, StreamingContext ctxt) {
        language = info.GetString("language");
        isOnMusic = info.GetBoolean("isOnMusic");
        isOnSound = info.GetBoolean("isOnSound");
        isOnVibration = info.GetBoolean("isOnVibration");
    }

    public void GetObjectData(SerializationInfo info, StreamingContext ctxt) {
        info.AddValue("language", language);
        info.AddValue("isOnMusic", isOnMusic);
        info.AddValue("isOnSound", isOnSound);
        info.AddValue("isOnVibration", isOnVibration);
    }

    public static void SaveSystemInfo(SystemSettingsInfo ss) {
#if UNITY_MINIGAME || UNITY_WEBGL
        // WebGL/小游戏不支持 BinaryFormatter + File 的可靠组合，改用 PlayerPrefs
        PlayerPrefs.SetString("cc_settings_language", ss.language ?? "en");
        PlayerPrefs.SetInt("cc_settings_music", ss.isOnMusic ? 1 : 0);
        PlayerPrefs.SetInt("cc_settings_sound", ss.isOnSound ? 1 : 0);
        PlayerPrefs.SetInt("cc_settings_vibration", ss.isOnVibration ? 1 : 0);
        PlayerPrefs.Save();
#else
        Stream steam = File.Open(Path.Combine(Application.persistentDataPath, fileName), FileMode.Create);

        var bf = new BinaryFormatter();
        bf.Serialize(steam, ss);
        steam.Close();
#endif
    }

    public static void DelFile() {
#if UNITY_MINIGAME || UNITY_WEBGL
        PlayerPrefs.DeleteKey("cc_settings_language");
        PlayerPrefs.DeleteKey("cc_settings_music");
        PlayerPrefs.DeleteKey("cc_settings_sound");
        PlayerPrefs.DeleteKey("cc_settings_vibration");
        PlayerPrefs.Save();
#else
        File.Delete(Path.Combine(Application.persistentDataPath, fileName));
#endif
    }

    public static SystemSettingsInfo ParseSystemInfo() {
#if UNITY_MINIGAME || UNITY_WEBGL
        if (!PlayerPrefs.HasKey("cc_settings_language") && !PlayerPrefs.HasKey("cc_settings_music")) {
            return null;
        }

        SystemSettingsInfo webInfo = new SystemSettingsInfo();
        webInfo.language = PlayerPrefs.GetString("cc_settings_language", "en");
        webInfo.isOnMusic = PlayerPrefs.GetInt("cc_settings_music", 1) == 1;
        webInfo.isOnSound = PlayerPrefs.GetInt("cc_settings_sound", 1) == 1;
        webInfo.isOnVibration = PlayerPrefs.GetInt("cc_settings_vibration", 1) == 1;
        return webInfo;
#else
        Stream stream = File.Open(Path.Combine(Application.persistentDataPath, fileName), FileMode.OpenOrCreate);
        BinaryFormatter bf = new BinaryFormatter();
        SystemSettingsInfo mp = null;
        try {
            mp = (SystemSettingsInfo)bf.Deserialize(stream);
        } catch {
            // ignore exception
        }

        stream.Close();
        return mp;
#endif
    }

    public SystemSettingsInfo Clone() {
        SystemSettingsInfo info = new SystemSettingsInfo();
        info.language = language;
        info.isOnMusic = isOnMusic;
        info.isOnSound = isOnSound;
        info.isOnVibration = isOnVibration;
        return info;
    }

    public bool EqualTo(SystemSettingsInfo info) {
        return info.language == language &&
               info.isOnMusic == isOnMusic &&
               info.isOnSound == isOnSound &&
               info.isOnVibration == isOnVibration;
    }
}

public interface ISettingsModel : IModel {
    public BindableProperty<string> Language { get; }
    public BindableProperty<bool> IsOnMusic { get; }
    public BindableProperty<bool> IsOnSound { get; }
    public BindableProperty<bool> IsOnVibration { get; }

    public void SaveSystemInfo(SystemSettingsInfo ss);
    public void DelFile();
}

public class SettingsModel : AbstractModel, ISettingsModel {
    public BindableProperty<string> Language { get; } = new BindableProperty<string>();

    public BindableProperty<bool> IsOnMusic { get; } = new BindableProperty<bool>();

    public BindableProperty<bool> IsOnSound { get; } = new BindableProperty<bool>();

    public BindableProperty<bool> IsOnVibration { get; } = new BindableProperty<bool>();

    private void SetContent(SystemSettingsInfo ss) {
        Language.Value = ss.language;
        IsOnMusic.Value = ss.isOnMusic;
        IsOnSound.Value = ss.isOnSound;
        IsOnVibration.Value = ss.isOnVibration;
    }

    public void DelFile() {
        SystemSettingsInfo.DelFile();
    }


    public void SaveSystemInfo(SystemSettingsInfo ss) {
        SetContent(ss);
        SystemSettingsInfo.SaveSystemInfo(ss);
    }

    protected override void OnInit() {
        SystemSettingsInfo settingsInfo = SystemSettingsInfo.ParseSystemInfo();
        if (settingsInfo == null) {
            Debug.Log("Load local setting");
            settingsInfo = new SystemSettingsInfo();
            settingsInfo.language = "en";
            settingsInfo.isOnMusic = true;
            settingsInfo.isOnSound = true;
            settingsInfo.isOnVibration = true;
            SystemSettingsInfo.SaveSystemInfo(settingsInfo);
        }

        SetContent(settingsInfo);
    }
}