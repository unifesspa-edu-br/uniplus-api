namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;

/// <summary>
/// Dá permissão às personas dos testes de integração do jeito que a produção dá: gravando a
/// concessão de um perfil. O token dos testes não carrega permissão alguma, porque o token
/// identifica a pessoa e não concede acesso.
/// </summary>
/// <remarks>
/// As permissões de governança só chegam por concessão dos perfis de governança da carga
/// inicial (<see cref="ConcederGovernancaAsync"/>). O perfil comum de teste é criado e posto em
/// vigor pelo próprio domínio, contra o catálogo do host, e por isso nunca reúne permissão reservada.
/// </remarks>
public static class ConcessoesDeTeste
{
    /// <summary>E-mail gravado nas concessões de teste, que a revogação pede de volta para confirmar o beneficiário.</summary>
    public const string EmailDeTeste = "beneficiario@uniplus-test.local";

    private static readonly Identidade ConcedidaPor = new(TestAuthHandler.DefaultIssuer, "concessao.de.teste");

    /// <summary>Cria um perfil comum, ativo, com as permissões informadas, e devolve o seu identificador.</summary>
    public static async Task<Guid> CriarPerfilAsync(IServiceProvider services, params string[] permissoes)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        Perfil perfil = PerfisDeTeste.Vigente(
            $"Perfil de teste {Guid.NewGuid():N}",
            "Perfil criado pelo apoio dos testes de integração.",
            permissoes,
            scope.ServiceProvider.GetRequiredService<ICatalogoDePermissoesConsultavel>());

        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Perfis.Add(perfil);
        await db.SaveChangesAsync();

        return perfil.Id;
    }

    /// <summary>
    /// Concede o perfil à pessoa no escopo informado, sem passar pelo pedido. Sem escopo, vale a
    /// instituição. Concessão igual não revogada, inclusive vencida ou gravada simultaneamente,
    /// é devolvida como está, sem comparar validade nem e-mail.
    /// </summary>
    /// <param name="services">Provedor de serviços do host de teste.</param>
    /// <param name="contaId">Valor do <c>contaId</c> que a persona envia no token.</param>
    /// <param name="perfilId">Perfil a conceder.</param>
    /// <param name="escopo">Escopo da concessão; a instituição quando omitido.</param>
    /// <param name="validaAte">Fim da vigência, quando a concessão é por prazo.</param>
    /// <param name="email">E-mail que a concessão guarda do titular; <see cref="EmailDeTeste"/> quando omitido.</param>
    public static async Task<Guid> ConcederAsync(
        IServiceProvider services,
        string contaId,
        Guid perfilId,
        EscopoDaConcessao? escopo = null,
        DateTimeOffset? validaAte = null,
        string? email = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(contaId);

        EscopoDaConcessao alcance = escopo ?? EscopoDaConcessao.DaInstituicao();
        Identidade beneficiario = new(TestAuthHandler.DefaultIssuer, contaId);

        try
        {
            return await ObterOuGravarAsync(services, beneficiario, perfilId, alcance, (validaAte, email ?? EmailDeTeste));
        }
        catch (DbUpdateException ex) when (ConcessaoViolacoes.EhConcessaoDuplicada(ex))
        {
            return await ObterVencedoraAsync(services, beneficiario, perfilId, alcance, ex);
        }
    }

    private static async Task<Guid> ObterOuGravarAsync(
        IServiceProvider services, Identidade beneficiario, Guid perfilId, EscopoDaConcessao alcance, (DateTimeOffset? ValidaAte, string Email) dados)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IConcessaoRepository concessoes = scope.ServiceProvider.GetRequiredService<IConcessaoRepository>();
        return await concessoes.ObterNaoRevogadaIgualAsync(beneficiario, perfilId, alcance) is { } existente
            ? existente.Id
            : await GravarNovaAsync(scope.ServiceProvider, beneficiario, perfilId, alcance, dados);
    }

    private static async Task<Guid> ObterVencedoraAsync(
        IServiceProvider services, Identidade beneficiario, Guid perfilId, EscopoDaConcessao alcance, DbUpdateException excecao)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        IConcessaoRepository concessoes = scope.ServiceProvider.GetRequiredService<IConcessaoRepository>();
        Concessao vencedora = await concessoes.ObterNaoRevogadaIgualAsync(beneficiario, perfilId, alcance)
            ?? throw new InvalidOperationException("A gravação violou um índice de concessão, mas não foi encontrada uma concessão igual não revogada.", excecao);
        return vencedora.Id;
    }

    private static async Task<Guid> GravarNovaAsync(
        IServiceProvider servicos, Identidade beneficiario, Guid perfilId, EscopoDaConcessao alcance, (DateTimeOffset? ValidaAte, string Email) dados)
    {
        Concessao concessao = await NovaAsync(servicos, beneficiario, perfilId, alcance, dados);
        await servicos.GetRequiredService<IConcessaoRepository>().AdicionarAsync(concessao);
        await servicos.GetRequiredService<UniPlusDbContext>().SaveChangesAsync();
        return concessao.Id;
    }

    private static async Task<Concessao> NovaAsync(
        IServiceProvider servicos, Identidade beneficiario, Guid perfilId, EscopoDaConcessao alcance, (DateTimeOffset? ValidaAte, string Email) dados)
    {
        Perfil perfil = await servicos.GetRequiredService<IConcessaoRepository>().ObterParaConcederAsync(perfilId)
            ?? throw new InvalidOperationException($"O perfil {perfilId} não existe.");

        return ConcessaoBuilder.DoPerfil(perfil, servicos.GetRequiredService<ICatalogoDePermissoesConsultavel>())
            .Para(beneficiario, dados.Email)
            .NoEscopo(alcance)
            .ConcedidaPor(ConcedidaPor)
            .Em(servicos.GetRequiredService<TimeProvider>().GetUtcNow())
            .ValidaAte(dados.ValidaAte)
            .Construir();
    }

    /// <summary>
    /// Apaga todas as concessões da pessoa, para o teste começar de uma pessoa sem acesso algum, e antes as providências
    /// solicitadas sobre elas, que a chave estrangeira não deixa para trás.
    /// </summary>
    public static async Task RemoverDaPessoaAsync(IServiceProvider services, string contaId)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(contaId);

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IQueryable<Concessao> daPessoa = db.Concessoes.Where(c => c.BeneficiarioEmissor == TestAuthHandler.DefaultIssuer && c.BeneficiarioContaId == contaId);
        await db.Providencias.Where(p => daPessoa.Any(c => c.Id == p.ConcessaoId)).ExecuteDeleteAsync();
        await daPessoa.ExecuteDeleteAsync();
    }

    /// <summary>Concede à pessoa um perfil novo que reúne as permissões, no escopo da instituição.</summary>
    public static async Task<Guid> ConcederPermissoesAsync(IServiceProvider services, string contaId, params string[] permissoes) =>
        await ConcederAsync(services, contaId, await CriarPerfilAsync(services, permissoes));

    /// <summary>Concede à pessoa um perfil novo que reúne as permissões, no escopo da unidade.</summary>
    public static async Task<Guid> ConcederPermissoesNaUnidadeAsync(IServiceProvider services, string contaId, Guid unidadeId, params string[] permissoes) =>
        await ConcederAsync(services, contaId, await CriarPerfilAsync(services, permissoes), EscopoDaConcessao.DaUnidade(unidadeId));

    /// <summary>
    /// Concede à pessoa o perfil de governança da carga inicial: o do gestor de acessos, o do
    /// Representante do controlador ou o do Gestor de proteção de dados.
    /// </summary>
    public static Task<Guid> ConcederGovernancaAsync(
        IServiceProvider services, string contaId, TipoDeGovernanca governanca, string? email = null) =>
        ConcederAsync(services, contaId, PerfilDe(governanca), email: email);

    /// <summary>Identificador do perfil de governança da carga inicial.</summary>
    public static Guid PerfilDe(TipoDeGovernanca governanca) => governanca switch
    {
        TipoDeGovernanca.GestorDeAcessos => PerfisDeSistema.GestorDeAcessosId,
        TipoDeGovernanca.RepresentanteDoControlador => PerfisDeSistema.RepresentanteDoControladorId,
        _ => PerfisDeSistema.GestorDeProtecaoDeDadosId,
    };
}
