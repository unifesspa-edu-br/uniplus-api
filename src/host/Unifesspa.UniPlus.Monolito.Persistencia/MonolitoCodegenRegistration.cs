namespace Unifesspa.UniPlus.Monolito.Persistencia;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Contracts;

using Wolverine;

/// <summary>
/// Opt-in de codegen Wolverine da persistência do monólito (ADR-0098). Declara que <see cref="IUnitOfWork"/> usa service
/// location <em>intencionalmente</em>, sob a política <c>ServiceLocationPolicy.NotAllowed</c>. Os registros de pedidos
/// e de aceite incerto também usam service location; outros serviços são trocados em testes (ADR-0180).
/// </summary>
/// <remarks>
/// A unidade de trabalho encaminha para a MESMA instância do contexto, registrada como lambda scoped, opaca ao codegen. Registrá-la
/// por tipo (<c>AddScoped&lt;IUnitOfWork, UniPlusDbContext&gt;()</c>) criaria uma segunda instância por escopo e quebraria a
/// atomicidade entre a gravação e o outbox (ADR-0004). <c>AlwaysUseServiceLocationFor&lt;T&gt;()</c> é o mecanismo sancionado
/// pelo Wolverine para esse caso, no lugar de afrouxar a política globalmente. É composto pelo host no <c>configureRouting</c>.
/// </remarks>
public static class MonolitoCodegenRegistration
{
    public static void ConfigurarCodegenWolverine(WolverineOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);

        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnitOfWork>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroDePedidosDeEmail>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroDeAceiteIncertoDeEmail>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IProcessosQueCitamCadastroReader>();

        // Trocados em teste; o código gerado deve buscá-los no contêiner (ADR-0180).
        opts.CodeGeneration.AlwaysUseServiceLocationFor<UniPlusDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IQueryBus>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnidadeRepository>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IInstituicaoRepository>();
    }
}
