namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// A análise da retificação e o envio devolvem a recusa do grupo de repetição enviado com erro e a do formulário recusado, sem
/// acusar o grupo de inexistente: a causa é a do grupo ou a do formulário, não a da repetição.
/// </summary>
public sealed class RecusasDaAnaliseComGrupoDeRepeticaoTests
{
    [Fact(DisplayName = "A análise devolve só a recusa do grupo com mínimo acima do máximo, sem acusar o grupo de inexistente")]
    public async Task Analisar_GrupoComMinimoAcimaDoMaximo_DevolveSoARecusaDoGrupo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComDefeitoDoFormulario(cenario, FotoERgReunidosDeTeste.DefeitoDoFormulario.MinimoAcimaDoMaximo);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/grupos/0/maximo", GrupoFormularioErrorCodes.ContagemIncoerente));
    }

    [Fact(DisplayName = "O envio da retificação devolve só a recusa do grupo com mínimo acima do máximo, sem acusar o grupo de inexistente")]
    public async Task Retificar_GrupoComMinimoAcimaDoMaximo_DevolveSoARecusaDoGrupo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComDefeitoDoFormulario(cenario, FotoERgReunidosDeTeste.DefeitoDoFormulario.MinimoAcimaDoMaximo);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/grupos/0/maximo", GrupoFormularioErrorCodes.ContagemIncoerente));
    }

    [Fact(DisplayName = "A análise devolve só a recusa do formulário recusado, sem acusar o grupo de inexistente")]
    public async Task Analisar_FormularioDoGrupoRecusado_DevolveSoARecusaDoFormulario()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComDefeitoDoFormulario(cenario, FotoERgReunidosDeTeste.DefeitoDoFormulario.FaseForaDoCronograma);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/faseChave", FormularioProcessoErrorCodes.FaseForaDoCronograma));
    }

    [Fact(DisplayName = "O envio da retificação devolve só a recusa do formulário recusado, sem acusar o grupo de inexistente")]
    public async Task Retificar_FormularioDoGrupoRecusado_DevolveSoARecusaDoFormulario()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComDefeitoDoFormulario(cenario, FotoERgReunidosDeTeste.DefeitoDoFormulario.FaseForaDoCronograma);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/formularios/{PosicaoDoFormularioAcrescentado(enviado)}/faseChave", FormularioProcessoErrorCodes.FaseForaDoCronograma));
    }

    private static JsonObject DocumentoComDefeitoDoFormulario(CenarioDasExigenciasNaRetificacao cenario, FotoERgReunidosDeTeste.DefeitoDoFormulario defeito) =>
        FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, rgComCondicao: false, defeito: defeito,
            situacaoDaFoto: FotoERgReunidosDeTeste.SituacaoDaFoto.ValidaNoFormularioDaFamilia);

    [Fact(DisplayName = "A análise da retificação que acrescenta fase recusada com formulário não acusa o documento de fase publicada de formulário inexistente")]
    public async Task Analisar_FaseRecusadaComFormularioCitado_DevolveSoARecusaDaFase()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComFaseRecusada(cenario);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/cronograma/fases/{PosicaoDaFaseAcrescentada(enviado)}/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado));
    }

    [Fact(DisplayName = "O envio da retificação que acrescenta fase recusada com formulário não acusa o documento de fase publicada de formulário inexistente")]
    public async Task Retificar_FaseRecusadaComFormularioCitado_DevolveSoARecusaDaFase()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = DocumentoComFaseRecusada(cenario);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ($"/cronograma/fases/{PosicaoDaFaseAcrescentada(enviado)}/tipoFaseCodigo", FaseCronogramaErrorCodes.TipoFaseNaoEncontrado));
    }

    private static JsonObject DocumentoComFaseRecusada(CenarioDasExigenciasNaRetificacao cenario) =>
        FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, somenteFoto: true,
            situacaoDaFoto: FotoERgReunidosDeTeste.SituacaoDaFoto.NoFormularioDeFaseRecusada);

    [Fact(DisplayName = "A análise devolve a recusa do grupo inexistente junto com a da fase da foto")]
    public async Task Analisar_GrupoInexistenteEFotoComFaseInexistente_DevolveAsDuas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", rgComCondicao: false);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "O envio da retificação devolve a recusa do grupo inexistente junto com a da fase da foto")]
    public async Task Retificar_GrupoInexistenteEFotoComFaseInexistente_DevolveAsDuas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", rgComCondicao: false);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "A análise devolve a recusa do grupo inexistente junto com a da fase da foto, com documento só da foto")]
    public async Task Analisar_SoAFotoEGrupoInexistente_DevolveAsDuas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", somenteFoto: true);

        Result<AnaliseDaRetificacaoDto> resultado = await cenario.ResultadoDaAnaliseAsync(enviado);

        resultado.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "O envio da retificação devolve a recusa do grupo inexistente junto com a da fase da foto, com documento só da foto")]
    public async Task Retificar_SoAFotoEGrupoInexistente_DevolveAsDuas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioComDadoDeMembro();
        JsonObject enviado = FotoERgReunidosDeTeste.Montar(cenario.Documento, repete: true, grupo: "GRUPO_QUE_NAO_EXISTE", somenteFoto: true);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (FotoERgReunidosDeTeste.FaseDaFoto, DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    private static int PosicaoDoFormularioAcrescentado(JsonObject enviado) => enviado["formularios"]!.AsArray().Count - 1;

    private static int PosicaoDaFaseAcrescentada(JsonObject enviado) => enviado["cronograma"]!["fases"]!.AsArray().Count - 1;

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
