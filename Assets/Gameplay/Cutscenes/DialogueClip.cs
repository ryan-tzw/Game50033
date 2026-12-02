namespace Game50033
{
    using UnityEngine;
    using UnityEngine.Playables;
    using UnityEngine.Timeline;

    /// <summary>
    /// One line of dialogue on a cutscene Timeline. The line appears when the clip starts; the cutscene holds
    /// at the clip's end until a player advances. The clip's length is acting time while the line is shown.
    /// </summary>
    [System.Serializable]
    public sealed class DialogueClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("Id of the line in the cutscene's Dialogue Script.")]
        public string lineId;

        public ClipCaps clipCaps => ClipCaps.None;

        // the cutscene player reads these clips directly; the playable itself does nothing.
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
