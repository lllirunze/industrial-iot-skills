namespace Edge.Machines.Interface;

/// <summary>Provides a read-only description of the offline assembly result.</summary>
public interface IMachine
{
    /// <summary>Returns the device ID, machine type name, and protocol for verifying the assembly result.</summary>
    /// <returns>A description containing the device ID, machine type, and protocol.</returns>
    string Describe();
}
