using System.Reflection;
using Innovayse.Hostpanel.Plugins.Flutterwave.Application;
using Innovayse.Hostpanel.Plugins.Flutterwave.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Flutterwave.Tests.Architecture;

/// <summary>
/// Pins the layer rules of the plugin: Domain depends on nothing of ours, Application depends on Domain and its own
/// ports, and only Infrastructure knows the outside world. The one exception is the entry point, which composes the
/// layers, and even it neither catches an Infrastructure exception nor handles a wire type. The check reads the
/// signatures, local variables and catch clauses of every member through reflection, private ones included.
/// </summary>
public sealed class LayerDependencyTests
{
    /// <summary>
    /// The root namespace of the plugin.
    /// </summary>
    private const string Root = "Innovayse.Hostpanel.Plugins.Flutterwave";

    /// <summary>
    /// The members the reflection walk looks at: everything declared on the type itself.
    /// </summary>
    private const BindingFlags AllMembers =
        BindingFlags.Public
        | BindingFlags.NonPublic
        | BindingFlags.Instance
        | BindingFlags.Static
        | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The plugin assembly.
    /// </summary>
    private static readonly Assembly PluginAssembly = typeof(FlutterwavePaymentGateway).Assembly;

    /// <summary>
    /// Domain rules and value types never reach the other layers.
    /// </summary>
    [Fact]
    public void Domain_WhenInspected_DoesNotReferenceApplicationOrInfrastructure()
    {
        var offences = Offences(TypesIn("Domain"), Root + ".Application", Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Domain stays free of HTTP, configuration and logging.
    /// </summary>
    [Fact]
    public void Domain_WhenInspected_DoesNotReferenceHttpConfigurationOrLogging()
    {
        var offences = Offences(
            TypesIn("Domain"),
            "System.Net.Http",
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.Logging");

        Assert.Empty(offences);
    }

    /// <summary>
    /// Application talks to the outside only through its ports; the entry point alone composes Infrastructure.
    /// </summary>
    [Fact]
    public void Application_DoesNotReferenceInfrastructure_ExceptTheEntryPoint()
    {
        var types = TypesIn("Application").Where(t => Outermost(t) != typeof(FlutterwavePaymentGateway));

        var offences = Offences(types, Root + ".Infrastructure");

        Assert.Empty(offences);
    }

    /// <summary>
    /// The entry point composes the client but never handles what the client raises or reads: no Infrastructure
    /// exception is caught or thrown by it and no wire type reaches it.
    /// </summary>
    [Fact]
    public void EntryPoint_WhenInspected_DoesNotHandleInfrastructureExceptionsOrWireTypes()
    {
        var types = TypesIn("Application").Where(t => Outermost(t) == typeof(FlutterwavePaymentGateway));

        var offences = Offences(types, Root + ".Infrastructure.Exceptions", Root + ".Infrastructure.Dtos");

        Assert.Empty(offences);
    }

    /// <summary>
    /// The walk really sees a catch clause, so the check above can fail: a type that catches an Infrastructure
    /// exception is reported.
    /// </summary>
    [Fact]
    public void Walk_WithACatchClause_SeesTheCaughtException()
    {
        var offences = Offences([typeof(CatchesAnInfrastructureException)], Root + ".Infrastructure.Exceptions");

        Assert.NotEmpty(offences);
    }

    /// <summary>
    /// Infrastructure implements the ports of Application and never reaches back to the entry point.
    /// </summary>
    [Fact]
    public void Infrastructure_WhenInspected_DoesNotReferenceTheEntryPoint()
    {
        var offences = Offences(TypesIn("Infrastructure"), typeof(FlutterwavePaymentGateway).FullName ?? Root);

        Assert.Empty(offences);
    }

    /// <summary>
    /// Every layer holds types, so the checks above cannot pass by looking at nothing.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void EveryLayer_WhenInspected_HoldsTypes(string layer)
    {
        Assert.NotEmpty(TypesIn(layer));
    }

    /// <summary>
    /// No type of the plugin sits outside the three layer folders (types the compiler embeds are not the plugin's).
    /// </summary>
    [Fact]
    public void EveryType_WhenInspected_LivesInALayer()
    {
        var stray = PluginAssembly.GetTypes()
            .Where(t => IsUnder(t.Namespace, Root))
            .Where(t => !IsInLayer(t, "Domain") && !IsInLayer(t, "Application") && !IsInLayer(t, "Infrastructure"))
            .Select(t => t.FullName)
            .ToList();

        Assert.Empty(stray);
    }

    /// <summary>
    /// Lists the types of one layer, nested and compiler generated ones included.
    /// </summary>
    /// <param name="layer">The layer folder.</param>
    /// <returns>The types.</returns>
    private static List<Type> TypesIn(string layer)
    {
        return PluginAssembly.GetTypes().Where(t => IsInLayer(t, layer)).ToList();
    }

    /// <summary>
    /// Tells whether a type belongs to a layer by its namespace.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="layer">The layer folder.</param>
    /// <returns><see langword="true"/> when the namespace is the layer's or below it.</returns>
    private static bool IsInLayer(Type type, string layer)
    {
        return IsUnder(type.Namespace, Root + "." + layer);
    }

    /// <summary>
    /// Tells whether a namespace is the prefix itself or lies below it.
    /// </summary>
    /// <param name="ns">The namespace, possibly <see langword="null"/>.</param>
    /// <param name="prefix">The prefix.</param>
    /// <returns><see langword="true"/> for the prefix itself or anything below it.</returns>
    private static bool IsUnder(string? ns, string prefix)
    {
        return ns is not null && (ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds the type a nested type was declared in, however deep.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The outermost declaring type, or the type itself.</returns>
    private static Type Outermost(Type type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    /// <summary>
    /// Finds every reference from the given types to a forbidden namespace or type.
    /// </summary>
    /// <param name="types">The types to inspect.</param>
    /// <param name="forbidden">The forbidden namespace or full type name prefixes.</param>
    /// <returns>One line per offence, naming the type and what it references.</returns>
    private static List<string> Offences(IEnumerable<Type> types, params string[] forbidden)
    {
        var offences = new List<string>();
        foreach (var type in types)
        {
            foreach (var referenced in ReferencedTypes(type))
            {
                var name = referenced.FullName ?? referenced.Namespace;
                if (name is not null && forbidden.Any(f => IsUnder(name, f)))
                {
                    offences.Add($"{type.FullName} references {name}");
                }
            }
        }

        return offences.Distinct().ToList();
    }

    /// <summary>
    /// Collects the types a type mentions: base type, interfaces, fields, properties, method and constructor
    /// signatures, locals and the types its catch clauses catch.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The mentioned types, generic arguments and element types unwrapped.</returns>
    private static IEnumerable<Type> ReferencedTypes(Type type)
    {
        var found = new List<Type>();
        if (type.BaseType is not null)
        {
            found.Add(type.BaseType);
        }

        found.AddRange(type.GetInterfaces());
        found.AddRange(type.GetFields(AllMembers).Select(f => f.FieldType));
        found.AddRange(type.GetProperties(AllMembers).Select(p => p.PropertyType));
        foreach (var method in type.GetMethods(AllMembers))
        {
            found.Add(method.ReturnType);
            found.AddRange(method.GetParameters().Select(p => p.ParameterType));
            found.AddRange(BodyTypesOf(method));
        }

        foreach (var constructor in type.GetConstructors(AllMembers))
        {
            found.AddRange(constructor.GetParameters().Select(p => p.ParameterType));
            found.AddRange(BodyTypesOf(constructor));
        }

        return found.SelectMany(Unwrap);
    }

    /// <summary>
    /// Reads the types of a member's local variables and of the exceptions its catch clauses catch.
    /// </summary>
    /// <param name="member">The method or constructor.</param>
    /// <returns>The types; empty for a member without a body.</returns>
    private static IEnumerable<Type> BodyTypesOf(MethodBase member)
    {
        var body = member.GetMethodBody();
        if (body is null)
        {
            return [];
        }

        var caught = body.ExceptionHandlingClauses
            .Where(clause => clause.Flags == ExceptionHandlingClauseOptions.Clause)
            .Select(clause => clause.CatchType)
            .OfType<Type>();
        return body.LocalVariables.Select(l => l.LocalType).Concat(caught);
    }

    /// <summary>
    /// Unwraps arrays, references and generic arguments down to the types they mention.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The type and everything it is built from.</returns>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;
        if (type.HasElementType && type.GetElementType() is { } element)
        {
            foreach (var inner in Unwrap(element))
            {
                yield return inner;
            }
        }

        if (type.IsConstructedGenericType)
        {
            foreach (var argument in type.GetGenericArguments().SelectMany(Unwrap))
            {
                yield return argument;
            }
        }
    }

    /// <summary>
    /// A type that catches an Infrastructure exception, planted to prove that the walk sees catch clauses.
    /// </summary>
    private sealed class CatchesAnInfrastructureException
    {
        /// <summary>
        /// Runs an action and swallows the exception of the API client.
        /// </summary>
        /// <param name="action">The action.</param>
        public void Run(Action action)
        {
            try
            {
                action();
            }
            catch (FlutterwaveApiException)
            {
                // Planted on purpose: the walk must report this clause.
            }
        }
    }
}
