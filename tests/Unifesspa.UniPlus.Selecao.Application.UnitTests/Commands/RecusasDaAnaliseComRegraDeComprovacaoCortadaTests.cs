namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// A análise da retificação e o envio devolvem à pessoa as recusas que dependem umas das outras quando uma regra
/// reúne vários documentos e um deles é recusado: só a recusa verdadeira, no campo e no ponteiro dela. Quem de fato
/// não se repete pelo grupo continua recusado.
/// </summary>
public sealed class RecusasDaAnaliseComRegraDeComprovacaoCortadaTests
{
    [Fact(DisplayName = "A análise devolve só a recusa do documento com fase inexistente, sem acusar os outros da regra")]
    public async Task Analisar_DocumentoDaRegraComFaseInexistente_DevolveSoaRecusaVerdadeira()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "O envio da retificação devolve a mesma lista da análise")]
    public async Task Retificar_DocumentoDaRegraComFaseInexistente_DevolveAListaDaAnalise()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Na análise, quem não se repete pelo grupo e cita dado de membro continua recusado, com a recusa da fase")]
    public async Task Analisar_DocumentoQueNaoRepeteCitaDadoDeMembro_DevolveAsDuasRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: false);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            (FotoERgReunidosDeTeste.CondicaoDoRg, DocumentoExigidoErrorCodes.DadoDeMembroForaDaRepeticao));
    }

    private static CenarioDasExigenciasNaRetificacao CenarioComDadoDeMembro()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]);
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com([FotoERgReunidosDeTeste.DadoDeMembro()]);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        cenario.Servicos.ComCatalogoDeDados(catalogo);
        cenario.Servicos.CadastrosDaRetificacao.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        return cenario;
    }
}
