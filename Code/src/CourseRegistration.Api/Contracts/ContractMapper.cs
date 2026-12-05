using CourseRegistration.Service.Catalog;
using CourseRegistration.Service.Learners;
using CourseRegistration.Service.Registrations;

namespace CourseRegistration.Api.Contracts;

/// <summary>Maps Service-layer views to the HTTP contract (openapi.yaml), keeping the two free to evolve separately.</summary>
public static class ContractMapper
{
    /// <summary>Maps a course.</summary>
    public static CourseResponse ToResponse(this CourseView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new(view.Code, view.Title, view.PrerequisiteCourseCodes);
    }

    /// <summary>Maps seat counts.</summary>
    public static SeatCountsResponse ToResponse(this SeatCounts seats)
    {
        ArgumentNullException.ThrowIfNull(seats);
        return new(seats.Capacity, seats.EnrolledCount, seats.WaitlistCount, seats.SeatsAvailable);
    }

    /// <summary>Maps an offering.</summary>
    public static OfferingResponse ToResponse(this OfferingView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new(view.Id, view.CourseCode, view.CourseTitle, view.Term, view.PrerequisiteCourseCodes, view.Seats.ToResponse());
    }

    /// <summary>Maps a learner.</summary>
    public static LearnerResponse ToResponse(this LearnerView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new(view.Id, view.Email, view.DisplayName, view.CompletedCourseCodes);
    }

    /// <summary>Maps a registration.</summary>
    public static RegistrationResponse ToResponse(this RegistrationView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new(view.Id, view.OfferingId, view.LearnerId, view.Status, view.WaitlistPosition, view.CreatedAt, view.StatusChangedAt, view.StatusReason);
    }

    /// <summary>Maps a drop result.</summary>
    public static DropResultResponse ToResponse(this DropResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new(
            result.OfferingId,
            result.LearnerId,
            result.PreviousStatus,
            result.NewStatus,
            result.Promoted is { } promoted ? new PromotedLearnerResponse(promoted.LearnerId, promoted.RegistrationId) : null,
            result.Skipped.Select(s => new SkippedLearnerResponse(s.LearnerId, s.RegistrationId, s.Reason, s.MissingPrerequisites)).ToList(),
            result.Seats.ToResponse());
    }

    /// <summary>Maps a waitlist.</summary>
    public static WaitlistResponse ToResponse(this WaitlistView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return new(view.OfferingId, view.Entries.Select(e => new WaitlistEntryResponse(e.Position, e.LearnerId, e.RegistrationId, e.QueuedAt)).ToList());
    }
}
