using System;
using UnityEngine;

namespace FrostForge
{
    // Added only by -musicTest to the dedicated music source. The audio thread
    // measures decoded samples, then silences them before they reach the device.
    public class MusicOutputProbe : MonoBehaviour
    {
        public volatile float Peak;
        public volatile int Blocks;
        void OnAudioFilterRead(float[] data,int channels)
        {
            float peak=Peak;
            for(int i=0;i<data.Length;i++)peak=Math.Max(peak,Math.Abs(data[i]));
            Peak=peak;Blocks++;Array.Clear(data,0,data.Length);
        }
    }
}
