namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class MotivosDasFasesNovasNaRetificacaoTests
{
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";
    private const string Fases = """{"cronograma":{"fases":[{"chave":"nova","tipoFaseCodigo":"NOVA","unidadeResponsavelCodigo":"CEPS","inicio":"2027-01-01T00:00:00Z","fim":"2027-01-10T00:00:00Z","tiposDeDecisao":["HOMOLOGACAO_DAS_INSCRICOES"],"publicacoesPrevistas":[{"atoCodigo":"RESULTADO_HOMOLOGACAO","papel":"DEFINITIVO"}],"bancasRequeridas":[{"chave":"banca","tipoBancaCodigo":"BANCA_HOMOLOGACAO_INSCRICOES","modalidadesDaConvocacao":["AC"],"regraDeDeliberacao":{"modo":"COLEGIADA_COM_VOTACAO","integrantes":3,"suplentes":1,"quorum":2,"criterio":"MAIORIA_ABSOLUTA","desempate":"VOTO_DA_PRESIDENCIA","encerramento":"PRESIDENCIA_NO_QUORUM"}}],"regraDeHomologacao":{"resultadoAtoCodigo":"RESULTADO_HOMOLOGACAO","alternativas":[{"condicoes":[{"tipo":"RESULTADO_NO_RETORNO_DO_INEP","edicaoDoExame":2025,"motivoDesfavoravelCodigo":"SEM_NOTA"}]}]}},{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";
    private const string Motivo = """{"faseChave":"nova","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"SEM_NOTA"}""";
    private const string MotivoFavoravel = """{"faseChave":"nova","tipoDeDecisaoCodigo":"HOMOLOGACAO_DAS_INSCRICOES","codigo":"HOMOLOGACAO_DEFERIDA","justificativaDaInclusao":"Inclusão necessária"}""";

    [Fact]
    public async Task Retificar_FaseNovaSemMotivo_RecusaCoberturaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, IEnumerable<object> eventos) = await Retificar(cenario, "");
        resposta.Errors.Should().Contain(e => e.Error.Code == MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
        eventos.Should().BeEmpty();
        await NadaGravado(cenario);
    }

    [Fact]
    public async Task Retificar_FaseNovaComMotivoSemJustificativa_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        (Result resposta, IEnumerable<object> eventos) = await Retificar(cenario, Motivo);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/0/justificativaDaInclusao"
            && e.Error.Code == MotivoDeDecisaoErrorCodes.JustificativaObrigatoria);
        eventos.Should().BeEmpty();
        await NadaGravado(cenario);
    }

    [Fact]
    public async Task Retificar_MotivoNovoEmFaseNovaSemJustificativa_RecusaNaPosicaoDoDocumento()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario();
        string ausente = Motivo.Replace("SEM_NOTA", "AUSENTE");
        (Result resposta, _) = await Retificar(cenario, ausente + "," + Motivo);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/1/justificativaDaInclusao"
            && e.Error.Code == MotivoDeDecisaoErrorCodes.JustificativaObrigatoria);
    }

    [Fact]
    public async Task Retificar_FaseNovaComMotivo_GravaNaVersaoNova()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(comNotaDoEnem: true);
        await cenario.ComEdicoesDoEnemNoCatalogoAsync();
        IReadOnlyList<MotivoEscolhidoComOrigem> escolhasPublicadas = MotivosDeDecisaoDoProcessoDeTeste.Escolha(cenario.Processo);
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(escolhasPublicadas);
        (Result resposta, _) = await Retificar(cenario, Motivo[..^1] + ",\"justificativaDaInclusao\":\"Inclusão necessária\"}," + MotivoFavoravel);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Code}: {e.Error.Message}")));
        Guid faseId = cenario.Processo.CronogramaFases.Single(f => f.Chave.Valor == "nova").TipoFaseOrigemId;
        await cenario.Servicos.MotivosEscolhidos.Received(1).AdicionarAsync(
            Arg.Is<MotivoDeDecisaoDoProcesso>(m => m.Codigo.Valor == "SEM_NOTA" && m.ProcessoSeletivoId == cenario.Processo.Id && m.Lugar.Equals(LugarDaDecisao.DaFase(faseId)) && m.Vigencia.VersaoDoEditalDeEntrada == 2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retificar_MotivoAusenteAntesDoDesativado_ApontaCadaPosicaoEnviada()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(true);
        string ausente = Motivo.Replace("SEM_NOTA", "AUSENTE");
        (Result resposta, _) = await Retificar(cenario, ausente + "," + Motivo);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/0/codigo" && e.Error.Code == MotivoDeDecisaoErrorCodes.NaoEncontrado);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/1" && e.Error.Code == MotivoDeDecisaoErrorCodes.MotivoDesativado);
    }

    [Fact]
    public async Task Retificar_MotivoNovoEmFaseExistenteAntesDoDesativado_ApontaPosicaoEnviada()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(true);
        string recusado = Motivo.Replace("nova", "fase").Replace("SEM_NOTA", "AUSENTE");
        (Result resposta, _) = await Retificar(cenario, recusado + "," + Motivo);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/0/justificativaDaInclusao" && e.Error.Code == MotivoDeDecisaoErrorCodes.JustificativaObrigatoria);
        resposta.Errors.Should().Contain(e => e.Field == "/motivosDeDecisao/1" && e.Error.Code == MotivoDeDecisaoErrorCodes.MotivoDesativado);
    }

    [Theory]
    [InlineData("desativado", 0, MotivoDeDecisaoErrorCodes.MotivoDesativado)]
    [InlineData("repetido", 1, MotivoDeDecisaoErrorCodes.JaEscolhido)]
    [InlineData("desconhecido", 0, MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada)]
    public async Task Retificar_MotivoInvalido_RecusaNaPosicaoEnviada(string caso, int posicao, string codigo)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(caso == "desativado");
        string motivos = caso == "repetido" ? Motivo + "," + Motivo : caso == "desconhecido" ? Motivo.Replace("nova", "ausente") : Motivo;
        (Result resposta, IEnumerable<object> eventos) = await Retificar(cenario, motivos);
        resposta.Errors.Should().Contain(e => e.Field == $"/motivosDeDecisao/{posicao}" + (caso == "desconhecido" ? "/faseChave" : "") && e.Error.Code == codigo);
        eventos.Should().BeEmpty();
        await NadaGravado(cenario);
    }

    private static CenarioDeRetificacaoPublicada Cenario(bool desativado = false, bool comNotaDoEnem = false)
    {
        CenarioDeRetificacaoPublicada cenario = comNotaDoEnem ? PublicadoComNotaDoEnem() : CenarioDeRetificacaoPublicada.Publicado();
        IReadOnlyList<MotivoEscolhidoComOrigem> escolhasPublicadas = [];
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualComOrigemAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(escolhasPublicadas);
        cenario.Servicos.MotivosEscolhidos.ListarEscolhaAtualAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([.. escolhasPublicadas.Select(static escolha => escolha.Escolhido)]);
        cenario.ComCronogramaPublicadoIgualAoDoProcesso();
        cenario.Servicos.TiposDeAto.ComQualquerTipoDeclarado();
        cenario.Servicos.CadastrosDaRetificacao.Regras.ListarPorReferenciasAsync(default!, default)
            .ReturnsForAnyArgs(RegrasDoCatalogoDeTeste.Todas);
        cenario.ComUnidadesVivas(cenario.Processo.CronogramaFases.Single().UnidadeResponsavel!,
            new UnidadeResponsavelSnapshot(CenarioDoRascunho.Ceps.Id, "CEPS", "CEPS", "Centro de Processos Seletivos"));
        cenario.Servicos.CadastrosDaRetificacao.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "NOVA", "Nova", null, false, false, null, false, false, false, "NO_EDITAL")]);
        ConfigurarBancaEMotivo(cenario, desativado);
        return cenario;
    }

    private static CenarioDeRetificacaoPublicada PublicadoComNotaDoEnem()
    {
        ProcessoSeletivo processo = DadoCitadoDeTeste.ProcessoQueColetaODado(comItemNovo: false);
        processo.DefinirClassificacao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()).IsSuccess.Should().BeTrue();
        EtapaDaNotaDoEnemDeTeste.SubstituirEtapasPorNotaDoEnem(processo);
        processo.Etapas.Single().DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.ImportacaoDasNotasDoInep)]);
        processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(processo.Id, processo.UnidadeAdministradoraOrigemId, processo.Declaracao());
        ApoioDaRetificacaoDeProduto.DeclararModalidadeDaBancaDaEtapa(processo);
        EtapaDaNotaDoEnemDeTeste.DeclararEdicoesDoEnem(processo, "2025", "2026");

        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
    }

    private static void ConfigurarBancaEMotivo(CenarioDeRetificacaoPublicada cenario, bool desativado)
    {
        cenario.Servicos.CadastrosDaRetificacao.TiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoBancaView(Guid.CreateVersion7(), TipoDeBanca.HomologacaoDasInscricoes, "Banca", null, null, PapelDaBanca.AvaliaOMerito, false, false, [TipoMotivoDeDecisao.HomologacaoDasInscricoes])]);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("HOMOLOGACAO_DAS_INSCRICOES", "SEM_NOTA", "Sem resultado", null, SentidoDoMotivo.Desfavoravel)).Value!;
        if (desativado) motivo.Desativar();
        MotivoDeDecisao favoravel = MotivosDaHomologacaoDeTeste.NovaOrigemFavoravel();
        cenario.Servicos.CadastrosDaRetificacao.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([motivo, favoravel]);
    }

    private static async Task NadaGravado(CenarioDeRetificacaoPublicada cenario)
    {
        await cenario.Servicos.NadaFoiGravadoAsync();
        await cenario.Servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> Retificar(CenarioDeRetificacaoPublicada cenario, string motivos)
    {
        JsonObject documento = JsonNode.Parse(Fases)!.AsObject();
        JsonObject fase = documento["cronograma"]!["fases"]![0]!.AsObject();
        fase["publicacoesPrevistas"]!.AsArray().Insert(0, JsonNode.Parse("""{"atoCodigo":"RESULTADO_HOMOLOGACAO","papel":"PRELIMINAR"}"""));
        fase["regraRecurso"] = JsonNode.Parse("""{"regraCodigo":"RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO","regraVersao":"v1","prazoValor":2,"prazoUnidade":"DIAS_UTEIS","publicacaoDeReferenciaAtoCodigo":"RESULTADO_HOMOLOGACAO","admiteInstanciaSuperior":false,"efeitoSuspensivo":"SEM_EFEITO_SUSPENSIVO","quemPodeRecorrer":"TODOS_OS_PARTICIPANTES_DO_ATO","formularioCodigo":"RECURSO_RESULTADO","procedimentosDeRecurso":[{"tipoDeDecisao":"HOMOLOGACAO_DAS_INSCRICOES","regra":{"codigo":"PROCEDIMENTO_RECURSO_RECORRECAO","versao":"v1"}}]}""");
        fase["regraRecurso"]!["formularioCodigo"] = "RECURSO_NOVA";
        documento["formularios"] = new JsonArray(
            new JsonObject { ["codigo"] = FormularioDeTeste.DaInscricao(cenario.Processo).Codigo.Valor },
            new JsonObject { ["codigo"] = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso },
            JsonNode.Parse("""{"codigo":"RECURSO_NOVA","faseChave":"nova","obrigatorio":false,"titulo":"Recurso","paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}]}"""));
        documento["motivosDeDecisao"] = JsonNode.Parse("[" + motivos + "]");
        return cenario.Servicos.RetificarAsync(new RetificarProcessoSeletivoCommand(cenario.Processo.Id, PrecondicaoIfMatch.Curinga,
            documento.ToJsonString(), "Inclusão de fase",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto()),
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), JsonNode.Parse(Base)!.AsObject());
    }
}
