namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// A retificação pelo envio único do documento: o que se recusa antes de bloquear o processo, o <c>If-Match</c> conferido depois
/// da espera, o corte que só deixa mudar o início e o fim de fases e etapas, as regras de prazo sobre o cronograma aplicado e a
/// recusa que não deixa nada gravado.
/// </summary>
public sealed class RetificacaoPeloDocumentoTests
{
    private const string FimPublicado = "2026-01-31T00:00:00Z";

    private static string Documento(string fim, string extra = "") =>
        $$"""{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"{{fim}}"}]}{{extra}}}""";

    private static JsonObject DocumentoDaBase() => (JsonObject)JsonNode.Parse(Documento(FimPublicado))!;

    private static RetificarProcessoSeletivoCommand Comando(
        Guid processoId, string? configuracao, PrecondicaoIfMatch? precondicao = null) => new(
        processoId,
        precondicao ?? PrecondicaoIfMatch.Curinga,
        configuracao,
        "Prorrogação das inscrições",
        new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null),
        NovoAto());

    // A versão publicada tem as próprias cópias das fases, como a que o codec reidrata do envelope.
    private static CenarioDeRetificacaoPublicada Publicado()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComCronogramaPublicado([.. cenario.Processo.CronogramaFases.Select(FasesDoCronogramaDeTeste.CopiaDaFase)]);

        return cenario;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(
        CenarioDeRetificacaoPublicada cenario, string? configuracao, PrecondicaoIfMatch? precondicao = null) =>
        cenario.Servicos.RetificarAsync(Comando(cenario.Processo.Id, configuracao, precondicao), EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), DocumentoDaBase());

    [Fact]
    public async Task Retificacao_OpcoesDoProcessoComCatalogoAlterado_RecusaSemGravar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirOpcoesSemLimites("DADO_TESTE", [OpcaoDoDado.Criar("DADO_TESTE", "A", "A", 0).Value!]).IsSuccess.Should().BeTrue();
        VersaoConfiguracao versao = PublicarComOpcoes(processo);
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, versao);

        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, Documento(FimPublicado));

        resposta.Errors.Should().Contain(e => e.Error.Code == OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static VersaoConfiguracao PublicarComOpcoes(ProcessoSeletivo processo)
    {
        CadastrosDaConfiguracao c = CadastrosDeTeste.Para(processo);
        CadastrosDaConfiguracao cadastros = new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos, c.Historico)
        {
            DadosDoCandidato = c.DadosDoCandidato,
            Regras = c.Regras,
            CatalogoDosDados = c.CatalogoDosDados,
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            DadosParaOpcoes = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal) { ["DADO_TESTE"] = new(true, false, [], "Nome do dado") },
        };
        CenarioDeCongelamento congelamento = new() { Dados = DadosDoEdital(), Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", ProcessoSeletivoConformeBuilder.HashFixo), Relogio = new RelogioFixo(Agora) };
        return processo.Publicar(congelamento, processo.Declaracao(), cadastros).Value!;
    }

    [Fact(DisplayName = "Sem o documento, a recusa é do campo configuracao e o processo nem é bloqueado")]
    public async Task SemDocumento_RecusaAntesDoBloqueio()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, _) = await RetificarAsync(cenario, configuracao: null);

        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("configuracao");
        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterParaRetificacaoAsync(default, default);
    }

    [Fact(DisplayName = "Documento que não é JSON é recusado antes do bloqueio e a base da retificação não é carregada para mutação")]
    public async Task DocumentoMalformado_RecusaAntesDoBloqueio()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, _) = await RetificarAsync(cenario, "isto não é um documento");

        resposta.IsFailure.Should().BeTrue();
        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterParaRetificacaoAsync(default, default);
    }

    [Fact(DisplayName = "Documento recusado e tipo do ato sem versão vigente: a recusa do tipo sai junto, mesmo sem versão vigente pelo relógio")]
    public async Task DocumentoMalformado_TipoRecusado_SomaARecusaDoTipo()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        cenario.Servicos.Repositorio.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult<VersaoConfiguracao?>(null));
        cenario.Servicos.TiposDeAto.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<TipoAtoPublicadoView?>(null));

        (Result resposta, _) = await RetificarAsync(cenario, "isto não é um documento");

        resposta.Errors.Select(static e => e.Error.Code).Should().Contain(ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente);
    }

    [Fact(DisplayName = "O If-Match que não casa com a versão vigente é a precondição falha, e nada se confere nem se grava")]
    public async Task IfMatchDeOutraVersao_PrecondicaoFalha()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(
            cenario, Documento(FimPublicado), PrecondicaoIfMatch.DeTags(["\"de-outra-versao\""]));

        resposta.Error!.Code.Should().Be(PrecondicaoErrorCodes.Falhou);
        TextoSemTermosTecnicosDeTeste.Conferir(resposta.Error.Message, "Exporte de novo a versão atual do processo e refaça a retificação.");
        eventos.Should().BeEmpty();
        await cenario.Servicos.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Retificar_IfMatchDesatualizadoComExigenciaIncluida_NaoLeIdentidadesPublicadas()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        string documento = Documento(FimPublicado, ",\"documentosExigidos\":{\"exigencias\":[{\"chave\":\"nova\",\"obrigatorio\":true}]}");

        JsonObject baseDoDocumento = (JsonObject)JsonNode.Parse(Documento(FimPublicado, ",\"documentosExigidos\":{\"exigencias\":[]}"))!;
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, documento, PrecondicaoIfMatch.DeTags(["\"de-outra-versao\""]));
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), baseDoDocumento);

        resposta.Error!.Code.Should().Be(PrecondicaoErrorCodes.Falhou);
        TextoSemTermosTecnicosDeTeste.Conferir(resposta.Error.Message, "Exporte de novo a versão atual do processo e refaça a retificação.");
        await cenario.Servicos.RepositorioDasExigencias.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
    }

    [Fact(DisplayName = "O If-Match com o ETag da versão vigente é aceito")]
    public async Task IfMatchDaVersaoVigente_Aceito()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        VersaoConfiguracao vigente = (await cenario.Servicos.Repositorio.ObterVersaoAtualAsync(cenario.Processo.Id, CancellationToken.None))!;

        (Result resposta, _) = await RetificarAsync(cenario, Documento(FimPublicado), PrecondicaoIfMatch.DeTags([vigente.ETag]));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }

    [Fact(DisplayName = "Prorrogar o término das inscrições é aceito e a versão nova congela o prazo prorrogado")]
    public async Task ProrrogarOTerminoDasInscricoes_CongelaOFimNovo()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        string novoFim = "2026-02-15T00:00:00Z";

        (Result resposta, _) = await RetificarAsync(cenario, Documento(novoFim));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        FaseCronograma fase = cenario.EntradaCanonicalizada!.Processo.CronogramaFases.Single();
        fase.Fim.Should().Be(DateTimeOffset.Parse(novoFim, System.Globalization.CultureInfo.InvariantCulture));
        fase.Chave.Valor.Should().Be("fase");
    }

    [Fact(DisplayName = "Antecipar o término das inscrições é recusado pela regra de prazo no ponteiro do documento, e nada é salvo")]
    public async Task AntecipararOTerminoDasInscricoes_RecusaSemSalvar()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, IEnumerable<object> eventos) = await RetificarAsync(cenario, Documento("2026-01-20T00:00:00Z"));

        FieldError causa = resposta.Errors.Should().ContainSingle().Subject;
        causa.Error.Code.Should().Be(RetificacaoErrorCodes.TerminoDaInscricaoAntecipado);
        causa.Field.Should().Be("/cronograma/fases/0/fim");
        eventos.Should().BeEmpty();
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        cenario.Servicos.UnitOfWork.Received().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Alteração que não é de prazo é recusada no ponteiro dela, junto da recusa de prazo, e nada é salvo")]
    public async Task AlteracaoQueNaoEDePrazo_RecusaJuntoDoPrazo()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, _) = await RetificarAsync(cenario, Documento("2026-01-20T00:00:00Z", extra: ""","classificacao":{"regra":"outra"}"""));

        resposta.Errors.Select(causa => (causa.Field, causa.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/fim", RetificacaoErrorCodes.TerminoDaInscricaoAntecipado),
            ("/classificacao", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Retirar fase iniciada é recusado no ponteiro da lista de fases")]
    public async Task FaseRetiradaDoDocumento_RecusaNoPonteiroDaLista()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));

        (Result resposta, _) = await RetificarAsync(cenario, """{"cronograma":{"fases":[]}}""");

        resposta.Errors.Should().Contain(causa => causa.Field == "/cronograma/fases" && causa.Error.Code == FaseCronogramaErrorCodes.FaseIniciadaNaoSaiDoCronograma);
        resposta.Errors.Should().NotContain(causa => causa.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "O motivo obrigatório precede o If-Match: motivo em branco com If-Match de outra versão recusa o motivo, e não a precondição")]
    public async Task MotivoEmBranco_PrecedeAPrecondicao()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, Documento(FimPublicado), PrecondicaoIfMatch.DeTags(["\"de-outra-versao\""])) with { Motivo = "  " };

        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), DocumentoDaBase());

        resposta.Errors.Should().ContainSingle().Which.Field.Should().Be("motivo");
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Os atos do processo são lidos uma só vez na retificação: o ciclo recursal usa os itens que os dados da execução já trouxeram")]
    public async Task Retificacao_LeOsAtosUmaSoVez()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();

        (Result resposta, _) = await RetificarAsync(cenario, Documento(FimPublicado));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await cenario.Servicos.Atos.Received(1).ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A recusa de prazo aponta a posição que a fase tem no documento recebido, e não a canônica")]
    public async Task RecusaDePrazo_ApontaAPosicaoDoDocumento()
    {
        CenarioDeRetificacaoPublicada cenario = Publicado();
        string documento = $$$"""{"cronograma":{"fases":[{"chave":"outra"},{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-20T00:00:00Z"}]}}""";

        (Result resposta, _) = await RetificarAsync(cenario, documento);

        resposta.Errors.Should().Contain(causa => causa.Error.Code == RetificacaoErrorCodes.TerminoDaInscricaoAntecipado && causa.Field == "/cronograma/fases/1/fim");
    }
}
