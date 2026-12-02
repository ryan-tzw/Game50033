namespace Game50033
{
    using UnityEngine.Timeline;

    /// <summary>Timeline track holding a cutscene's dialogue lines in order. Needs no binding.</summary>
    [TrackColor(1f, 0.76f, 0.33f)]
    [TrackClipType(typeof(DialogueClip))]
    public sealed class DialogueTrack : TrackAsset
    {
    }
}
