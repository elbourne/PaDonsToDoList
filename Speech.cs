using System.Runtime.InteropServices;

namespace PaDonsToDoList;

// A null Id means the default desktop SAPI voice at application startup.
internal sealed record SapiVoiceOption(string? Id, string Name);

internal sealed class Speech : IDisposable
{
    private object? voice;
    private object? defaultToken;
    private string? voiceId;
    private int rate = 4;
    private int volume = 100;

    public void Configure(string? id, int newRate, int newVolume)
    {
        voiceId = string.IsNullOrWhiteSpace(id) ? null : id;
        rate = Math.Clamp(newRate, -10, 10);
        volume = Math.Clamp(newVolume, 0, 100);
        if (voice is not null)
        {
            Stop();
            Apply();
        }
    }

    private void EnsureVoice()
    {
        if (voice is not null) return;
        object created = Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice")
            ?? throw new InvalidOperationException("Windows SAPI is not installed."))
            ?? throw new InvalidOperationException("Could not start Windows speech.");
        try
        {
            defaultToken = ((dynamic)created).Voice;
            voice = created;
            Apply();
        }
        catch
        {
            voice = null;
            defaultToken = null;
            if (Marshal.IsComObject(created)) Marshal.FinalReleaseComObject(created);
            throw;
        }
    }

    private void Apply()
    {
        if (voice is null) return;
        dynamic v = voice;
        // Match by stable SAPI token ID rather than a possibly duplicated display name.
        // Fall back to the Windows default if a previously selected token is no longer available.
        object? chosen = defaultToken;
        if (voiceId is not null)
        {
            dynamic tokens = v.GetVoices("", "");
            int count = (int)tokens.Count;
            for (int i = 0; i < count; i++)
            {
                dynamic token = tokens.Item(i);
                if (string.Equals((string)token.Id, voiceId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = (object)token;
                    break;
                }
            }
        }
        if (chosen is not null) v.Voice = (dynamic)chosen;
        // Some voices reset settings when selected, so set rate and volume afterward.
        v.Rate = rate;
        v.Volume = volume;
    }

    public IReadOnlyList<SapiVoiceOption> GetVoices()
    {
        EnsureVoice();
        var result = new List<SapiVoiceOption>();
        string defaultName = defaultToken is null ? "Windows default" :
            "Windows default (" + (string)((dynamic)defaultToken).GetDescription(0) + ")";
        result.Add(new SapiVoiceOption(null, defaultName));
        dynamic tokens = ((dynamic)voice!).GetVoices("", "");
        int count = (int)tokens.Count;
        for (int i = 0; i < count; i++)
        {
            dynamic token = tokens.Item(i);
            result.Add(new SapiVoiceOption((string)token.Id, (string)token.GetDescription(0)));
        }
        return result;
    }

    public void Read(string text, bool interrupt = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        EnsureVoice();
        // Async + optional purge. SPF_IS_NOT_XML keeps user-entered text literal.
        ((dynamic)voice!).Speak(text, interrupt ? 19 : 17);
    }

    public void Stop()
    {
        if (voice is not null) ((dynamic)voice).Speak("", 3);
    }

    public void Dispose()
    {
        if (voice is null) return;
        try { Stop(); } catch { }
        finally
        {
            if (Marshal.IsComObject(voice)) Marshal.FinalReleaseComObject(voice);
            voice = null;
            defaultToken = null;
        }
    }
}
