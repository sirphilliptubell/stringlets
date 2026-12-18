#if !NET9_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>Polyfill: the C# 13+ compiler honors this attribute by name, so consumers of every target get the same overload resolution.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute : Attribute
{
    public OverloadResolutionPriorityAttribute(int priority) => Priority = priority;

    public int Priority { get; }
}
#endif
