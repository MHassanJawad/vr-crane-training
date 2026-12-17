using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace PortCrane
{
    /// <summary>One-shot sounds, spoken guidance and controller haptics. Feedback only; it decides nothing.</summary>
    public class AudioFeedback : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource source, voice;

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            voice = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = voice.playOnAwake = false;
            source.ignoreListenerPause = true; // menu clicks stay audible while paused
        }

        public AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out var c)) clips[name] = c = Resources.Load<AudioClip>("Audio/" + name);
            return c;
        }

        public void Play(string name)
        {
            var c = Clip(name);
            if (c != null) source.PlayOneShot(c);
            if (name == "lock") Pulse(0.6f, 0.12f);
            if (name == "alarm") Pulse(1f, 0.4f);
        }

        public void PlayAt(string name, Vector3 position, float volume)
        {
            var c = Clip(name);
            if (c != null) AudioSource.PlayClipAtPoint(c, position, volume);
            Pulse(volume, 0.1f);
        }

        public void Speak(string name)
        {
            voice.Stop();
            if (!GameBootstrap.Settings.voice) return;
            voice.clip = Clip("Voice/" + name);
            if (voice.clip != null) voice.Play();
        }

        public static void Pulse(float amplitude, float seconds)
        {
            if (!GameBootstrap.IsXR) return;
            InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).SendHapticImpulse(0, amplitude, seconds);
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand).SendHapticImpulse(0, amplitude, seconds);
        }
    }
}
