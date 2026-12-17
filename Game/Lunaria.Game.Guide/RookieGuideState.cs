namespace Lunaria.Game.Guide;

public sealed record RookieGuideState(uint GuideId, uint StepId, bool IsStepStart, bool IsComplete, bool HasStarted);
public sealed record RookieGuideEvents(uint GuideId, IReadOnlyList<uint> Completed);
public sealed record RookieGuideSave(IReadOnlyList<RookieGuideState> Guides, IReadOnlyList<RookieGuideEvents> Events);
