using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Duckov.Modding;
using UnityEngine;
using FMODUnity;
using FMOD;

namespace Rush_Duckov
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private KeyCode sprintKey = KeyCode.LeftShift;
        private const string SPRINT_KEY_SETTING = "SprintKey";
        
        private float dashSpeed = 20f;
        private const string DASH_SPEED_SETTING = "DashSpeed";
        
        private float dashDistance = 5f;
        private const string DASH_DISTANCE_SETTING = "DashDistance";

        private bool enableAudio = true;
        private const string ENABLE_AUDIO_SETTING = "EnableAudio";

        private bool enableVisuals = true;
        private const string ENABLE_VISUALS_SETTING = "EnableVisuals";

        private float particleEmissionRate = 50f;
        private const string PARTICLE_EMISSION_SETTING = "ParticleEmission";

        private bool useDoubleClick = true;
        private const string USE_DOUBLE_CLICK_SETTING = "UseDoubleClick";

        private float lastTapTime = 0f;
        private bool isDashing = false;
        private const float DOUBLE_TAP_THRESHOLD = 0.3f;

        private Sound rushSound;
        private bool soundLoaded = false;

        private ParticleSystem? dashParticles;

        void Awake()
        {
            UnityEngine.Debug.Log("Rush_Duckov Awake called.");
        }

        protected override void OnAfterSetup()
        {
            base.OnAfterSetup();
            // Initialize ModSettings
            if (!string.IsNullOrEmpty(info.name) && ModSettingAPI.Init(info))
            {
                // Add KeyBinding setting
                ModSettingAPI.AddKeybinding(SPRINT_KEY_SETTING, "双击冲刺按键", sprintKey, KeyCode.LeftShift, (newKey) =>
                {
                    sprintKey = newKey;
                    UnityEngine.Debug.Log($"Sprint key changed to: {sprintKey}");
                });

                // Add Dash Speed setting
                ModSettingAPI.AddSlider(DASH_SPEED_SETTING, "冲刺速度", dashSpeed, new Vector2(5f, 50f), (val) =>
                {
                    dashSpeed = val;
                });

                // Add Dash Distance setting
                ModSettingAPI.AddSlider(DASH_DISTANCE_SETTING, "冲刺距离", dashDistance, new Vector2(1f, 20f), (val) =>
                {
                    dashDistance = val;
                });

                // Add Audio Toggle setting
                ModSettingAPI.AddToggle(ENABLE_AUDIO_SETTING, "开启冲刺语音", enableAudio, (val) =>
                {
                    enableAudio = val;
                });

                // Add Visuals Toggle setting
                ModSettingAPI.AddToggle(ENABLE_VISUALS_SETTING, "开启冲刺特效", enableVisuals, (val) =>
                {
                    enableVisuals = val;
                });

                // Add Particle Emission setting
                ModSettingAPI.AddSlider(PARTICLE_EMISSION_SETTING, "特效粒子数量", particleEmissionRate, new Vector2(10f, 200f), (val) =>
                {
                    particleEmissionRate = val;
                });

                // Add Trigger Mode setting
                ModSettingAPI.AddToggle(USE_DOUBLE_CLICK_SETTING, "双击触发冲刺 (关闭则为单击)", useDoubleClick, (val) =>
                {
                    useDoubleClick = val;
                });

                // Add Reset Button
                ModSettingAPI.AddButton("ResetSettings", "重置所有设置", "重置", () =>
                {
                    sprintKey = KeyCode.LeftShift;
                    dashSpeed = 20f;
                    dashDistance = 5f;
                    enableAudio = true;
                    enableVisuals = true;
                    particleEmissionRate = 50f;
                    useDoubleClick = true;

                    // Update UI values manually if API supported it, but here we just reset internal state.
                    // The user might need to reopen settings or we rely on ModSettingAPI to refresh if possible.
                    // Since we can't force UI refresh easily without API support, we just log it.
                    UnityEngine.Debug.Log("Settings reset to default.");
                    
                    // Force save these defaults
                    ModSettingAPI.SetValue(SPRINT_KEY_SETTING, sprintKey);
                    ModSettingAPI.SetValue(DASH_SPEED_SETTING, dashSpeed);
                    ModSettingAPI.SetValue(DASH_DISTANCE_SETTING, dashDistance);
                    ModSettingAPI.SetValue(ENABLE_AUDIO_SETTING, enableAudio);
                    ModSettingAPI.SetValue(ENABLE_VISUALS_SETTING, enableVisuals);
                    ModSettingAPI.SetValue(PARTICLE_EMISSION_SETTING, particleEmissionRate);
                    ModSettingAPI.SetValue(USE_DOUBLE_CLICK_SETTING, useDoubleClick);
                });

                // Load saved value if exists
                if (ModSettingAPI.GetSavedValue(SPRINT_KEY_SETTING, out KeyCode savedKey))
                {
                    sprintKey = savedKey;
                }
                if (ModSettingAPI.GetSavedValue(DASH_SPEED_SETTING, out float savedSpeed))
                {
                    dashSpeed = savedSpeed;
                }
                if (ModSettingAPI.GetSavedValue(DASH_DISTANCE_SETTING, out float savedDistance))
                {
                    dashDistance = savedDistance;
                }
                if (ModSettingAPI.GetSavedValue(ENABLE_AUDIO_SETTING, out bool savedAudio))
                {
                    enableAudio = savedAudio;
                }
                if (ModSettingAPI.GetSavedValue(ENABLE_VISUALS_SETTING, out bool savedVisuals))
                {
                    enableVisuals = savedVisuals;
                }
                if (ModSettingAPI.GetSavedValue(PARTICLE_EMISSION_SETTING, out float savedEmission))
                {
                    particleEmissionRate = savedEmission;
                }
                if (ModSettingAPI.GetSavedValue(USE_DOUBLE_CLICK_SETTING, out bool savedDoubleClick))
                {
                    useDoubleClick = savedDoubleClick;
                }

                StartCoroutine(LoadAudio(Path.Combine(info.path, "rush.wav")));
            }
            else
            {
                UnityEngine.Debug.LogError("Failed to initialize ModSettingAPI. Make sure ModSetting mod is installed and enabled.");
            }
        }

        IEnumerator LoadAudio(string path)
        {
            if (!File.Exists(path))
            {
                UnityEngine.Debug.LogError($"File not found: {path}");
                yield break;
            }

            byte[] fileData = File.ReadAllBytes(path);
            UnityEngine.Debug.Log($"Read {fileData.Length} bytes from {path}");

            CREATESOUNDEXINFO exinfo = new CREATESOUNDEXINFO();
            exinfo.cbsize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(CREATESOUNDEXINFO));
            exinfo.length = (uint)fileData.Length;

            // Use FMOD to create sound from memory
            RESULT result = RuntimeManager.CoreSystem.createSound(fileData, MODE.OPENMEMORY | MODE.CREATESAMPLE, ref exinfo, out rushSound);

            if (result == RESULT.OK)
            {
                soundLoaded = true;
                UnityEngine.Debug.Log("FMOD Sound created successfully.");
            }
            else
            {
                UnityEngine.Debug.LogError($"FMOD createSound failed: {result}");
            }
            
            yield return null;
        }

        void Update()
        {
            if (CharacterMainControl.Main == null) return;

            if (Input.GetKeyDown(sprintKey))
            {
                bool shouldDash = false;
                if (useDoubleClick)
                {
                    if (Time.time - lastTapTime < DOUBLE_TAP_THRESHOLD)
                    {
                        shouldDash = true;
                    }
                    lastTapTime = Time.time;
                }
                else
                {
                    shouldDash = true;
                }

                if (shouldDash && !isDashing)
                {
                    StartCoroutine(Dash());
                }
            }
        }

        IEnumerator Dash()
        {
            if (enableAudio && soundLoaded)
            {
                UnityEngine.Debug.Log("Playing dash sound via FMOD.");
                Channel channel;
                RuntimeManager.CoreSystem.playSound(rushSound, default(ChannelGroup), false, out channel);
            }

            // Setup Particle Effect
            if (enableVisuals && CharacterMainControl.Main != null)
            {
                if (dashParticles == null)
                {
                    var go = new GameObject("DashParticles");
                    // Use modelRoot to sync direction with character model
                    go.transform.SetParent(CharacterMainControl.Main.modelRoot, false);
                    go.transform.localPosition = Vector3.up * 1.0f; 
                    go.transform.localRotation = Quaternion.Euler(0, 180, 0); // Face backwards

                    var ps = go.AddComponent<ParticleSystem>();
                    
                    var main = ps.main;
                    main.duration = 1.0f;
                    main.loop = true;
                    main.startLifetime = 0.3f;
                    main.startSpeed = 40f; // High speed for stretch
                    main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.scalingMode = ParticleSystemScalingMode.Shape;
                    main.playOnAwake = false;
                    
                    // Random colors between Cyan and Yellow/Green
                    var grad = new ParticleSystem.MinMaxGradient(
                        new Color(0f, 1f, 1f), // Cyan
                        new Color(1f, 1f, 0f)  // Yellow
                    );
                    grad.mode = ParticleSystemGradientMode.TwoColors;
                    main.startColor = grad;

                    var emission = ps.emission;
                    emission.rateOverTime = particleEmissionRate;

                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 25f;
                    shape.radius = 0.5f;

                    var col = ps.colorOverLifetime;
                    col.enabled = true;
                    Gradient colorGradient = new Gradient();
                    colorGradient.SetKeys(
                        new GradientColorKey[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
                        new GradientAlphaKey[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
                    );
                    col.color = colorGradient;

                    var renderer = go.GetComponent<ParticleSystemRenderer>();
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.cameraVelocityScale = 0f;
                    renderer.velocityScale = 0.2f;
                    renderer.lengthScale = 5.0f;
                    renderer.material = new Material(Shader.Find("Sprites/Default"));
                    
                    dashParticles = ps;
                }
                
                // Update emission rate in case it changed
                var emissionModule = dashParticles.emission;
                emissionModule.rateOverTime = particleEmissionRate;

                dashParticles.Play();
            }

            // Hide character model manually
            System.Collections.Generic.List<Renderer> hiddenRenderers = new System.Collections.Generic.List<Renderer>();
            if (CharacterMainControl.Main != null && CharacterMainControl.Main.characterModel != null)
            {
                Renderer[] allRenderers = CharacterMainControl.Main.characterModel.GetComponentsInChildren<Renderer>();
                foreach (var r in allRenderers)
                {
                    // Don't hide our dash particles if they happen to be children
                    if (dashParticles != null && r.gameObject == dashParticles.gameObject) continue;
                    
                    if (r.enabled)
                    {
                        r.enabled = false;
                        hiddenRenderers.Add(r);
                    }
                }
            }

            isDashing = true;
            float duration = dashDistance / dashSpeed;
            float startTime = Time.time;

            CharacterController cc = null;
            if (CharacterMainControl.Main != null)
            {
                cc = CharacterMainControl.Main.GetComponent<CharacterController>();
            }

            while (Time.time < startTime + duration)
            {
                if (CharacterMainControl.Main == null) break;

                Vector3 moveDir = CharacterMainControl.Main.modelRoot.forward;
                Vector3 moveStep = moveDir * dashSpeed * Time.deltaTime;

                if (cc != null)
                {
                    cc.Move(moveStep);
                }
                else
                {
                    CharacterMainControl.Main.transform.position += moveStep;
                }
                
                yield return null;
            }

            isDashing = false;

            if (dashParticles != null)
            {
                dashParticles.Stop();
            }

            // Show character model
            foreach (var r in hiddenRenderers)
            {
                if (r != null) r.enabled = true;
            }
        }
    }
}
