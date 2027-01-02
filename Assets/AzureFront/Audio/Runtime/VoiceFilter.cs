using System;
using UnityEngine;

namespace AzureFront.Audio
{
    // One writer per side. Audio-thread history is cleared on lease changes.
    public sealed class VoiceFilter : MonoBehaviour
    {
        public volatile float wet, cutoff, target;
        public volatile int generation;
        public volatile bool swap;
        public int rate;
        public float attack;
        public double onset;
        int previous;
        float gain;
        readonly float[] x = new float[8], y = new float[8];

        void OnAudioFilterRead(float[] data, int channels)
        {
            int id = generation;
            if (id == 0 || channels > x.Length || rate <= 0) return;
            if (previous != id)
            {
                previous = id;
                Array.Clear(x,0,x.Length);
                Array.Clear(y,0,y.Length);
                gain = attack > 0 ? 0 : 1;
            }
            float blend = wet, end = target;
            float k = (float)Math.Tan(Math.PI * Math.Min(.47,cutoff / rate));
            float norm = 1 / (1 + 1.41421356f*k + k*k);
            float a = k*k*norm, b = 2*(k*k-1)*norm, c = (1-1.41421356f*k+k*k)*norm;
            float step = 1f / (rate * (end < gain ? .018f : Math.Max(.001f,attack)));
            int first = Math.Max(0,(int)((onset - AudioSettings.dspTime)*rate));
            for (int i = first*channels; i < data.Length; i += channels)
            {
                if (gain < end) gain = Math.Min(end,gain+step);
                else if (gain > end) gain = Math.Max(end,gain-step);
                if (swap && channels == 2) (data[i],data[i+1]) = (data[i+1],data[i]);
                for (int j = 0; j < channels; j++)
                {
                    float v = data[i+j];
                    float filtered = v*a + x[j];
                    x[j] = v*(2*a) - b*filtered + y[j];
                    y[j] = v*a - c*filtered;
                    data[i+j] = gain * (v + blend*(filtered-v));
                }
            }
        }
    }
}
