namespace PoC.Engine;

/// The line under a challenge's title: a mood, never a hint (user 2026-12-25). No card, move, order or count in them.
public static partial class Puzzles
{
    public static string Line(Puzzle z) => Lines[Array.IndexOf(All, z)];

    static readonly string[] Lines =
    {
        // the first eleven
        "Mercy comes in strange shapes.", "Some things are better thrown than kept.", "The room is quiet. Too quiet.", "Everything worth having costs something.",
        "Today the world stands on its head.", "Nobody wins alone.", "Someone has to go first. Nobody volunteers.", "Never return what you can still use.",
        "A small fire is still a fire.", "Falling once is no reason to stay down.", "Hold on until morning.",
        // Mai
        "Once was a warning.", "Watch the hands, not the smile.", "One line, no pushing.", "Clean work leaves no witnesses.", "Big, simple, and in a bad mood.",
        "Raise them high and hope.", "It did nothing wrong. Probably.", "They followed you here. That was their mistake.", "It works better if you don't ask whose it is.",
        "Think later. There is no later.", "Take cover.", "The wall is only half the problem.",
        // Bakura
        "It is getting crowded in here.", "It started over nothing.", "Small, cold, and carrying something.", "Someone very large is at the door.", "You did promise to give it back.",
        "Hard on the outside.", "Two old names, one grudge.", "The same promise, made to two people.", "Flowers for someone you don't like.", "Not everything was lost that night.",
        "Gears turn whether you believe or not.", "Death, but shorter.",
        // Marik
        "Something under the sand is hungry.", "The face was never theirs.", "Where there is smoke, someone is lying.", "Patience is also a weapon.", "It has been here before.",
        "You can't carry everyone.", "Three wishes, none of them yours.", "He doesn't get many visitors.", "Nobody noticed. Good.", "Who were you a moment ago?",
        "Beautiful things take their time.", "Fair trade, more or less.",
        // Kaiba
        "This was not finished last time.", "Even masters owe somebody.", "It sounds like plenty. It isn't.", "Somebody should complain about the noise.", "Peace, with extra bolts.",
        "Every shot is paid for by someone.", "Click. Click. Nothing.", "A terrible price for a good friend.", "Roots go deeper than you think.", "All together now.",
        "The sky can't make up its mind.", "Round and round, until it isn't.",
        // Yugi
        "You already missed it.", "Warm hearts, bad ideas.", "It was a good plan. Was.", "Loyal to whoever is paying.", "Look again, from the other side.", "You will regret this. So will they.",
        "One of them is bigger. Guess who's worried.", "Far to go, on short legs.", "The water is only at your ankles.", "Take a number.", "Those who wait get more than they asked for.",
        "All debts end here.",
    };
}
