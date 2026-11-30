namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

/// <summary>
/// O dado e o valor da condição do gatilho, e a referência, a abrangência e a situação da base legal, omitidos ou nulos, são
/// recusados pelo domínio no campo, junto das demais recusas do pedido, e nunca viram falha de servidor.
/// </summary>
public sealed class DefinirDocumentosExigidosTextoObrigatorioTests
{
    private const string Condicoes = "regrasDeComprovacao[0].documento.aplicabilidade.condicoes";
    private const string BasesLegais = "regrasDeComprovacao[0].documento.indeferimento.basesLegais";

    private static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    private static Task<Result> DefinirComCondicaoAsync(CondicaoGatilhoInput condicao)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        return cenario.DefinirAsync(cenario.ItemCondicional(condicao));
    }

    private static Task<Result> DefinirComBaseLegalAsync(params BaseLegalInput[] bases)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        return cenario.DefinirAsync(cenario.ItemGeral().ComBasesLegais(bases));
    }

    [Theory(DisplayName = "O dado da condição ausente, nulo, vazio ou em branco é recusado no campo, com o código próprio do dado")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_DadoDaCondicaoAusente_RecusaOCampo(string? dado)
    {
        Result resultado = await DefinirComCondicaoAsync(new(0, dado, "IGUAL", "\"X\""));

        Recusas(resultado).Should().Equal(($"{Condicoes}[0].dado", "CondicaoDnf.DadoObrigatorio"));
    }

    [Fact(DisplayName = "O valor da condição ausente ou nulo é recusado no campo, com o código genérico de campo obrigatório, sem falha de servidor")]
    public async Task Handle_ValorDaCondicaoNulo_RecusaOCampo()
    {
        Result resultado = await DefinirComCondicaoAsync(new(0, "SEXO", "IGUAL", null));

        Recusas(resultado).Should().Equal(($"{Condicoes}[0].valor", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O dado e o valor da condição ausentes vêm na mesma resposta, junto do operador desconhecido")]
    public async Task Handle_DadoValorEOperadorInvalidos_AcumulaOsTres()
    {
        Result resultado = await DefinirComCondicaoAsync(new(0, null, "XPTO", null));

        Recusas(resultado).Should().Equal(
            ($"{Condicoes}[0].dado", "CondicaoDnf.DadoObrigatorio"),
            ($"{Condicoes}[0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"{Condicoes}[0].valor", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "O valor ausente de uma condição vem junto do dado ausente de outra")]
    public async Task Handle_ValorAusenteNumaCondicaoEDadoAusenteNaOutra_RecusaAsDuas()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        ItemDocumentoExigidoDeTeste item = cenario.ItemGeral().Condicional(new(0, "SEXO", "IGUAL", null), new(1, null, "IGUAL", "\"X\""));

        Result resultado = await cenario.DefinirAsync(item);

        Recusas(resultado).Should().Equal(
            ($"{Condicoes}[0].valor", CodigosDeValidacao.Obrigatorio),
            ($"{Condicoes}[1].dado", "CondicaoDnf.DadoObrigatorio"));
    }

    [Theory(DisplayName = "A referência da base legal ausente, nula, vazia ou em branca é recusada no campo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_ReferenciaDaBaseLegalAusente_RecusaOCampo(string? referencia)
    {
        Result resultado = await DefinirComBaseLegalAsync(new BaseLegalInput(referencia, "FEDERAL", "RESOLVIDO", null));

        Recusas(resultado).Should().Equal(($"{BasesLegais}[0].referencia", "DocumentoExigidoBaseLegal.ReferenciaObrigatoria"));
    }

    [Fact(DisplayName = "A abrangência e a situação da base legal ausentes são recusadas, cada uma no seu campo, na mesma resposta")]
    public async Task Handle_AbrangenciaESituacaoAusentes_RecusaAsDuas()
    {
        Result resultado = await DefinirComBaseLegalAsync(new BaseLegalInput("Lei Federal X", null, null, null));

        Recusas(resultado).Should().Equal(
            ($"{BasesLegais}[0].abrangencia", "DocumentoExigidoBaseLegal.AbrangenciaObrigatoria"),
            ($"{BasesLegais}[0].situacao", "DocumentoExigidoBaseLegal.SituacaoObrigatoria"));
    }

    [Fact(DisplayName = "A referência ausente de uma base legal vem junto da situação ausente de outra")]
    public async Task Handle_CamposAusentesEmDuasBasesLegais_RecusaOsDois()
    {
        Result resultado = await DefinirComBaseLegalAsync(
            new BaseLegalInput(null, "FEDERAL", "RESOLVIDO", null), new BaseLegalInput("Lei Federal X", "FEDERAL", null, null));

        Recusas(resultado).Should().Equal(
            ($"{BasesLegais}[0].referencia", "DocumentoExigidoBaseLegal.ReferenciaObrigatoria"),
            ($"{BasesLegais}[1].situacao", "DocumentoExigidoBaseLegal.SituacaoObrigatoria"));
    }

    [Fact(DisplayName = "A base legal com referência, abrangência e situação informadas é aceita")]
    public async Task Handle_BaseLegalCompleta_Aceita()
    {
        Result resultado = await DefinirComBaseLegalAsync(new BaseLegalInput("Lei Federal X", "FEDERAL", "RESOLVIDO", null));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }
}
