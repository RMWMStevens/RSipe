namespace RSipe.Client.Services;

/// <summary>An API call got no answer: no connection, or the connection broke.</summary>
public sealed class NoAnswerException(Exception inner) : Exception("The API gave no answer.", inner);
