namespace Unifesspa.UniPlus.TrocaDeServico.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Domain.Dependencies;
using ArchUnitNET.Loader;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

public sealed class TrocaDeServicoNosTestesDeIntegracaoTests
{
    private static readonly string[] AssembliesDeTeste =
    [
        "Unifesspa.UniPlus.Autorizacao.IntegrationTests",
        "Unifesspa.UniPlus.Configuracao.IntegrationTests",
        "Unifesspa.UniPlus.Discentes.IntegrationTests",
        "Unifesspa.UniPlus.Host.IntegrationTests",
        "Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests",
        "Unifesspa.UniPlus.Ingresso.IntegrationTests",
        "Unifesspa.UniPlus.OrganizacaoInstitucional.IntegrationTests",
        "Unifesspa.UniPlus.Portal.IntegrationTests",
        "Unifesspa.UniPlus.Publicacoes.IntegrationTests",
        "Unifesspa.UniPlus.Selecao.IntegrationTests",
        "Unifesspa.UniPlus.Verificador.IntegrationTests",
        "Unifesspa.UniPlus.IntegrationTests.Fixtures",
        "Unifesspa.UniPlus.Monolito.TestSupport",
    ];

    private static readonly Architecture Arquitetura = new ArchLoader().LoadAssemblies(
        [.. AssembliesDeTeste.Select(System.Reflection.Assembly.Load), typeof(ServiceCollectionServiceExtensions).Assembly,
            typeof(ServiceCollectionDescriptorExtensions).Assembly, typeof(ICollection<ServiceDescriptor>).Assembly])
        .Build();

    [Fact]
    public void Testes_AlteramRegistros_ApenasPelosMetodosDeTeste()
    {
        string permitido = typeof(ServicosDeTesteExtensions).FullName!;
        IType[] escopo = [.. Arquitetura.Types.Where(t => AssembliesDeTeste.Contains(t.Assembly.Name, StringComparer.Ordinal))];
        Assert.NotEmpty(escopo);
        string[] violacoes = [.. escopo
            .Where(t => t.FullName != permitido && !t.FullName.StartsWith(permitido + "+", StringComparison.Ordinal))
            .SelectMany(t => t.Members.OfType<MethodMember>().SelectMany(m => m.MemberDependencies))
            .OfType<MethodCallDependency>()
            .Where(c => Proibido(c.TargetMember))
            .Select(c => $"{c.Origin.FullName} chama {c.TargetMember.FullName}")
            .Distinct(StringComparer.Ordinal)];
        Assert.True(violacoes.Length == 0, string.Join(Environment.NewLine, violacoes));
    }

    [Fact]
    public void HandlersDeTeste_NaoRecebemMensagemDeProducao()
    {
        MethodMember[] handlers = [.. Arquitetura.Types
            .Where(t => AssembliesDeTeste.Contains(t.Assembly.Name, StringComparer.Ordinal))
            .SelectMany(t => t.Members.OfType<MethodMember>())
            .Where(m => m.Name.StartsWith("Handle(", StringComparison.Ordinal)
                || m.Name.StartsWith("HandleAsync(", StringComparison.Ordinal))];
        string[] violacoes = [.. handlers.Where(RecebeMensagemDeProducao).Select(m => m.FullName)];
        Assert.True(violacoes.Length == 0, string.Join(Environment.NewLine, violacoes));
    }

    private static bool RecebeMensagemDeProducao(MethodMember metodo) =>
        metodo.Parameters.FirstOrDefault() is { } mensagem
        && mensagem.Assembly.Name.StartsWith("Unifesspa.UniPlus.", StringComparison.Ordinal)
        && !AssembliesDeTeste.Contains(mensagem.Assembly.Name, StringComparer.Ordinal);

    private static bool Proibido(IMember membro)
    {
        string tipo = membro.DeclaringType.FullName;
        string nome = membro.Name;
        if (tipo == typeof(ServiceCollectionServiceExtensions).FullName)
        {
            return ComecaPorMetodo(nome, "AddSingleton", "AddScoped", "AddTransient");
        }

        if (tipo == typeof(ServiceCollectionDescriptorExtensions).FullName)
        {
            return ProibidoNoDescriptor(nome);
        }

        return ProibidoNaColecao(membro);
    }

    private static bool ProibidoNoDescriptor(string nome) =>
        nome.StartsWith("TryAdd", StringComparison.Ordinal)
        || ComecaPorMetodo(nome, "Replace", "RemoveAll")
        || nome.StartsWith("Add(Microsoft.Extensions.DependencyInjection.IServiceCollection,Microsoft.Extensions.DependencyInjection.ServiceDescriptor)", StringComparison.Ordinal);

    private static bool ProibidoNaColecao(IMember membro)
    {
        const string descritor = "<Microsoft.Extensions.DependencyInjection.ServiceDescriptor>";
        string tipo = membro.DeclaringType.FullName;
        return membro.FullName.Contains(descritor, StringComparison.Ordinal)
            && (tipo == "System.Collections.Generic.ICollection`1" && ComecaPorMetodo(membro.Name, "Add", "Remove", "Clear")
                || tipo == "System.Collections.Generic.IList`1" && ComecaPorMetodo(membro.Name, "Insert", "RemoveAt"));
    }

    private static bool ComecaPorMetodo(string nome, params string[] metodos) =>
        metodos.Any(m => nome.StartsWith(m + "(", StringComparison.Ordinal));
}
