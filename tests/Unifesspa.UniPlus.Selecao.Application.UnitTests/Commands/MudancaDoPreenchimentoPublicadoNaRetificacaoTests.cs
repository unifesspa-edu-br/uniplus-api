namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeProduto;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class MudancaDoPreenchimentoPublicadoNaRetificacaoTests
{
    [Fact]
    public void Diferencas_BlocoOmitido_DevolveUmaAlteracaoDoBloco()
    {
        JsonObject anterior = JsonNode.Parse("""{"preenchimentoDasVagas":{"regraDeOcupacao":{"codigo":"OCUPACAO"},"ordemDeOcupacao":["AC"]}}""")!.AsObject();
        AlteracoesDoDocumento diferencas = DiferencasDoDocumento.Entre(anterior, new JsonObject(), EsquemaDoDocumentoDeTeste.Forma, PartesJaPublicadas.Nenhuma);
        AlteracoesDoDocumento.Alteracao item = diferencas.Itens.Should().ContainSingle().Which;
        item.Bloco.Should().Be("/preenchimentoDasVagas");
        item.Ponteiro.Should().Be("/preenchimentoDasVagas");
        item.Tipo.Should().Be(TipoDaAlteracao.CampoAlterado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_BlocoOmitido_RecusaEAnaliseTemMesmasCausas(bool resultadoPublicado)
    {
        CenarioDeRetificacaoPublicada cenario = resultadoPublicado ? CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar) : Cenario();
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        anterior["preenchimentoDasVagas"]!["regraDeOcupacao"] = JsonNode.Parse("""{"codigo":"OCUPACAO","versao":"v1"}""");
        enviado.Remove("preenchimentoDasVagas");
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave();
        RetificarProcessoSeletivoCommand comando = Comando(cenario, enviado);
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, esquema, anterior);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, comando, esquema);
        ConferirRecusasDaOmissao(resposta, analise, resultadoPublicado);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static void ConferirRecusasDaOmissao(Result resposta, Result<AnaliseDaRetificacaoDto> analise, bool resultadoPublicado)
    {
        string codigo = resultadoPublicado ? RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda : "uniplus.selecao.preenchimento_das_vagas.nao_declarado";
        resposta.Errors.Should().ContainSingle(e => e.Field == "/preenchimentoDasVagas" && e.Error.Code == codigo);
        if (resultadoPublicado) resposta.Errors.Should().NotContain(e => e.Error.Code == "uniplus.selecao.preenchimento_das_vagas.nao_declarado");
        analise.IsSuccess.Should().BeTrue();
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(resposta.Errors.Select(e => (e.Field, e.Error.Code)));
    }

    [Fact]
    public async Task Retificar_BlocoOmitidoEOutraAlteracao_DevolveRecusasNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        anterior["preenchimentoDasVagas"]!["regraDeOcupacao"] = JsonNode.Parse("""{"codigo":"OCUPACAO","versao":"v1"}""");
        enviado.Remove("preenchimentoDasVagas");
        enviado["etapas"]![0]!["nome"] = "Outro nome";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("/etapas/0/nome", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
            ("/preenchimentoDasVagas", "uniplus.selecao.preenchimento_das_vagas.nao_declarado"));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_PreenchimentoPublicadoSemMomento_ConfereConformeResultado(bool resultadoPublicado)
    {
        CenarioDeRetificacaoPublicada cenario = resultadoPublicado ? CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar, semMomento: true) : Cenario(semMomento: true);
        (JsonObject anterior, _) = Documentos(cenario);
        (Result resposta, _) = await RetificarAsync(cenario, anterior.DeepClone().AsObject(), anterior);
        bool recusou = resposta.Errors.Any(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria
            && e.Field == "/preenchimentoDasVagas/regraDoMomentoDoRemanejamento");
        recusou.Should().Be(!resultadoPublicado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Conformidade_PreenchimentoPublicadoSemMomento_ConfereConformeResultado(bool resultadoPublicado)
    {
        CenarioDeRetificacaoPublicada cenario = resultadoPublicado ? CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar, semMomento: true) : Cenario(semMomento: true);

        cenario.Servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        Result<ConformidadeProcessoSeletivoDto> resultado = await cenario.Servicos.ConformidadeAsync(new ObterConformidadeProcessoSeletivoQuery(cenario.Processo.Id));

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Itens.Any(item => !item.Ok && item.Codigo.Contains(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, StringComparison.Ordinal)).Should().Be(!resultadoPublicado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_PreenchimentoRecusado_ConfereMomentoEnviado(bool temMomento)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(semMomento: temMomento);
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        if (temMomento)
            enviado["preenchimentoDasVagas"]!["regraDoMomentoDoRemanejamento"] = JsonNode.Parse("""{"codigo":"MOMENTO","versao":"v1"}""");
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada);
        bool recusouMomento = resposta.Errors.Any(e => e.Field == "/preenchimentoDasVagas/regraDoMomentoDoRemanejamento"
            && e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
        recusouMomento.Should().Be(!temMomento);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_BlocoAlteradoSemMomentoComResultado_AcumulaTodasAsRecusasNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar, semMomento: true);
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        enviado["etapas"]![0]!["nome"] = "Outro nome";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(RecusasEsperadas(semMomento: true));
    }

    [Fact]
    public async Task Retificar_FalhaDeLeituraEBlocoAlteradoSemMomento_AcumulaRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar, semMomento: true);
        cenario.ComUnidadesVivas();
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(e => e.Error.Code == "FaseCronograma.UnidadeResponsavelNaoEncontrada");
        resposta.Errors.Should().Contain(e => e.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
        resposta.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda);
    }

    [Fact]
    public async Task Retificar_SemResultadoPublicado_NaoRecusaMudancaDoPreenchimento()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().NotContain(erro => erro.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda);
    }

    [Theory]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task Retificar_ResultadoDaEtapaRegistrado_RecusaMudancaSemGravar(PapelDaPublicacaoPrevista papel)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComResultado(papel);
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda && erro.Field == "/preenchimentoDasVagas/ordemDeOcupacao/0");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_PreenchimentoPublicadoSemOrdemAntiga_NaoRecusaRemanejamentoAntigo()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Should().NotContain(erro => erro.Error.Code == RetificacaoErrorCodes.RemanejamentoPublicadoAlterado);
    }

    [Fact]
    public async Task Analisar_ResultadoPublicado_DevolveAsMesmasRecusasDoEnvioEOrientacao()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar);
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        IEsquemaDoDocumentoDaConfiguracao esquema = EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave();
        RetificarProcessoSeletivoCommand comando = Comando(cenario, enviado);
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, esquema, anterior);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, comando, esquema);
        analise.IsSuccess.Should().BeTrue();
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(resposta.Errors.Select(e => (e.Field, e.Error.Code)));
        analise.Value.Errors.Should().Contain(e => e.Error.Code == RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda && e.Error.Message == "A publicação do resultado da classificação já foi registrada. Reenvie o preenchimento integral como está na versão publicada.");
    }

    [Fact]
    public async Task Retificar_DuasAlteracoesNaoAceitas_DevolveTodasAsRecusasNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComResultado(PapelDaPublicacaoPrevista.Preliminar);
        (JsonObject anterior, JsonObject enviado) = Documentos(cenario);
        enviado["etapas"]![0]!["nome"] = "Outro nome";
        (Result resposta, _) = await RetificarAsync(cenario, enviado, anterior);
        resposta.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(RecusasEsperadas());
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, Comando(cenario, enviado), EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave());
        analise.IsSuccess.Should().BeTrue();
        analise.Value!.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(resposta.Errors.Select(e => (e.Field, e.Error.Code)));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static (string?, string)[] RecusasEsperadas(bool semMomento = false) =>
    [
        ("/preenchimentoDasVagas/regraDeOcupacao", "uniplus.selecao.preenchimento_das_vagas.regra_de_ocupacao_obrigatoria"),
        ("/preenchimentoDasVagas/regraDoQuadroDeRemanejamento", "uniplus.selecao.preenchimento_das_vagas.regra_do_quadro_obrigatoria"),
        ("/preenchimentoDasVagas/quadroDeRemanejamento", "uniplus.selecao.preenchimento_das_vagas.quadro_de_remanejamento_obrigatorio"),
        ("/preenchimentoDasVagas/ordemDeOcupacao", "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_posicao"),
        ("/preenchimentoDasVagas/quadroDeRemanejamento", "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_linha"),
        ("/preenchimentoDasVagas/ordemDeOcupacao/0", "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada"),
        ("/etapas/0/publicacoesPrevistas", "ProcessoSeletivo.EtapaComPreliminarSemDefinitivo"),
        ("/preenchimentoDasVagas/regraDoMomentoDoRemanejamento", PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria),
        .. semMomento ? [("/cronograma/fases/0/regraDeHomologacao", "MotivoDeDecisao.CoberturaInsuficiente")] : Array.Empty<(string?, string)>(),
        ("/etapas/0/nome", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/preenchimentoDasVagas/ordemDeOcupacao/0", RetificacaoErrorCodes.PreenchimentoDasVagasComResultadoDaClassificacaoNaoMuda),
    ];

    private static RetificarProcessoSeletivoCommand Comando(CenarioDeRetificacaoPublicada cenario, JsonObject enviado) =>
        new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção", new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());

    private static Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(CenarioDeRetificacaoPublicada cenario, RetificarProcessoSeletivoCommand comando, IEsquemaDoDocumentoDaConfiguracao esquema)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        AnaliseDaRetificacao analise = new(servicos.Repositorio, acesso, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema), servicos.LeituraDaBase(), conferencia);
        AnalisarRetificacaoQuery consulta = new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!), comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);
        return analise.AnalisarAsync(consulta, CancellationToken.None);
    }

    private static CenarioDeRetificacaoPublicada CenarioComResultado(PapelDaPublicacaoPrevista papel, bool semMomento = false)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(semMomento: semMomento);
        EtapaProcesso etapa = cenario.Processo.Etapas.Single();
        etapa.DefinirTiposDeDecisao(["CLASSIFICACAO"]).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", papel)]);
        cenario.ComConfiguracaoPublicadaDoProcesso();
        IdentidadeDoItemDoEdital item = IdentidadeDoItemDoEdital.DaEtapa(etapa, etapa.Produtos.Single());
        AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), cenario.Processo.Id, item.AtoCodigo, "Resultado", "1/2026", new DateOnly(2026, 1, 1), "Direção", "ceps", "processo", Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(item, 1)), Agora).Value!;
        cenario.Servicos.Atos.ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns([ato]);
        return cenario;
    }

    private static (JsonObject Anterior, JsonObject Enviado) Documentos(CenarioDeRetificacaoPublicada cenario)
    {
        JsonObject anterior = Documento(cenario);
        anterior["preenchimentoDasVagas"] = JsonNode.Parse("""{"ordemDeOcupacao":["AC"]}""");
        JsonObject enviado = anterior.DeepClone().AsObject();
        enviado["preenchimentoDasVagas"]!["ordemDeOcupacao"]![0] = "PCD";
        return (anterior, enviado);
    }
}
