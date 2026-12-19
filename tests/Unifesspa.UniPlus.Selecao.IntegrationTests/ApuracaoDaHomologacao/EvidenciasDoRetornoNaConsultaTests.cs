namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EvidenciasDoRetornoNaConsultaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_EdicaoNaoIndicada_InformaAusenciaDaEdicao()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(2);
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        await apoio.RetirarEdicaoAsync(ids[1]);
        await apoio.EnviarAsync(ids[0]);
        await ConferirAsync(cenario, ids[1], "EDICAO_NAO_INDICADA");
    }

    [Fact]
    public async Task Consultar_InscricaoForaDoEnvio_InformaAusenciaNoUltimoEnvio()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(2);
        await new ApoioDoRetornoNaConsulta(cenario).EnviarAsync(ids[0]);
        await ConferirAsync(cenario, ids[1], "INSCRICAO_FORA_DO_ULTIMO_ENVIO");
    }

    [Fact]
    public async Task Consultar_EnvioSemRetorno_InformaPartesFaltantes()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        await new ApoioDoRetornoNaConsulta(cenario).EnviarAsync(ids);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync();
        EvidenciaDaCondicaoDto evidencia = pagina.Itens.Single().Alternativas!.Single().Condicoes.Single().Evidencia;
        evidencia.Forma.Codigo.Should().Be("CONSULTA_INCOMPLETA");
        evidencia.PartesRecebidas.Should().Be(0);
        evidencia.TotalDePartes.Should().Be(1);
    }

    [Theory]
    [InlineData(false, "COM_RESULTADO")]
    [InlineData(true, "CONFLITO_PENDENTE")]
    public async Task Consultar_RetornoRecebido_ExibeResultadoOuConflito(bool conflito, string codigo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(ids);
        ResultadoDoCruzamento cruzamento = conflito ? new([], [], [new ConflitoDeLinhas(ids[0], LotesDoEnemDeTeste.LinhasEmConflito(2, 3))])
            : new([new InscritoComNota(ids[0], "240000000001", LotesDoEnemDeTeste.Areas())], [], []);
        await apoio.ReceberAsync(envio, cruzamento);
        await ConferirAsync(cenario, ids[0], codigo);
    }

    [Fact]
    public async Task Consultar_RetornoSemNota_ConfirmaResultado()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(ids);
        ResultadoDoCruzamento cruzamento = new([new InscritoComNota(ids[0], "240000000001",
            LotesDoEnemDeTeste.Areas(0m, SituacaoDaProvaNoEnem.Ausente))], [], []);
        await apoio.ReceberAsync(envio, cruzamento);
        await ConferirAsync(cenario, ids[0], "COM_RESULTADO");
    }

    [Fact]
    public async Task Consultar_RetornoSemLinha_InformaAusenciaDeResultado()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(ids);
        await apoio.ReceberAsync(envio, new([], [], []));
        await ConferirAsync(cenario, ids[0], "SEM_RESULTADO");
    }

    private static async Task ConferirAsync(CenarioDaConsultaComPostgres cenario, Guid id, string codigo)
    {
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync();
        pagina.Itens.Single(item => item.InscricaoId == id).Alternativas!.Single().Condicoes.Single()
            .Evidencia.Forma.Codigo.Should().Be(codigo);
    }
}
