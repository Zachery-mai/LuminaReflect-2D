// Module 3: 光束渲染与场景美术 (翟子璇)
using Lumina.GameplayLogic;
using UnityEngine;

namespace Lumina.RenderingVFX
{
    public enum LabSound { RotationTick, SwitchOn, Charged, Victory }

    /// <summary>合成短音、谐音和分解和弦，根据游戏状态的边沿播放一次。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LaserSimulationManager))]
    public sealed class ProceduralAudioManager : MonoBehaviour
    {
        [SerializeField,Range(0,1)] private float volume=.65f;
        [SerializeField] private bool muted;
        private readonly AudioClip[] clips=new AudioClip[4];
        private AudioSource source;
        private LaserSimulationManager simulation;
        public float Volume { get => volume; set { volume=Mathf.Clamp01(value); ApplySettings(); } }
        public bool Muted { get => muted; set { muted=value; ApplySettings(); } }

        private void OnEnable()
        {
            if (!source)
            {
                source=VisualGeometry.Child(transform,"Lab audio").gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.spatialBlend=0;
            }
            ApplySettings();
            simulation=GetComponent<LaserSimulationManager>();
            simulation.History.CommandApplied+=Command;
            simulation.OnLevelCleared+=Victory;
            simulation.PartRegistrationChanged+=Bind;
            foreach (var part in simulation.Parts) Bind(part,true);
        }
        private void OnDisable()
        {
            simulation.History.CommandApplied-=Command;
            simulation.OnLevelCleared-=Victory;
            simulation.PartRegistrationChanged-=Bind;
            foreach (var part in simulation.Parts) Bind(part,false);
            if (source) source.Stop();
        }
        private void OnDestroy()
        {
            foreach (var clip in clips) if (clip) Destroy(clip);
            if (source) Destroy(source.gameObject);
        }
        private void OnValidate() => ApplySettings();
        private void ApplySettings() { if (source) { source.volume=volume; source.mute=muted; } }
        private void Command(OpticTransformCommand command)
        { if (Mathf.Abs(Mathf.DeltaAngle(command.Before.AngleDeg,command.After.AngleDeg))>.0001f) Play(LabSound.RotationTick); }
        private void Victory(LevelClearStats stats) => Play(LabSound.Victory);
        private void Switch(bool active) { if (active) Play(LabSound.SwitchOn); }
        private void Charge(bool full) { if (full) Play(LabSound.Charged); }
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
        }
        public void Play(LabSound sound)
        { if (isActiveAndEnabled && !muted && volume>0) source.PlayOneShot(GetClip(sound)); }

        public AudioClip GetClip(LabSound sound)
        {
            int index=(int)sound;
            if (clips[index]) return clips[index];
            const int rate=24000;
            float duration=sound==LabSound.RotationTick ? .055f : sound==LabSound.SwitchOn ? .19f :
                sound==LabSound.Charged ? .52f : .94f;
            var samples=new float[Mathf.CeilToInt(duration*rate)];
            for (int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float signal;
                switch (sound)
                {
                    case LabSound.RotationTick: signal=Note(t,1550,.012f)+.35f*Note(t,2870,.008f); break;
                    case LabSound.SwitchOn: signal=Note(t,622,.06f)+Note(t-.055f,932,.055f); break;
                    case LabSound.Charged: signal=Note(t,523.25f,.22f)+Note(t-.045f,659.25f,.19f)+Note(t-.09f,784,.20f); break;
                    default: signal=Note(t,523.25f,.32f)+Note(t-.11f,659.25f,.31f)+Note(t-.22f,784,.34f)+Note(t-.34f,1046.5f,.31f); break;
                }
                samples[i]=signal*.28f*Mathf.Clamp01((duration-t)/.035f);
            }
            var clip=AudioClip.Create(sound.ToString(),samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clips[index]=clip;
        }
        private static float Note(float t,float frequency,float decay)
        {
            if (t<=0) return 0;
            float phase=2*Mathf.PI*frequency*t;
            return Mathf.Clamp01(t/.004f)*Mathf.Exp(-t/decay)*(Mathf.Sin(phase)+.14f*Mathf.Sin(2*phase));
        }
    }
}
