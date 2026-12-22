// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    public enum LabSound { RotationTick, SwitchOn, Charged, Victory, HazardAlert }

    /// <summary>合成短音、谐音和分解和弦，根据游戏状态的边沿播放一次。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LaserSimulationManager))]
    public sealed class ProceduralAudioManager : MonoBehaviour
    {
        [SerializeField,Range(0,1)] private float volume=.65f;
        [SerializeField] private bool muted;
        [SerializeField] private bool bgmEnabled=true;
        private readonly AudioClip[] clips=new AudioClip[5];
        private readonly AudioClip[] harmonicClips=new AudioClip[8];
        private AudioClip ambientClip;
        private AudioSource source, ambientSource;
        private LaserSimulationManager simulation;
        private int lastReflectionCount;
        private float nextHarmonicTime;
        public float Volume { get => volume; set { volume=Mathf.Clamp01(value); ApplySettings(); } }
        public bool Muted { get => muted; set { muted=value; ApplySettings(); } }
        public bool BgmEnabled { get => bgmEnabled; set { bgmEnabled=value; ApplySettings(); } }

        private void OnEnable()
        {
            if (!source)
            {
                source=VisualGeometry.Child(transform,"Lab audio").gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.spatialBlend=0;
            }
            if (!ambientSource)
            {
                ambientSource=VisualGeometry.Child(transform,"Ambient pad").gameObject.AddComponent<AudioSource>();
                ambientSource.playOnAwake=false;
                ambientSource.loop=true;
                ambientSource.spatialBlend=0;
                ambientSource.clip=GetAmbientClip();
            }
            ApplySettings();
            if (!ambientSource.isPlaying) ambientSource.Play();
            simulation=GetComponent<LaserSimulationManager>();
            simulation.History.CommandApplied+=Command;
            simulation.OnLevelCleared+=Victory;
            simulation.OnRayTraceUpdated+=OnRayUpdated;
            simulation.LevelRestored+=ResetHarmonics;
            simulation.PartRegistrationChanged+=Bind;
            foreach (var part in simulation.Parts) Bind(part,true);
        }
        private void OnDisable()
        {
            simulation.History.CommandApplied-=Command;
            simulation.OnLevelCleared-=Victory;
            simulation.OnRayTraceUpdated-=OnRayUpdated;
            simulation.LevelRestored-=ResetHarmonics;
            simulation.PartRegistrationChanged-=Bind;
            foreach (var part in simulation.Parts) Bind(part,false);
            if (source) source.Stop();
            if (ambientSource) ambientSource.Stop();
        }
        private void OnDestroy()
        {
            foreach (var clip in clips) if (clip) Destroy(clip);
            foreach (var clip in harmonicClips) if (clip) Destroy(clip);
            if (ambientClip) Destroy(ambientClip);
            if (source) Destroy(source.gameObject);
            if (ambientSource) Destroy(ambientSource.gameObject);
        }
        private void ResetHarmonics() => lastReflectionCount=0;
        private void OnRayUpdated(Lumina.OpticsCore.RayTraceResult result)
        {
            if (result==null || simulation.Challenge!=null && (simulation.Challenge.Hidden || simulation.Challenge.InFlight))
            {
                lastReflectionCount=0;
                return;
            }
            int reflections=result.Stats.ReflectionCount;
            if (reflections>lastReflectionCount && Time.unscaledTime>=nextHarmonicTime && isActiveAndEnabled && !muted && volume>0)
            {
                nextHarmonicTime=Time.unscaledTime+.09f;
                int noteIdx=Mathf.Clamp(reflections-1,0,harmonicClips.Length-1);
                source.PlayOneShot(GetHarmonicClip(noteIdx),.48f);
            }
            lastReflectionCount=reflections;
        }
        /// <summary>回放以波头抵达时刻触发泛音，短时间内的多路重合只发一声。</summary>
        internal void PlayContact(int bounce,bool target)
        {
            if (!isActiveAndEnabled || muted || volume<=0f || Time.unscaledTime<nextHarmonicTime) return;
            nextHarmonicTime=Time.unscaledTime+.075f;
            source.PlayOneShot(GetHarmonicClip(target ? 7 : Mathf.Clamp(bounce,0,6)),target ? .57f : .4f);
        }
        private AudioClip GetHarmonicClip(int idx)
        {
            if (harmonicClips[idx]) return harmonicClips[idx];
            // 星穹五声音阶频率（C5, D5, E5, G5, A5, B5, D6, E6）
            float[] scale={ 523.25f, 587.33f, 659.25f, 783.99f, 880f, 987.77f, 1174.66f, 1318.51f };
            const int rate=24000;
            const float dur=.24f;
            var samples=new float[Mathf.CeilToInt(dur*rate)];
            float f=scale[idx];
            for (int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                samples[i]=(Note(t,f,.095f)+.25f*Note(t,f*2f,.045f))*.26f*Mathf.Clamp01((dur-t)/.025f);
            }
            var c=AudioClip.Create("Harmonic_"+idx,samples.Length,1,rate,false);
            c.SetData(samples,0);
            return harmonicClips[idx]=c;
        }
        private void OnValidate() => ApplySettings();
        private void ApplySettings()
        {
            if (source) { source.volume=volume; source.mute=muted; }
            if (ambientSource) { ambientSource.volume=volume*.34f; ambientSource.mute=muted || !bgmEnabled; }
        }
        private void Command(OpticTransformCommand command)
        { if (Mathf.Abs(Mathf.DeltaAngle(command.Before.AngleDeg,command.After.AngleDeg))>.0001f) Play(LabSound.RotationTick); }
        private void Victory(LevelClearStats stats) => Play(LabSound.Victory);
        private void Switch(bool active) { if (active) Play(LabSound.SwitchOn); }
        private void Charge(bool full) { if (full) Play(LabSound.Charged); }
        private void Hazard(bool triggered) { if (triggered) Play(LabSound.HazardAlert); }
        private void Bind(LevelPart part,bool add)
        {
            if (part is OpticalSwitch sw)
            {
                if (add) sw.ActiveChanged+=Switch; else sw.ActiveChanged-=Switch;
            }
            if (part is TargetReceiver receiver)
            {
                if (add) receiver.ChargeStateChanged+=Charge; else receiver.ChargeStateChanged-=Charge;
            }
            if (part is HazardNode hazard)
            {
                if (add) hazard.TriggerStateChanged+=Hazard; else hazard.TriggerStateChanged-=Hazard;
            }
        }
        public void Play(LabSound sound)
        { if (isActiveAndEnabled && !muted && volume>0) source.PlayOneShot(GetClip(sound)); }

        public AudioClip GetClip(LabSound sound)
        {
            int index=(int)sound;
            if (clips[index]) return clips[index];
            const int rate=24000;
            float duration=sound==LabSound.RotationTick ? .055f : sound==LabSound.SwitchOn ? .19f :
                sound==LabSound.HazardAlert ? .24f : sound==LabSound.Charged ? .52f : .94f;
            var samples=new float[Mathf.CeilToInt(duration*rate)];
            for (int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float signal;
                switch (sound)
                {
                    case LabSound.RotationTick: signal=Note(t,1550,.012f)+.35f*Note(t,2870,.008f); break;
                    case LabSound.SwitchOn: signal=Note(t,622,.06f)+Note(t-.055f,932,.055f); break;
                    case LabSound.HazardAlert: signal=Note(t,245,.075f)+.65f*Note(t-.085f,195,.09f); break;
                    case LabSound.Charged: signal=Note(t,523.25f,.22f)+Note(t-.045f,659.25f,.19f)+Note(t-.09f,784,.20f); break;
                    default: signal=Note(t,523.25f,.32f)+Note(t-.11f,659.25f,.31f)+Note(t-.22f,784,.34f)+Note(t-.34f,1046.5f,.31f); break;
                }
                samples[i]=signal*.28f*Mathf.Clamp01((duration-t)/.035f);
            }
            var clip=AudioClip.Create(sound.ToString(),samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clips[index]=clip;
        }
        private AudioClip GetAmbientClip()
        {
            if (ambientClip) return ambientClip;
            const int rate = 22050;
            const float duration = 16f;
            int total = Mathf.CeilToInt(duration * rate);
            var dry = new float[total];

            // 4 小节空灵星穹水晶钢琴/音乐盒分解和弦（Fmaj7 → Em7 → Dm9 → Cmaj9），彻底告别低频嗡鸣！
            float[] melody = {
                // Bar 1: Fmaj7
                349.23f, 440.00f, 523.25f, 659.25f, 783.99f, 659.25f,
                // Bar 2: Em7
                329.63f, 392.00f, 493.88f, 587.33f, 783.99f, 587.33f,
                // Bar 3: Dm9
                293.66f, 349.23f, 440.00f, 659.25f, 523.25f, 440.00f,
                // Bar 4: Cmaj9
                261.63f, 392.00f, 493.88f, 587.33f, 659.25f, 392.00f
            };
            float noteInterval = duration / melody.Length;
            int noteLen = Mathf.CeilToInt(2.6f * rate);

            for (int n = 0; n < melody.Length; n++)
            {
                int startSample = Mathf.RoundToInt(n * noteInterval * rate);
                float freq = melody[n];
                // 每小节首音略强，其余音轻柔起伏，营造真实弹奏呼吸感
                float vel = (n % 6 == 0) ? 0.30f : (n % 6 == 4) ? 0.25f : 0.20f;
                for (int k = 0; k < noteLen; k++)
                {
                    float t = (float)k / rate;
                    float attack = Mathf.Clamp01(t / 0.018f);
                    float env = attack * Mathf.Exp(-t * 1.65f);
                    float shimmerEnv = attack * Mathf.Exp(-t * 4.2f);
                    float w = 2f * Mathf.PI * freq * t;
                    float sample = (Mathf.Sin(w) + 0.19f * Mathf.Sin(2f * w) * shimmerEnv + 0.05f * Mathf.Sin(3f * w) * shimmerEnv) * env * vel;
                    int idx = (startSample + k) % total;
                    dry[idx] += sample;
                }
            }

            // 循环多抽头空灵混响尾音（Circular Reverb），首尾衔接 100% 无缝
            var wet = new float[total];
            int d1 = Mathf.RoundToInt(0.34f * rate);
            int d2 = Mathf.RoundToInt(0.69f * rate);
            int d3 = Mathf.RoundToInt(1.12f * rate);
            for (int i = 0; i < total; i++)
            {
                float s = dry[i]
                    + 0.26f * dry[(i - d1 + total) % total]
                    + 0.15f * dry[(i - d2 + total) % total]
                    + 0.08f * dry[(i - d3 + total) % total];
                wet[i] = Mathf.Clamp(s * 0.72f, -0.85f, 0.85f);
            }

            ambientClip = AudioClip.Create("AstralCelestaBGM", total, 1, rate, false);
            ambientClip.SetData(wet, 0);
            return ambientClip;
        }
        private static float Note(float t,float frequency,float decay)
        {
            if (t<=0) return 0;
            float phase=2*Mathf.PI*frequency*t;
            return Mathf.Clamp01(t/.004f)*Mathf.Exp(-t/decay)*(Mathf.Sin(phase)+.14f*Mathf.Sin(2*phase));
        }
    }
}
