/// <summary>
/// Implement this on enemies that can be briefly interrupted by attacks.
/// </summary>
public interface IStaggerable
{
    /// <summary>
    /// Apply a stagger for the given duration in seconds.
    /// </summary>
    void ApplyStagger(float durationSeconds);
}