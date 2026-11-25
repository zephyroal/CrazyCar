using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using QFramework;
using Utils;
using UnityEngine.ResourceManagement.AsyncOperations;

public class MPlayerStyle : MonoBehaviour, IController {
    public TextMesh nameText;
    public Transform carPos;

    public GameObject car;

    //特效
    public ParticleSystem[] wheelsParticeles;
    public TrailRenderer leftTrail;
    public TrailRenderer rightTrail;

    public GameObject waterWaveParticle;

    //漂移颜色有关
    public Color[] driftColors;
    public float driftPower = 0;

    //VFX
    public GameObject plexusVFX;

    private float screenEffectTime = 0;
    private float nextSelfEffectTime = 0;
    private float remoteDriftVisualUntil = 0;
    private int equipRequestId = 0;
    private MPlayer mPlayer;
    private bool isStartDrift = false;
    // 缓存架构引用，避免 FixedUpdate 热路径中每帧通过 IoC 容器查找
    private IPlayerManagerSystem _playerManager;
    private IScreenEffectsSystem _screenEffectsSystem;
    private IVibrationSystem _vibrationSystem;

    private void Awake() {
        _playerManager = this.GetSystem<IPlayerManagerSystem>();
        _screenEffectsSystem = this.GetSystem<IScreenEffectsSystem>();
        _vibrationSystem = this.GetSystem<IVibrationSystem>();
    }

    private void Start() {
        if (GetComponent<MPlayer>() != null) {
            mPlayer = GetComponent<MPlayer>();
        }

        this.RegisterEvent<StartDriftEvent>(OnStartDrift).UnRegisterWhenGameObjectDestroyed(gameObject);
        EndDrift();
        waterWaveParticle.gameObject.SetActiveFast(false);
    }

    private void OnStartDrift(StartDriftEvent e) {
        if (e.uid == mPlayer.userInfo.uid) {
            bool isSelf = _playerManager.SelfPlayer == mPlayer;
            EnableTrail();
            PlayDriftParticle();
            ChangeDriftColor();
            if (isSelf) {
                // 屏幕模糊与轮胎音只属于本地玩家，避免远端漂移影响本地镜头/音效
                EnableScreenEffect();
                this.GetSystem<ISoundSystem>().PlaySound(SoundType.WheelEngine);
            }

            isStartDrift = true;
            // 远端车没有本地物理，靠操作事件维持一小段尾焰/拖尾
            remoteDriftVisualUntil = Time.time + 0.5f;
        }
    }

    private void FixedUpdate() {
        if (mPlayer == null || mPlayer.isLockSpeed) {
            return;
        }

        if (isStartDrift) {
            if (_playerManager.SelfPlayer == mPlayer) {
                if (mPlayer.currentForce <= mPlayer.normalForce) {
                    EndDrift();
                }
            } else {
                if (mPlayer.isDrifting) {
                    remoteDriftVisualUntil = Time.time + 0.5f;
                } else if (Time.time >= remoteDriftVisualUntil) {
                    EndDrift();
                }
            }
        }

        if (_playerManager.SelfPlayer == mPlayer && !mPlayer.isGround) {
            // 腾空时按 8Hz 触发，避免每个 FixedUpdate 都震动/抖屏
            if (Time.unscaledTime >= nextSelfEffectTime) {
                nextSelfEffectTime = Time.unscaledTime + 0.12f;
                _screenEffectsSystem.ShakeCamera();
                _vibrationSystem.Haptic();
            }
        }
    }

    public async void ChangeEquip(int eid, string rid) {
        int requestId = ++equipRequestId;
        var obj = await this.GetSystem<IAddressableSystem>().LoadAssetAsync<GameObject>(Util.GetEquipUrl(rid));
        // 连续切车时只应用最后一次请求，避免旧资源晚到覆盖新车
        if (this == null || requestId != equipRequestId) {
            return;
        }

        if (obj.Status == AsyncOperationStatus.Succeeded) {
            if (car != null) {
                car.transform.SetParent(null);
                Destroy(car);
            }

            if (obj.Result == null || carPos == null) {
                return;
            }

            car = Instantiate(obj.Result);
            car.transform.SetParent(carPos.transform, false);
            car.transform.localPosition = carPos.localPosition;
        }
    }

    public void SetNameText(string name, bool isVIP = false) {
        nameText.text = name;
    }

    private void EndDrift() {
        DisableTrail();
        StopDriftParticle();
        if (_playerManager.SelfPlayer == mPlayer) {
            DisableScreenEffect();
            this.GetSystem<ISoundSystem>().StopAllSound();
        }
        isStartDrift = false;
    }

    private void PlayDriftParticle() {
        foreach (var tempParticle in wheelsParticeles) {
            if (!tempParticle.isPlaying) {
                tempParticle.Play();
            }
        }

        plexusVFX.gameObject.SetActiveFast(true);
    }

    private void StopDriftParticle() {
        foreach (var tempParticle in wheelsParticeles) {
            if (tempParticle.isPlaying) {
                tempParticle.Stop();
            }
        }

        plexusVFX.gameObject.SetActiveFast(false);
    }

    private void EnableTrail() {
        leftTrail.enabled = true;
        rightTrail.enabled = true;
    }

    private void DisableTrail() {
        leftTrail.enabled = false;
        rightTrail.enabled = false;
    }

    private void EnableScreenEffect() {
        screenEffectTime += Time.fixedDeltaTime;
        this.GetSystem<IScreenEffectsSystem>().SetMotionBlur(Mathf.Min(screenEffectTime, 0.14f));
    }

    private void DisableScreenEffect() {
        screenEffectTime = 0;
        this.GetSystem<IScreenEffectsSystem>().SetMotionBlur(screenEffectTime);
    }

    private void ChangeDriftColor() {
        foreach (var tempParticle in wheelsParticeles) {
            var t = tempParticle.main;
            t.startColor = driftColors[(int)mPlayer.driftLevel];
        }
    }

    private void OnTriggerEnter(Collider other) {
        if (other.tag == TagName.waterWave) {
            waterWaveParticle.SetActiveFast(true);
        }
    }

    private void OnTriggerExit(Collider other) {
        if (other.tag == TagName.waterWave) {
            waterWaveParticle.SetActiveFast(false);
        }
    }

    public IArchitecture GetArchitecture() {
        return CrazyCar.Interface;
    }
}