namespace FocusBatyr;

/// <summary>Identifies a floor within its parent scope.</summary>
public interface IFloor
{
    /// <summary>Gets the floor's key.</summary>
    string Key { get; }
}

/// <summary>Declares the floor type immediately above this floor.</summary>
/// <typeparam name="TParent">The parent floor type.</typeparam>
public interface IFloor<TParent> : IFloor
    where TParent : IFloor;
