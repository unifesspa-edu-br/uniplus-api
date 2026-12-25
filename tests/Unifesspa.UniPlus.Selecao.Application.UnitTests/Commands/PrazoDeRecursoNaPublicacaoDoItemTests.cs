namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>A publicação do resultado preliminar grava, com o ato, o prazo de recurso que ela abre.</summary>
public sealed class PrazoDeRecursoNaPublicacaoDoItemTests
{
    private static readonly DateOnly AnoInteiro = new(2027, 12, 31);
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private readonly List<PrazoDeRecurso> _gravados = [];

    public PrazoDeRecursoNaPublicacaoDoItemTests() => _cenario.Prazos.Adicionar(Arg.Do<PrazoDeRecurso>(_gravados.Add));

    [Fact(DisplayName = "O preliminar com recurso grava o prazo contado do instante do ato, com o ato e a versão que o regem")]
    public async Task Preliminar_ComRecurso_GravaOPrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(AnoInteiro);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(preliminar.Id));

        resposta.IsSuccess.Should().BeTrue();
        PrazoDeRecurso prazo = _gravados.Should().ContainSingle().Subject;
        VersaoConfiguracao versao = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Agora, CancellationToken.None))!;
        (prazo.ProcessoSeletivoId, prazo.AtoId, prazo.VersaoConfiguracaoId).Should().Be((_cenario.ProcessoId, resposta.Value!.AtoId, versao.Id));
        prazo.Periodo.InicioDaAdmissao.Should().Be(Agora);
        prazo.Periodo.InicioDaContagem.Should().BeAfter(Agora);
        (prazo.FimExclusivo - prazo.InicioDaContagem).Should().Be(TimeSpan.FromDays(2));
    }

    [Fact(DisplayName = "O definitivo, contra o qual não cabe recurso, não abre prazo")]
    public async Task Definitivo_NaoAbrePrazo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(AnoInteiro);
        _cenario.Recursos.ComPrazo(_cenario.Publicado(Materia, preliminar.Id), Agora);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(definitivo.Id));

        resposta.IsSuccess.Should().BeTrue();
        _gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "A correção do preliminar não abre prazo novo, mesmo com o calendário sem cobertura")]
    public async Task Correcao_NaoAbrePrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(DataDoAto);
        AtoDoProcesso publicado = _cenario.Publicado(Materia, preliminar.Id);

        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(_cenario.Comando(preliminar.Id, corrige: publicado.Id));

        resposta.IsSuccess.Should().BeTrue();
        _gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O calendário que não cobre o prazo é recusado junto com as outras causas, e nada é gravado")]
    public async Task CalendarioSemCobertura_RecusaComAsDemaisCausas()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(DataDoAto);

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(
            _cenario.Comando(preliminar.Id, politica: false) with { DocumentoPrincipalId = Guid.CreateVersion7() });

        recusas.Should().HaveCount(3);
        recusas[0].Field.Should().BeNull();
        recusas[0].Error.Code.Should().Be(ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura);
        _gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O calendário que não cobre o prazo é recusado junto com o que impede publicar a classificação, e nada é publicado")]
    public async Task CalendarioSemCoberturaEClassificacao_SaemJuntos()
    {
        ProdutoDaFase preliminar = PreliminarDaClassificacaoSemCobertura();

        IReadOnlyList<FieldError> recusas = await _cenario.Recusas(_cenario.Comando(preliminar.Id));

        recusas.Select(static r => r.Error.Code).Should().Equal(
            ContagemDoPrazoDeRecursoErrorCodes.CalendarioSemCobertura, PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado);
        _gravados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O preliminar da classificação já publicado no ciclo é recusado só por isso, sem conferir o cálculo")]
    public async Task PreliminarDaClassificacaoJaPublicado_NaoConfereOCalculo()
    {
        ProdutoDaFase preliminar = PreliminarDaClassificacaoSemCobertura();
        _cenario.Publicado(Materia, preliminar.Id);

        await _cenario.DeveRecusar(_cenario.Comando(preliminar.Id), AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "O preliminar já publicado no ciclo é recusado só por isso, sem conferir o prazo que não seria aberto")]
    public async Task PreliminarJaPublicado_NaoConfereOPrazo()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParComRecurso(DataDoAto);
        _cenario.Publicado(Materia, preliminar.Id);

        await _cenario.DeveRecusar(_cenario.Comando(preliminar.Id), AtoDoProcessoErrorCodes.ProdutoJaPublicado);
        _gravados.Should().BeEmpty();
    }

    // O calendário só vai até o dia da publicação, e a versão publicada não declara como preencher as vagas.
    private ProdutoDaFase PreliminarDaClassificacaoSemCobertura()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParComRecurso(DataDoAto);
        FaseCronograma comRecurso = _cenario.Recursos.FaseComRecurso(preliminar, definitivo);
        _cenario.Cronograma(FaseDaClassificacao(comRecurso.RegraRecurso, preliminar, definitivo));
        return preliminar;
    }
}
