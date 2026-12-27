namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>O definitivo espera o fim do prazo e o julgamento dos recursos contra o preliminar, na publicação e na lista dos itens.</summary>
public sealed class RecursosAntesDoDefinitivoTests
{
    private const string PrazoAberto =
        "O prazo de recurso contra o resultado preliminar ainda não terminou. O definitivo só pode ser publicado depois do fim do prazo.";

    private static readonly DateOnly AnoInteiro = new(2027, 12, 31);
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Theory(DisplayName = "Um microssegundo antes do fim o definitivo é recusado; no instante do fim, aceito")]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public async Task FimDoPrazo_DecideODefinitivo(int microssegundosAteOFim, bool aceito)
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora.AddMicroseconds(microssegundosAteOFim));

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id));

        resposta.IsSuccess.Should().Be(aceito);
        resposta.Errors.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            aceito ? [] : [(null, AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, PrazoAberto)]);
    }

    [Fact(DisplayName = "O prazo aberto só no ciclo anterior à retificação impede o definitivo, na publicação e na lista")]
    public async Task PrazoAbertoNoCicloAnterior_Impede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComPrazo(primeiro, Agora.AddHours(1));
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id, 2, primeiro), Agora);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));
        ProdutoPrevistoDto item = await _cenario.Recursos.ItemNaLista(definitivo.Id);

        recusas.Select(static r => (r.Error.Code, r.Error.Message)).Should().Equal((AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, PrazoAberto));
        item.PodePublicar.Should().BeFalse();
        (item.Impedimento!.Motivo.Codigo, item.Impedimento.Mensagem).Should().Be(("PRAZO_DE_RECURSO_ABERTO", PrazoAberto));
    }

    [Fact(DisplayName = "Prazo não registrado, prazo aberto, documento e política de divulgação saem juntos, nessa ordem")]
    public async Task PrazosDocumentoEPolitica_SaemJuntos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComPrazo(primeiro, Agora.AddHours(1));
        _cenario.Publicado(Materia, preliminar.Id, 2, primeiro);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            _cenario.Comando(definitivo.Id, politica: false) with { DocumentoPrincipalId = Guid.CreateVersion7() });

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            (null, AtoDoProcessoErrorCodes.PrazoDeRecursoNaoRegistrado),
            (null, AtoDoProcessoErrorCodes.PrazoDeRecursoAberto),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("PRAZO_DE_RECURSO_NAO_REGISTRADO");
    }

    [Fact(DisplayName = "O prazo aberto sai antes do que impede publicar a classificação")]
    public async Task PrazoAbertoEClassificacao_SaemJuntos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        FaseCronograma comRecurso = _cenario.Recursos.FaseComRecurso(preliminar, definitivo);
        _cenario.Cronograma(FaseDaClassificacao(comRecurso.RegraRecurso, preliminar, definitivo));
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora.AddHours(1));

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
    }

    [Theory(DisplayName = "Recurso sem julgamento impede o definitivo, informando só a quantidade, na publicação e na lista")]
    [InlineData(1, "Falta julgar 1 recurso contra o resultado preliminar. O definitivo só pode ser publicado depois que ele for julgado.")]
    [InlineData(3, "Falta julgar 3 recursos contra o resultado preliminar. O definitivo só pode ser publicado depois que todos forem julgados.")]
    public async Task RecursoSemJulgamento_Impede(int quantidade, string mensagem)
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora), quantidade);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));
        ProdutoPrevistoDto item = await _cenario.Recursos.ItemNaLista(definitivo.Id);

        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            (null, AtoDoProcessoErrorCodes.RecursosSemJulgamento, mensagem));
        (item.Impedimento!.Motivo.Codigo, item.Impedimento.Mensagem).Should().Be(("RECURSOS_SEM_JULGAMENTO", mensagem));
    }

    [Fact(DisplayName = "Os recursos sem julgamento de todos os ciclos se somam, depois do prazo aberto")]
    public async Task RecursosDeTodosOsCiclos_SomamDepoisDoPrazoAberto()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(primeiro, Agora), 2);
        _cenario.Recursos.ComRecursosSemDecisao(
            _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id, 2, primeiro), Agora.AddHours(1)), 1);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.PrazoDeRecursoAberto, AtoDoProcessoErrorCodes.RecursosSemJulgamento);
        recusas[^1].Error.Message.Should().StartWith("Falta julgar 3 recursos");
    }

    [Fact(DisplayName = "O recurso pendente apenas no ciclo anterior impede o definitivo")]
    public async Task RecursoPendenteNoCicloAnterior_ImpedeODefinitivo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso primeiro = _cenario.Publicado(Materia, preliminar.Id);
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(primeiro, Agora), 1);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id, 2, primeiro), Agora);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(AtoDoProcessoErrorCodes.RecursosSemJulgamento);
        recusas[0].Error.Message.Should().StartWith("Falta julgar 1 recurso ");
        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).Impedimento!.Motivo.Codigo.Should().Be("RECURSOS_SEM_JULGAMENTO");
    }

    [Fact(DisplayName = "Prazo aberto, recurso pendente e recusa do cálculo aparecem juntos")]
    public async Task PrazoRecursoEClassificacao_SaemJuntos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        FaseCronograma fase = _cenario.Recursos.FaseComRecurso(preliminar, definitivo);
        _cenario.Cronograma(FaseDaClassificacao(fase.RegraRecurso, preliminar, definitivo));
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora.AddHours(1)), 1);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(AtoDoProcessoErrorCodes.PrazoDeRecursoAberto,
            AtoDoProcessoErrorCodes.RecursosSemJulgamento, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
    }

    [Fact(DisplayName = "O recurso sem julgamento impede o definitivo da classificação")]
    public async Task RecursoSemJulgamento_ImpedeODefinitivoDaClassificacao()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        FaseCronograma comRecurso = _cenario.Recursos.FaseComRecurso(preliminar, definitivo);
        _cenario.Cronograma(FaseDaClassificacao(comRecurso.RegraRecurso, preliminar, definitivo));
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora), 1);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(definitivo.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(
            AtoDoProcessoErrorCodes.RecursosSemJulgamento, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
    }

    [Fact(DisplayName = "A correção do definitivo publicado passa mesmo com recurso sem julgamento")]
    public async Task CorrecaoDoDefinitivo_PassaComRecursoSemJulgamento()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComRecursosSemDecisao(_cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora), 1);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, definitivo.Id);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id, corrige: publicado.Id));

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O preliminar já publicado não recebe as recusas do definitivo")]
    public async Task Preliminar_NaoEAfetado()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora.AddHours(1));

        await _cenario.DeveRecusar(_cenario.Comando(preliminar.Id), AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        (await _cenario.Recursos.ItemNaLista(preliminar.Id)).Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
    }

    [Fact(DisplayName = "A correção do definitivo publicado não passa pelas recusas dos recursos")]
    public async Task CorrecaoDoDefinitivo_NaoEAfetada()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora.AddHours(1));
        AtoDoProcesso publicado = _cenario.Publicado(Materia, definitivo.Id);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id, corrige: publicado.Id));

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A correção do preliminar não passa pelas recusas dos recursos, mesmo sem prazo registrado")]
    public async Task CorrecaoDoPreliminar_NaoEAfetada()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, preliminar.Id);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(preliminar.Id, corrige: publicado.Id));

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Com o preliminar de um ciclo novo por publicar, só a falta dele é apontada")]
    public async Task FaltaDoPreliminar_CortaAsRecusasDosRecursos()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        AtoDoProcesso ato = _cenario.Publicado(Materia, preliminar.Id);
        PrazoDeRecurso prazo = _cenario.Recursos.ComPrazo(ato, Agora.AddHours(1));
        ConfiguracaoPublicada configuracao = (await ConfiguracaoVigente()).Configuracao;
        CiclosDosItensDoEdital ciclos = new(
            CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), [new(_cenario.ItensDoCronograma[preliminar.Id], 1)]);
        RecursosContraOsPreliminares recursos = new(
            new Dictionary<Guid, PrazoDeRecurso> { [ato.Id] = prazo }, new HashSet<Guid> { ato.Id },
            new Dictionary<Guid, int> { [prazo.Id] = 1 }, Agora);

        IReadOnlyList<ImpedimentoDoProdutoDto> impedimentos = recursos.ImpedimentosDoDefinitivo(
            ProjecaoDosProdutosPrevistos.ProdutoDeclarado(configuracao, definitivo.Id)!, configuracao, ciclos);

        impedimentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem recurso previsto, o preliminar sem prazo não impede o definitivo")]
    public async Task SemRecursoPrevisto_NaoImpede()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        _cenario.Publicado(Materia, preliminar.Id);

        await ConferirPublicacaoAceita(definitivo);
    }

    [Fact(DisplayName = "Com o prazo encerrado, o definitivo é aceito")]
    public async Task PrazoEncerrado_Aceita()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora);

        await ConferirPublicacaoAceita(definitivo);
    }

    private async Task ConferirPublicacaoAceita(ProdutoDaFase definitivo)
    {
        (await _cenario.Recursos.ItemNaLista(definitivo.Id)).PodePublicar.Should().BeTrue();

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id));

        resposta.IsSuccess.Should().BeTrue();
    }

    private async Task<Application.Services.ConfiguracaoVigente> ConfiguracaoVigente() =>
        (await new Application.Services.ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerAsync(_cenario.ProcessoId, Agora, CancellationToken.None)).Value!;
}
