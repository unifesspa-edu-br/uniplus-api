namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As recusas e o ato preparado para o resultado definitivo.</summary>
public sealed class PreparacaoDoDefinitivoDaChamadaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new(comDefinitivo: true);
    private readonly ChamadaPublicadaView _chamada;
    private readonly VersaoConfiguracao _versao;

    public PreparacaoDoDefinitivoDaChamadaTests()
    {
        _versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(_versao);
        _cenario.Chamadas.Agora = _cenario.Chamadas.Agora.AddDays(2);
    }

    [Fact(DisplayName = "O definitivo liga o preliminar original corrigido e o encerra")]
    public async Task Preparar_PreliminarCorrigido_LigaEFechaOOriginal()
    {
        AtoDoProcesso original = await PublicarPreliminarAsync(_chamada);
        AtoDoProcesso correcao = CriarCorrecao(original);
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([original, correcao]);
        ComPrazo(original, _cenario.Chamadas.Agora);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.PreliminaresDoDefinitivo.Should().Equal(original.Id);
        AtoDoProcesso definitivo = CriarDefinitivo(resultado.Value.PreliminaresDoDefinitivo);
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De([original, correcao, definitivo]), []);
        Guid produto = _cenario.Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        Result<ChamadaDoDefinitivoLocalizada> localizada = await _cenario.Chamadas.Localizacao().LocalizarDefinitivoAsync(
            _cenario.ProcessoId, _cenario.Habilitacao.Id, _chamada.ChamadaId, produto, _cenario.Chamadas.Agora, CancellationToken.None);
        ciclos.PreliminarFechado(original, _cenario.ProdutoId, localizada.Value!.Versao.Lida.Configuracao).Should().BeTrue();
    }

    [Fact(DisplayName = "Prepara o ato com o preliminar da chamada")]
    public async Task Preparar_PreliminarPublicado_LigaOPreliminar()
    {
        AtoDoProcesso preliminar = await PublicarPreliminarAsync(_chamada);
        ComPrazo(preliminar, _cenario.Chamadas.Agora);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.PreliminaresDoDefinitivo.Should().Equal(preliminar.Id);
        resultado.Value.Resultados.Should().BeEmpty();
        resultado.Value.SemEnvio.Should().BeEmpty();
        resultado.Value.Prazo.Should().BeNull();
        resultado.Value.PublicacaoDoItem!.Contexto.Should().Be(new ContextoDaPublicacao(_chamada.ChamadaId, _chamada.VersaoConfiguracaoId));
    }

    [Fact(DisplayName = "A preparação inclui os julgamentos de cada inscrição")]
    public async Task Preparar_ComJulgamento_IncluiInscricaoEJulgamento()
    {
        ConvocacaoView pessoa = _cenario.Chamadas.Convocar(_chamada);
        ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora);
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(_cenario.Habilitacao.TipoFaseOrigemId),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, _chamada.ChamadaId);
        JulgamentoDeRecurso julgamento = RecursoFavoravelDeTeste.Decidir(_cenario.ProcessoId, pessoa.InscricaoId, contestada);
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([(julgamento.InscricaoId, julgamento.Id, _chamada.ChamadaId)]);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.JulgamentosCompostos.Should().Equal(new JulgamentoComposto(pessoa.InscricaoId, julgamento.Id));
    }

    [Fact(DisplayName = "Recusa o definitivo já publicado na chamada")]
    public async Task Preparar_DefinitivoPublicado_Recusa()
    {
        AtoDoProcesso definitivo = CriarDefinitivo();
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([definitivo]);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Error!.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "O definitivo já publicado é a única recusa, mesmo com outros erros")]
    public async Task Preparar_DefinitivoPublicadoEOutrosErros_DevolveSomenteDefinitivo()
    {
        _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([CriarDefinitivo()]);
        PublicarResultadoDefinitivoDaChamadaCommand pedido = _cenario.PedidoDefinitivo(_chamada) with
        {
            Assinante = null,
            DocumentoPrincipalId = Guid.CreateVersion7(),
            PoliticaDeDivulgacaoConfirmada = false,
        };
        (await _cenario.PrepararDefinitivoAsync(pedido)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "Recusa quando falta publicar o preliminar da chamada")]
    public async Task Preparar_PreliminarAusente_Recusa()
    {
        DomainError erro = (await _cenario.PrepararDefinitivoAsync(_chamada)).Error!;
        erro.Code.Should().Be(AtoDoProcessoErrorCodes.PreliminarNaoPublicado);
        erro.Message.Should().Be("O resultado preliminar ainda não foi publicado.");
    }

    [Fact(DisplayName = "Recusa quando a retificação declara novo preliminar após a publicação da chamada")]
    public async Task Preparar_NovoPreliminarNaoPublicado_Recusa()
    {
        await PublicarPreliminarAsync(_chamada);
        _cenario.Chamadas.DeclararNovoPreliminar(_cenario.Habilitacao);
        DomainError erro = (await _cenario.PrepararDefinitivoAsync(_chamada)).Error!;
        erro.Code.Should().Be(AtoDoProcessoErrorCodes.PreliminarNaoPublicado);
        erro.Message.Should().Be("Depois de esta chamada publicar o resultado preliminar, uma retificação do edital declarou um resultado preliminar novo. O definitivo desta chamada não pode ser publicado.");
    }

    [Fact(DisplayName = "Sem preliminar, reúne as recusas independentes na ordem")]
    public async Task Preparar_PreliminarAusenteEOutrasRecusas_ReuneNaOrdem()
    {
        PublicarResultadoDefinitivoDaChamadaCommand pedido = _cenario.PedidoDefinitivo(_chamada) with
        {
            DataDoAto = null,
            Assinante = null,
            DocumentoPrincipalId = Guid.CreateVersion7(),
            PoliticaDeDivulgacaoConfirmada = false,
        };
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(pedido);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PreliminarNaoPublicado, CodigosDeValidacao.Obrigatorio, CodigosDeValidacao.Obrigatorio,
            AtoDoProcessoErrorCodes.DocumentoNaoEncontrado, AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada);
    }

    [Fact(DisplayName = "Sem preliminar, reúne o tipo inválido e as demais recusas")]
    public async Task Preparar_PreliminarAusenteETipoInvalido_ReuneNaOrdem()
    {
        _cenario.TipoVigente(false);
        PublicarResultadoDefinitivoDaChamadaCommand pedido = _cenario.PedidoDefinitivo(_chamada) with
        {
            Assinante = null,
            DocumentoPrincipalId = Guid.CreateVersion7(),
            PoliticaDeDivulgacaoConfirmada = false,
        };
        (await _cenario.PrepararDefinitivoAsync(pedido)).Errors.Select(static erro => erro.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PreliminarNaoPublicado, CodigosDeValidacao.Obrigatorio,
            ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente, AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
    }

    [Fact(DisplayName = "Recusa recurso da chamada sem julgamento")]
    public async Task Preparar_RecursoSemJulgamento_Recusa()
    {
        AtoDoProcesso preliminar = await PublicarPreliminarAsync(_chamada);
        PrazoDeRecurso prazo = ComPrazo(preliminar, _cenario.Chamadas.Agora);
        RecursosSemDecisao(prazo);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.RecursosSemJulgamento);
    }

    [Fact(DisplayName = "Recusa quando o prazo de recurso previsto não foi registrado")]
    public async Task Preparar_PrazoDeRecursoPrevistoNaoRegistrado_Recusa()
    {
        await PublicarPreliminarAsync(_chamada);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado);
    }

    [Fact(DisplayName = "Recurso de outra chamada não impede o definitivo")]
    public async Task Preparar_RecursoDeOutraChamada_Aceita()
    {
        AtoDoProcesso preliminar = await PublicarPreliminarAsync(_chamada);
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_versao, 2);
        AtoDoProcesso outro = await PublicarPreliminarAsync(outra);
        PrazoDeRecurso prazo = ComPrazo(outro, _cenario.Chamadas.Agora);
        ComPrazo(preliminar, _cenario.Chamadas.Agora, prazo);
        RecursosSemDecisao(prazo);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Recusa enquanto o prazo de recurso está aberto")]
    public async Task Preparar_PrazoAberto_Recusa()
    {
        ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora.AddHours(1));
        (await _cenario.PrepararDefinitivoAsync(_chamada)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.PrazoDeRecursoAberto);
    }

    [Fact(DisplayName = "Aceita no instante do fim do prazo de recurso")]
    public async Task Preparar_NoFimDoPrazo_Aceita()
    {
        ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora);
        (await _cenario.PrepararDefinitivoAsync(_chamada)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Reúne as recusas do recurso, do tipo e do documento")]
    public async Task Preparar_RecusasIndependentes_ReuneNaOrdem()
    {
        PrazoDeRecurso prazo = ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora.AddHours(1));
        RecursosSemDecisao(prazo);
        _cenario.TipoVigente(false);
        _cenario.Documentos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);
        Result<AtoAPublicar> resultado = await _cenario.PrepararDefinitivoAsync(_chamada);
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, AtoDoProcessoErrorCodes.RecursosSemJulgamento,
            ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente, AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
    }

    [Fact(DisplayName = "A publicação liga o preliminar, grava o julgamento e devolve o evento")]
    public async Task Publicar_ComJulgamento_GravaEDevolveEvento()
    {
        ConvocacaoView pessoa = _cenario.Chamadas.Convocar(_chamada);
        AtoDoProcesso preliminar = await PublicarPreliminarAsync(_chamada);
        ComPrazo(preliminar, _cenario.Chamadas.Agora);
        JulgamentoDeRecurso julgamento = PrepararJulgamento(pessoa);
        (Result<AtoPublicadoDto> resposta, IEnumerable<object> eventos) = await _cenario.EnviarDefinitivoAsync(_chamada);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AtoDoProcesso ato = _cenario.AtosGravados.Should().ContainSingle().Subject;
        ato.PreliminaresDoDefinitivo.Should().ContainSingle().Which.AtoPreliminarId.Should().Be(preliminar.Id);
        ConferirEvento(eventos, ato.Id);
        _cenario.JulgamentosDoDefinitivo.Received(1).AdicionarVarios(Arg.Is<IReadOnlyCollection<JulgamentoDoDefinitivo>>(
            itens => itens.Count == 1 && itens.Single().AtoId == ato.Id && itens.Single().JulgamentoId == julgamento.Id && itens.Single().InscricaoId == pessoa.InscricaoId));
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private void ConferirEvento(IEnumerable<object> eventos, Guid atoId) =>
        eventos.OfType<ResultadoDefinitivoDaChamadaPublicadoEvent>().Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ResultadoDefinitivoDaChamadaPublicadoEvent(_cenario.ProcessoId, _chamada.ChamadaId, atoId, _cenario.Chamadas.Agora),
            static opcoes => opcoes.Excluding(static evento => evento.EventId));

    [Fact]
    public async Task Publicar_ComParecer_NaoUsaCifrador()
    {
        ConvocacaoView pessoa = _cenario.Chamadas.Convocar(_chamada);
        ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora);
        _cenario.Resultados.ListarDoAtoAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new(Guid.NewGuid(), pessoa.InscricaoId, OrigemDoResultadoDaAvaliacao.Parecer,
                new(Guid.NewGuid(), _cenario.Documental.Id, Guid.NewGuid()))]);
        (Result<AtoPublicadoDto> resposta, _) = await _cenario.EnviarDefinitivoAsync(_chamada);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "O definitivo já publicado, a falta do preliminar e o recurso sem julgamento recusam sem gravar")]
    [InlineData("definitivo", AtoDoProcessoErrorCodes.ProdutoJaPublicado)]
    [InlineData("preliminar", AtoDoProcessoErrorCodes.PreliminarNaoPublicado)]
    [InlineData("recurso", AtoDoProcessoErrorCodes.RecursosSemJulgamento)]
    public async Task Publicar_ComImpedimento_RecusaSemGravar(string caso, string codigo)
    {
        if (caso == "definitivo")
            _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([CriarDefinitivo()]);
        if (caso == "recurso") RecursosSemDecisao(ComPrazo(await PublicarPreliminarAsync(_chamada), _cenario.Chamadas.Agora));
        (Result<AtoPublicadoDto> resposta, IEnumerable<object> eventos) = await _cenario.EnviarDefinitivoAsync(_chamada);
        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        eventos.Should().BeEmpty();
        _cenario.AtosGravados.Should().BeEmpty();
        _cenario.JulgamentosDoDefinitivo.DidNotReceiveWithAnyArgs().AdicionarVarios(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Sem permissão, recusa antes de ler os convocados")]
    public async Task Publicar_SemPermissao_RecusaAntesDosConvocados()
    {
        _cenario.PermitirNaUnidade(Unifesspa.UniPlus.Testes.Compartilhado.UnidadesDeTeste.Ceps);
        (Result<AtoPublicadoDto> resposta, IEnumerable<object> eventos) = await _cenario.EnviarDefinitivoAsync(_chamada);
        resposta.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        eventos.Should().BeEmpty();
        await _cenario.Divulgados.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
        await _cenario.Chamadas.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private JulgamentoDeRecurso PrepararJulgamento(ConvocacaoView pessoa)
    {
        DecisaoContestada contestada = DecisaoContestada.Criar(LugarDaDecisao.DaFase(_cenario.Habilitacao.TipoFaseOrigemId),
            TipoMotivoDeDecisao.AnaliseDocumental, alvo: null, _chamada.ChamadaId);
        JulgamentoDeRecurso julgamento = RecursoFavoravelDeTeste.Decidir(_cenario.ProcessoId, pessoa.InscricaoId, contestada);
        _cenario.JulgamentosDoDefinitivo.ListarDecididosDosPrazosAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([(julgamento.InscricaoId, julgamento.Id, _chamada.ChamadaId)]);
        return julgamento;
    }

    private async Task<AtoDoProcesso> PublicarPreliminarAsync(ChamadaPublicadaView chamada)
    {
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, chamada);
        return (await _cenario.Chamadas.Atos.ListarDoProcessoAsync(_cenario.ProcessoId, CancellationToken.None))
            .Single(ato => ato.PublicacaoComContexto?.Contexto?.ChamadaId == chamada.ChamadaId);
    }

    private PrazoDeRecurso ComPrazo(AtoDoProcesso ato, DateTimeOffset fim, params PrazoDeRecurso[] outros)
    {
        PrazoDeRecurso prazo = PrazoDeRecurso.Abrir(ato, Guid.CreateVersion7(),
            new PeriodoDoPrazoDeRecurso(ato.PublicadoEm, ato.PublicadoEm.AddMinutes(1), fim));
        _cenario.Prazos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([prazo, .. outros]);
        return prazo;
    }

    private void RecursosSemDecisao(PrazoDeRecurso prazo) => _cenario.Julgamentos
        .ContarRecursosSemDecisaoPorPrazoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
        .Returns(new Dictionary<Guid, int> { [prazo.Id] = 1 });

    private AtoDoProcesso CriarCorrecao(AtoDoProcesso original) => AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
        Guid.CreateVersion7(), _cenario.ProcessoId, "RESULTADO", "Resultado", "6/2026", new DateOnly(2026, 3, 10),
        "Responsável", "cga", "processo-de-teste", Guid.CreateVersion7(), [],
        PublicacaoDoItem: PublicacaoDoItemDoEdital.Correcao(IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao,
            _cenario.Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar))),
        AtoCorrigidoId: original.Id, MotivoDaCorrecao: "Correção do resultado"), _cenario.Chamadas.Agora).Value!;

    private AtoDoProcesso CriarDefinitivo(IReadOnlyList<Guid>? preliminares = null) => AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
        Guid.CreateVersion7(), _cenario.ProcessoId, "RESULTADO", "Resultado", "5/2026", new DateOnly(2026, 3, 10),
        "Responsável", "cga", "processo-de-teste", Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
            IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao, _cenario.Habilitacao.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo)),
            PublicacaoDoItemDoEdital.PrimeiroCiclo, contexto: new ContextoDaPublicacao(_chamada.ChamadaId, _chamada.VersaoConfiguracaoId)),
        PreliminaresDoDefinitivo: preliminares),
        _cenario.Chamadas.Agora).Value!;
}
