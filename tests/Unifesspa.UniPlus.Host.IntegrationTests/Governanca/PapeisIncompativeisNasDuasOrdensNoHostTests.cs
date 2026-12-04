namespace Unifesspa.UniPlus.Host.IntegrationTests.Governanca;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

/// <summary>
/// Os três papéis de governança são incompatíveis em todas as ordens; concessões vencidas ou revogadas não contam.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PapeisIncompativeisNasDuasOrdensNoHostTests : PedidosDeConcessaoTestBase
{
    public PapeisIncompativeisNasDuasOrdensNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    public static TheoryData<Guid, Guid> Ordens => new()
    {
        { PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeProtecaoDeDadosId },
        { PerfisDeSistema.GestorDeProtecaoDeDadosId, PerfisDeSistema.RepresentanteDoControladorId },
        { PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.RepresentanteDoControladorId },
        { PerfisDeSistema.RepresentanteDoControladorId, PerfisDeSistema.GestorDeAcessosId },
        { PerfisDeSistema.GestorDeAcessosId, PerfisDeSistema.GestorDeProtecaoDeDadosId },
        { PerfisDeSistema.GestorDeProtecaoDeDadosId, PerfisDeSistema.GestorDeAcessosId },
    };

    public static TheoryData<Guid, Guid> Vencidas => new()
    {
        { PerfisDeSistema.GestorDeProtecaoDeDadosId, PerfisDeSistema.GestorDeAcessosId },
        { PerfisDeSistema.GestorDeProtecaoDeDadosId, PerfisDeSistema.RepresentanteDoControladorId },
    };

    [Theory(DisplayName = "Com um papel vigente, o pedido próprio do outro papel é recusado na criação com 409, em todas as ordens")]
    [MemberData(nameof(Ordens))]
    public async Task PapelVigente_PedidoProprioDoOutro_409(Guid exercido, Guid pedido)
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Leandro, exercido, EscopoDaConcessao.DaInstituicao());

        using HttpResponseMessage resposta = await CriarBrutoAsync(Cliente(Leandro), pedido, null, null);

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "papeis_incompativeis");
    }

    [Theory(DisplayName = "Com um papel vigente, o aceite do pedido do outro papel feito por terceiro é recusado com 409, em todas as ordens")]
    [MemberData(nameof(Ordens))]
    public async Task PapelVigente_AceiteDoOutro_409(Guid exercido, Guid pedido)
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Leandro, exercido, EscopoDaConcessao.DaInstituicao());
        Guid id = await PedidoComDocumentoAsync(pedido);

        using HttpResponseMessage aceite = await AceitarAsync(Cliente(Leandro), id);

        await ConferirRecusaAsync(aceite, HttpStatusCode.Conflict, "papeis_incompativeis");
    }

    [Theory(DisplayName = "Com o papel de proteção de dados vencido, o pedido próprio de outro papel é criado")]
    [MemberData(nameof(Vencidas))]
    public async Task PapelVencido_PedidoProprioDoOutro_Criado(Guid vencido, Guid pedido)
    {
        await ResetarAsync();
        await SemearVencidaAsync(Leandro, vencido);

        using HttpResponseMessage resposta = await CriarBrutoAsync(Cliente(Leandro), pedido, null, null);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "Com o papel de proteção de dados vencido, o aceite do pedido de outro papel segue")]
    [MemberData(nameof(Vencidas))]
    public async Task PapelVencido_AceiteDoOutro_Segue(Guid vencido, Guid pedido)
    {
        await ResetarAsync();
        await SemearVencidaAsync(Leandro, vencido);
        Guid id = await PedidoComDocumentoAsync(pedido);

        using HttpResponseMessage aceite = await AceitarAsync(Cliente(Leandro), id);

        aceite.StatusCode.Should().Be(HttpStatusCode.OK, await aceite.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "Com o papel revogado, o pedido do outro papel é criado")]
    [MemberData(nameof(Ordens))]
    public async Task PapelRevogado_PedidoProprioDoOutro_Criado(Guid revogado, Guid pedido)
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Leandro, revogado, EscopoDaConcessao.DaInstituicao());
        await ExecutarSqlAsync(
            "UPDATE autorizacao.concessoes SET revogada_em = now(), revogada_por_emissor = beneficiario_emissor, revogada_por_conta_id = beneficiario_conta_id, motivo_revogacao = 'Teste' WHERE beneficiario_conta_id = {0} AND perfil_id = {1}",
            Leandro.ContaId.ToString(), revogado);

        using HttpResponseMessage resposta = await CriarBrutoAsync(Cliente(Leandro), pedido, null, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    // O pedido de Betina para Leandro, com o documento verificado, à espera do aceite dele.
    private async Task<Guid> PedidoComDocumentoAsync(Guid perfilId)
    {
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, perfilId, null, Leandro);
        await AnexarVerificadoAsync(betina, id);

        return id;
    }

    private async Task SemearVencidaAsync(Persona pessoa, Guid perfilId)
    {
        await SemearConcessaoAsync(pessoa, perfilId, EscopoDaConcessao.DaInstituicao());
        await ExecutarSqlAsync(
            "UPDATE autorizacao.concessoes SET concedida_em = now() - interval '3 days', valida_ate = now() - interval '1 minute' WHERE beneficiario_conta_id = {0} AND perfil_id = {1}",
            pessoa.ContaId.ToString(),
            perfilId);
    }
}
