using UnityEngine;

namespace AzureFront.Audio
{
    // Transparent below the knee. Preserve channel balance on coincident peaks.
    [RequireComponent(typeof(AudioListener))]
    public sealed class OutputGuard : MonoBehaviour
    {
        float gain = 1;
        void OnAudioFilterRead(float[] data,int channels)
        {
#if AF_AUDIO_TRIAL || AF_AUDIO_CAPTURE
            Flight.FlightCounters.Dsp();
#endif
            for (int i = 0; i < data.Length; i += channels)
            {
                float peak = 0;
                for (int j=0; j<channels; j++) peak = System.Math.Max(peak,System.Math.Abs(data[i+j]));
                gain += (1-gain)*.0004f;
                if (peak > .8f)
                {
                    float excess = peak-.8f;
                    gain = System.Math.Min(gain,(.8f+.18f*excess/(.18f+excess))/peak);
                }
                for (int j=0; j<channels; j++) data[i+j] *= gain;
            }
        }
    }
}
