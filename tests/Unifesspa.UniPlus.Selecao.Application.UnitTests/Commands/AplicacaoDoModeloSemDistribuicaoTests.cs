namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloSemDistribuicaoTests
{
    [Fact]
    public async Task Aplicar_ModalidadePosteriorSemDistribuicao_AcumulaAsDuasRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.FaseDoCronograma("INSCRICAO", "RESULTADO_FINAL", "HABILITACAO");
        cenario.Catalogo.Add(cenario.Catalogo.Single(d => d.Codigo == "MODALIDADE") with
        { Codigo = "MODALIDADE_CONVOCACAO", Binding = "CLASSIFICACAO:MODALIDADE_CONVOCACAO", PontoResolucao = "RESULTADO_FINAL" });
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "MODALIDADE_CONVOCACAO", "IGUAL", "AC");

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo", AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas), (null, GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Aplicar_TermoCitaModalidadeSemDistribuicao_RecusaSomenteAFaltaDeDistribuicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        Guid termoId = Guid.NewGuid();
        Guid versaoId = Guid.NewGuid();
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(termoId, versaoId, "CONSULTA", 1, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Base legal", new string('b', 64)))]);
        TermoExigidoInput termo = EntradaDoTermoExigidoDeTeste.Exigindo("CONSULTA").DaVersao(termoId, versaoId)
            .ExibidoQuando([[new CondicaoPrecondicaoInput("MODALIDADE", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "AC" }))]]).Construir();

        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)], termos: [termo]));

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas);
    }
    [Theory]
    [InlineData("item")]
    [InlineData("pagina")]
    [InlineData("documento")]
    public async Task Aplicar_CondicaoCitaModalidadeSemDistribuicao_RecusaSomenteAFaltaDeDistribuicao(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.DeclararAtendimentoEspecializado();
        ModeloFormularioView modelo = posicao == "documento"
            ? ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { Quando = Condicao() })
            : ModalidadeNaAplicacaoDoModeloDeTeste.ModeloNaPosicao(cenario, posicao, ["AC"]);
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas);
    }

    [Fact]
    public async Task Aplicar_TermoCitaModalidadeEOutroDadoNaoColetado_RecusaAmbosEmOrdem()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModeloFormularioView modelo = ModalidadeNaAplicacaoDoModeloDeTeste.ModeloNaPosicao(cenario, "termo", ["AC"]);
        TermoExigidoInput termo = modelo.Conteudo.Termos!.Single();
        CondicaoPrecondicaoInput desconhecido = new("QUILOMBOLA", "IGUAL", JsonSerializer.SerializeToElement(true));
        termo = termo with { Regras = termo.Regras! with { Exibicao = [[.. Condicao()[0], desconhecido]] } };
        modelo = modelo with { Conteudo = modelo.Conteudo with { Termos = [termo] } };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(modelo);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas, "GrafoFormulario.CitaDadoNaoConhecido");
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicao() =>
        [[new CondicaoPrecondicaoInput("MODALIDADE", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "AC" }))]];
}
