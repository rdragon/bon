using System.Runtime.CompilerServices;

namespace Bon.Serializer.Schemas;

/// <summary>
/// Checks that no member with a <see cref="BonMemberAttribute"/> is hidden from the source generator.
/// The compiler hides the inaccessible members of other projects, so the source generator cannot report these members itself.
/// Without this check their values would be lost silently.
/// </summary>
/// <remarks>
/// An accessible member that was added to another project after the code was generated is not reported, so its value is lost until the
/// project of the context is rebuilt. This is accepted because generated code, like all compiled code, has to be rebuilt after such a change.
/// </remarks>
/// <param name="contextAssembly">
/// The assembly that contains the generated code. The source generator sees all the members that are declared in this assembly.
/// </param>
internal sealed class MemberAccessChecker(Assembly contextAssembly)
{
    private const BindingFlags AllDeclaredMembers =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private readonly string? _contextAssemblyName = contextAssembly.GetName().Name;

    /// <summary>
    /// Contains for each assembly whether it uses Bon. Finding this out is slow, and most types have the same few assemblies.
    /// </summary>
    private readonly Dictionary<Assembly, bool> _usesBon = [];

    /// <summary>
    /// Throws if the type has or inherits a member with a <see cref="BonMemberAttribute"/> that is hidden from the source generator.
    /// </summary>
    public void ForbidHiddenMembers(Type type)
    {
        for (var declaringType = type; declaringType is not null; declaringType = declaringType.BaseType)
        {
            // Reading the attributes of a member fails if the assembly of one of them is missing. So classes that have nothing to do with
            // Bon are skipped.
            if (declaringType.Assembly == contextAssembly || !UsesBon(declaringType.Assembly))
            {
                continue;
            }

            // GetMembers is not used, because it also loads the nested types, which fails if the assembly of a base class is missing.
            IEnumerable<MemberInfo> members =
                [.. declaringType.GetFields(AllDeclaredMembers), .. declaringType.GetProperties(AllDeclaredMembers)];

            foreach (var member in members)
            {
                // If a property and its override are declared in two other projects, and only one of them is hidden, then the hidden one is
                // reported although the source generator can use the other one. This is accepted because it is rare, because no values are
                // lost, and because giving access to the hidden one solves it.
                //
                // IsDefined throws if the assembly of any attribute on the hidden member is missing, even if that attribute has nothing to
                // do with Bon. This is accepted because it is rare, no values are lost, and the exception names the missing assembly.
                if (IsHidden(member) && member.IsDefined(typeof(BonMemberAttribute), inherit: false))
                {
                    throw new InvalidOperationException(
                        $"Cannot serialize '{type}' because the source generator has no access to the member '{member.Name}' of " +
                        $"'{declaringType}', which has a [BonMember] attribute. Make this member public, or make it internal and use " +
                        $"[InternalsVisibleTo] to give '{_contextAssemblyName}' access.");
                }
            }
        }
    }

    private bool UsesBon(Assembly assembly)
    {
        if (_usesBon.TryGetValue(assembly, out var usesBon))
        {
            return usesBon;
        }

        // GetReferencedAssemblies always throws under NativeAOT, so no serializer with a class or struct can be created there.
        // This is accepted because Bon does not support NativeAOT: it creates generic methods at run time.
        var bonName = typeof(BonMemberAttribute).Assembly.GetName().Name;

        return _usesBon[assembly] = assembly.GetReferencedAssemblies().Any(reference => reference.Name == bonName);
    }

    /// <summary>
    /// Whether the compiler hides the member from the source generator.
    /// </summary>
    private bool IsHidden(MemberInfo member) => member switch
    {
        FieldInfo field => field.IsPrivate || field.IsFamilyAndAssembly || (field.IsAssembly && !GivesAccess(field.Module.Assembly)),

        // An override of a public property that only repeats an internal setter looks like an internal property, so it is reported if it
        // also repeats the BonMember attribute. This is accepted because it is rare, and because repeating the getter solves it.
        PropertyInfo property => property.GetAccessors(nonPublic: true).All(accessor =>
            accessor.IsPrivate || accessor.IsFamilyAndAssembly || (accessor.IsAssembly && !GivesAccess(accessor.Module.Assembly))),

        _ => false,
    };

    /// <summary>
    /// Whether the assembly gives the generated code access to its internal members.
    /// </summary>
    private bool GivesAccess(Assembly assembly)
    {
        // This throws if the assembly of any attribute on the provided assembly is missing, even if that attribute has nothing to do with
        // Bon. This is accepted because it is rare, no values are lost, and the exception names the missing assembly.
        return assembly.GetCustomAttributes<InternalsVisibleToAttribute>().Any(attribute =>
            string.Equals(new AssemblyName(attribute.AssemblyName).Name, _contextAssemblyName, StringComparison.OrdinalIgnoreCase));
    }
}
