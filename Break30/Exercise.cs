// One thing to do in a break. Light breaks only have a name.
class Exercise
{
    public string name { get; set; }
    public string amount { get; set; }
    public string how { get; set; }
}

// Exercises for the same part of the body. Breaks go through the groups in order.
class ExerciseGroup
{
    public string target { get; set; }
    public Exercise[] exercises { get; set; }
}
