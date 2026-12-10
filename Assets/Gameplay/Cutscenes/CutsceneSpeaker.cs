namespace Game50033
{
    /// <summary>Who can speak or act in a cutscene. Siblings take their name and colour from their character.</summary>
    public enum CutsceneSpeaker
    {
        Guitar,
        Cymbals,
        Flute,
        Trombone,
        Mom,
        Dad, 
        TrainingDummy,
        // the ending's cast is whoever beat the last boss: each slot is a joined player, in join order,
        // wrapping around when fewer are present (see CutscenePlayer.SetSpeakerAlias).
        Sibling1,
        Sibling2,
        Sibling3,
        Sibling4,
        // every sibling on stage says the line together (all of them hop).
        AllSiblings
    }
}
