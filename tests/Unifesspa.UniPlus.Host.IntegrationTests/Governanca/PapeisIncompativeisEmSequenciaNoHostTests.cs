namespace Unifesspa.UniPlus.Host.IntegrationTests.Governanca;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

/// <summary>
/// Os papéis de governança vigentes recusam a designação para outro papel incompatível (ADR-0162).
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class PapeisIncompativeisEmSequenciaNoHostTests : PedidosDeConcessaoTestBase
{
    private static readonly Guid Gestor = PerfisDeSistema.GestorDeAcessosId;
    private static readonly Guid Representante = PerfisDeSistema.RepresentanteDoControladorId;
    private static readonly Guid GestorDeProtecaoDeDados = PerfisDeSistema.GestorDeProtecaoDeDadosId;

    public PapeisIncompativeisEmSequenciaNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "O Gestor de proteção de dados vigente que pede para si o papel de Representante é recusado na criação, com 409")]
    public async Task GestorDeProtecaoDeDadosVigente_PedeRepresentanteParaSi_RecusadoNaCriacao()
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Leandro, GestorDeProtecaoDeDados, EscopoDaConcessao.DaInstituicao());

        using HttpResponseMessage resposta = await CriarBrutoAsync(Cliente(Leandro), Representante, null, null);

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "papeis_incompativeis");
    }

    [Theory(DisplayName = "O Representante ou gestor vigente não aceita o pedido de Gestor de proteção de dados: 409 no aceite, e o pedido fica onde estava")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RepresentanteVigente_AceitaGestorDeProtecaoDeDados_RecusadoNoAceite(bool gestor)
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Leandro, gestor ? Gestor : Representante, EscopoDaConcessao.DaInstituicao());
        using HttpClient betina = Cliente(Betina);
        Guid id = await CriarAsync(betina, GestorDeProtecaoDeDados, null, Leandro);
        await AnexarVerificadoAsync(betina, id);
        string antes = await SituacaoAsync(betina, id);

        await ConferirRecusaAsync(await AceitarAsync(Cliente(Leandro), id), HttpStatusCode.Conflict, "papeis_incompativeis");

        (await SituacaoAsync(betina, id)).Should().Be(antes);
    }

    [Fact(DisplayName = "O gestor designado Representante é recusado no aceite")]
    public async Task Gestor_DesignadoRepresentante_Recusado()
    {
        await ResetarAsync();
        await SemearConcessaoAsync(Marlene, Gestor, EscopoDaConcessao.DaInstituicao());
        Guid id = await CriarAsync(Cliente(Betina), Representante, null, Marlene);
        await AnexarVerificadoAsync(Cliente(Betina), id);

        using HttpResponseMessage resposta = await AceitarAsync(Cliente(Marlene), id);
        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "papeis_incompativeis");
        (await ConcessoesAsync(Marlene, Gestor)).Should().ContainSingle();
        (await ConcessoesAsync(Marlene, Representante)).Should().BeEmpty();
    }
}
