namespace RSipe.Lib.AtHome;

/// <summary>The body of a step on an At home item: one pack more (<c>1</c>) or one less (<c>-1</c>). The app sends the step, not the new total.</summary>
public sealed record AtHomeStepRequest(int Delta);
