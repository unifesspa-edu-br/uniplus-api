namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Perfis;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

internal sealed class CenarioDaLeituraDoAceite : IAsyncDisposable
{
    private readonly AsyncServiceScope _escopo;
    private readonly IDbContextTransaction _transacao;
    private readonly UniPlusDbContext _banco;
    private Guid _versao;
    private Guid _concessao;

    private CenarioDaLeituraDoAceite(AsyncServiceScope escopo, IDbContextTransaction transacao)
    {
        _escopo = escopo;
        _transacao = transacao;
        _banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
    }

    public string Conta { get; private init; } = string.Empty;
    public Guid Protegido { get; private init; }
    public Guid Comum { get; private init; }
    public Guid Governanca { get; private init; }

    public static async Task<CenarioDaLeituraDoAceite> CriarAsync(AutorizacaoEndpointFixture fixture)
    {
        IServiceProvider servicos = fixture.Factory.Services;
        (string conta, Guid protegido, Guid comum, Guid concessao) = await PrepararConcessoesAsync(servicos);
        AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        CenarioDaLeituraDoAceite cenario = MontarComConcessoesPreparadas(escopo, transacao, (conta, protegido, comum, concessao));
        await cenario.SemVersaoAsync();
        return cenario;
    }

    private static CenarioDaLeituraDoAceite MontarComConcessoesPreparadas(
        AsyncServiceScope escopo, IDbContextTransaction transacao, (string Conta, Guid Protegido, Guid Comum, Guid Concessao) preparo) =>
        new(escopo, transacao)
        {
            Conta = preparo.Conta,
            Protegido = preparo.Protegido,
            Comum = preparo.Comum,
            _concessao = preparo.Concessao,
            Governanca = ConcessoesDeTeste.PerfilDe(TipoDeGovernanca.GestorDeAcessos),
        };

    private static async Task<(string, Guid, Guid, Guid)> PrepararConcessoesAsync(IServiceProvider servicos)
    {
        string conta = $"betina.neves.{Guid.NewGuid():N}";
        Guid protegido = await ConcessoesDeTeste.CriarPerfilAsync(servicos, "selecao:dados-pessoais:consultar");
        Guid comum = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PerfilEndpointTestBase.ConsultarCatalogo);
        Guid concessao = await ConcessoesDeTeste.ConcederAsync(servicos, conta, protegido, EscopoDaConcessao.DaUnidade(Guid.NewGuid()));
        await ConcessoesDeTeste.ConcederAsync(servicos, conta, comum);
        await ConcessoesDeTeste.ConcederGovernancaAsync(servicos, conta, TipoDeGovernanca.GestorDeAcessos);
        return (conta, protegido, comum, concessao);
    }

    private Task<int> SemVersaoAsync() => _banco.Database.ExecuteSqlRawAsync(
        "UPDATE autorizacao.termos_de_responsabilidade SET versao_vigente_id = NULL, ultimo_numero = 0, numero_da_versao_exigida = 0");

    public async Task PublicarAsync(bool exigeNovoAceite)
    {
        _versao = Guid.CreateVersion7();
        await PublicarAsync(_banco, _versao, exigeNovoAceite);
    }

    internal static async Task PublicarAsync(UniPlusDbContext banco, Guid versao, bool exigeNovoAceite)
    {
        await banco.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO autorizacao.versoes_do_termo
              (id, termo_id, numero, texto, resumo, ato, exige_novo_aceite, autor_emissor, autor_conta_id, publicada_em)
            SELECT {0}, id, (SELECT COALESCE(MAX(numero), 0) + 1 FROM autorizacao.versoes_do_termo),
              repeat('t', 200), repeat('a', 64), 'Ato de teste', {2}, {1}, 'diogo.souza', now()
            FROM autorizacao.termos_de_responsabilidade
            """, versao, TestAuthHandler.DefaultIssuer, exigeNovoAceite);
        await banco.Database.ExecuteSqlRawAsync(
            "UPDATE autorizacao.termos_de_responsabilidade SET versao_vigente_id = {0}, ultimo_numero = (SELECT numero FROM autorizacao.versoes_do_termo WHERE id = {0}), numero_da_versao_exigida = CASE WHEN {1} THEN (SELECT numero FROM autorizacao.versoes_do_termo WHERE id = {0}) ELSE numero_da_versao_exigida END", versao, exigeNovoAceite);
    }

    public Task AceitarAsync(bool noPedido, string conta, int numero) =>
        noPedido ? AceitarNoPedidoAsync(conta, numero) : AceitarNoUsoAsync(conta, numero);

    private async Task AceitarNoPedidoAsync(string conta, int numero) =>
        await _banco.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO autorizacao.aceites_do_termo
              (id, pedido_id, versao_do_termo_id, numero, resumo, pessoa_emissor, pessoa_conta_id, aceito_em)
            VALUES ({0}, {1}, {2}, {3}, repeat('a', 64), {4}, {5}, now())
            """, Guid.CreateVersion7(), await CriarPedidoAsync(), _versao, numero, TestAuthHandler.DefaultIssuer, conta);

    private Task<int> AceitarNoUsoAsync(string conta, int numero) =>
        _banco.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO autorizacao.aceites_do_termo
              (id, concessoes_cobertas, versao_do_termo_id, numero, resumo, pessoa_emissor, pessoa_conta_id, aceito_em)
            VALUES ({0}, ARRAY[{1}]::uuid[], {2}, {3}, repeat('a', 64), {4}, {5}, now())
            """, Guid.CreateVersion7(), _concessao, _versao, numero, TestAuthHandler.DefaultIssuer, conta);

    private async Task<Guid> CriarPedidoAsync()
    {
        Guid pedido = Guid.CreateVersion7();
        await _banco.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO autorizacao.pedidos_de_concessao
              (id, solicitante_emissor, solicitante_conta_id, solicitante_email, beneficiario_email,
               beneficiario_emissor, beneficiario_conta_id, perfil_id, justificativa, anexara_documento, situacao, criado_em, created_at)
            VALUES ({0}, {1}, {2}, 'betina@uniplus-test.local', 'betina@uniplus-test.local',
              {1}, {2}, {3}, 'Justificativa do pedido de teste.', false, 'AGUARDANDO_GESTOR', now(), now())
            """, pedido, TestAuthHandler.DefaultIssuer, Conta, Protegido);
        return pedido;
    }

    public Task SuspenderAsync(Guid perfil) => _banco.Database.ExecuteSqlRawAsync(
        """
        INSERT INTO autorizacao.suspensoes_do_perfil
          (id, perfil_id, suspensa_em, suspensa_por_emissor, suspensa_por_conta_id, papel_de_quem_suspendeu, motivo, ordem_no_historico, created_at)
        VALUES ({0}, {1}, now(), {2}, 'diogo.souza', 'GESTAO_DE_ACESSOS', 'Motivo de teste', nextval('autorizacao.ordem_do_historico_de_acesso'), now())
        """, Guid.CreateVersion7(), perfil, TestAuthHandler.DefaultIssuer);

    public Task<IReadOnlyList<ConcessaoAtiva>> LerAsync() => _escopo.ServiceProvider
        .GetRequiredService<IConcessoesAtivasDoSujeito>()
        .ListarAsync(UsuarioRef.From(TestAuthHandler.DefaultIssuer, Conta).Value!, CancellationToken.None);

    public async ValueTask DisposeAsync()
    {
        await _transacao.DisposeAsync();
        await _escopo.DisposeAsync();
    }
}
