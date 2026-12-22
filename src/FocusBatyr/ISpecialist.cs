namespace FocusBatyr;

/// <summary>The code, model, or person who makes decisions at a desk.</summary>
/// <remarks>The application or FlowBatyr invokes this contract. FocusBatyr never invokes it.</remarks>
public interface ISpecialist
{
    /// <summary>Uses the supplied desk to record any number of decisions.</summary>
    /// <param name="desk">The specialist's desk, including its cancellation token.</param>
    /// <returns>A task that completes when the specialist has finished.</returns>
    Task DecideAsync(Desk desk);
}
