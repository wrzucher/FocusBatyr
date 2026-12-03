namespace FocusBatyr;

/// <summary>Marks a root floor when the type declares no parent.</summary>
public interface IFloor;

/// <summary>Marks a floor nested directly under <typeparamref name="TParent"/>.</summary>
public interface IFloor<TParent> : IFloor where TParent : IFloor;
