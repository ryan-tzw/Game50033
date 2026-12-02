namespace Game50033
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// The lines of one cutscene. A Dialogue clip in the cutscene's Timeline names a line by its id, so the
    /// wording and speaker can be edited here without opening the Timeline.
    /// </summary>
    [CreateAssetMenu(menuName = "Game50033/Tuning/Cutscene Dialogue", fileName = "Dialogue")]
    public sealed class DialogueScript : ScriptableObject
    {
        [Serializable]
        public sealed class Line
        {
            [Tooltip("Referenced by the Timeline's Dialogue clips. Changing it breaks the link.")]
            public string id;
            public CutsceneSpeaker speaker;
            [Tooltip("Each line of text is its own page: press Enter in this box to start a new page.")]
            [TextArea(2, 6)] public string text;

            /// <summary>The text split into pages, one per non-empty line.</summary>
            public string[] Pages
            {
                get
                {
                    var pages = (text ?? string.Empty).Split('\n');
                    var result = new List<string>(pages.Length);
                    foreach (var page in pages)
                    {
                        var trimmed = page.Trim();
                        if (trimmed.Length > 0) result.Add(trimmed);
                    }
                    return result.Count > 0 ? result.ToArray() : new[] { string.Empty };
                }
            }
        }

        [SerializeField] private List<Line> lines = new();

        public bool TryGetLine(string id, out Line line)
        {
            foreach (var candidate in lines)
            {
                if (candidate != null && candidate.id == id)
                {
                    line = candidate;
                    return true;
                }
            }

            line = null;
            return false;
        }
    }
}
