namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuracaoDaHomologacaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private readonly Guid _inscricao = Guid.Parse("00000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Apurar_RegraComEnquadramentoEInscricaoInexistente_RetornaAsDuasRecusasEmOrdem()
    {
        AlternativaDeCondicoes alternativa = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024, true));
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(alternativa), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Selecionar();
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado),
            ("inscricaoIds[0]", AcessoAInscricao.NaoEncontradaNoProcesso.Code));
    }

    [Fact]
    public async Task Apurar_RegraPeriodoEInscricaoInvalidos_AcumulaRecusasEmOrdem()
    {
        AlternativaDeCondicoes alternativa = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024, true));
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(alternativa), [_cenario.Preliminar], true);
        Selecionar();
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(
            _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].regraDeHomologacao.alternativas[0].condicoes[0].enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado),
            (null, InscricaoErrorCodes.ProcessoSemInscricao),
            ("inscricaoIds[0]", AcessoAInscricao.NaoEncontradaNoProcesso.Code));
    }

    [Fact]
    public async Task Apurar_VersaoAnteriorInformada_UsaRegraDaVersaoInformada()
    {
        await PrepararAsync([2024], [EvidenciaDoRetornoDoInep.SemResultado(2024)]);
        await _cenario.IncluirVersaoVigenteComRegraVaziaAsync();
        PropostasDaHomologacao proposta = await ApurarAsync();
        proposta.VersaoApurada.Should().Be(_cenario.NumeroDaVersao);
        proposta.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.NaoDeferir);
    }

    [Fact]
    public async Task Apurar_ComResultado_SugereDeferir()
    {
        await PrepararAsync([2024], [EvidenciaDoRetornoDoInep.ComResultado(2024)]);
        PropostasDaHomologacao propostas = await ApurarAsync();
        propostas.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
    }

    [Fact]
    public async Task Apurar_SemResultado_SugereNaoDeferirComMotivo()
    {
        await PrepararAsync([2024], [EvidenciaDoRetornoDoInep.SemResultado(2024)]);
        PropostasDaHomologacao propostas = await ApurarAsync();
        propostas.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.NaoDeferir);
        propostas.Propostas.Single().MotivoDesfavoravelSugerido.Should().Be("SEM_RESULTADO");
    }

    [Fact]
    public async Task Apurar_ConsultaIncompleta_IndicaCondicaoEmApuracao()
    {
        await PrepararAsync([2024], [EvidenciaDoRetornoDoInep.ConsultaIncompleta(2024, 1, 2)]);
        PropostasDaHomologacao propostas = await ApurarAsync();
        propostas.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.NaoDeferir);
        propostas.TemCondicaoEmApuracao.Should().BeTrue();
    }

    [Fact]
    public async Task Apurar_TresAlternativasComResultadoEmUma_SugereDeferir()
    {
        await PrepararAsync([2024, 2025, 2026], [EvidenciaDoRetornoDoInep.SemResultado(2024), EvidenciaDoRetornoDoInep.ComResultado(2025), EvidenciaDoRetornoDoInep.SemResultado(2026)]);
        (await ApurarAsync()).Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
    }

    [Fact]
    public async Task Apurar_DuasEdicoesNaoIndicadasEOutraComResultado_SugereDeferir()
    {
        await PrepararAsync([2024, 2025, 2026], [EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2024), EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025), EvidenciaDoRetornoDoInep.ComResultado(2026)]);
        (await ApurarAsync()).Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
    }

    [Fact]
    public async Task Apurar_ComCondicoesDoInep_ConsultaTodasAsInscricoesEEdicoesUmaVez()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await PrepararAsync([2024, 2025, 2024], [EvidenciaDoRetornoDoInep.SemResultado(2024), EvidenciaDoRetornoDoInep.ComResultado(2025)]);
        Selecionar(segunda, _inscricao);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_inscricao), Evidencias(segunda)]);
        await _cenario.Servico().ApurarAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [segunda, _inscricao], CenarioDosProdutosPrevistos.Agora);
        await _cenario.Leitor.Received(1).LerAsync(Arg.Is<PedidoDaEvidenciaDoRetornoDoInep>(p =>
            p.ProcessoSeletivoId == _cenario.ProcessoId && p.EtapaProcessoId == _cenario.Etapa!.Id && p.Instante == CenarioDosProdutosPrevistos.Agora &&
            p.EdicoesCodigo.SequenceEqual(new[] { "2024", "2025" }) && p.InscricaoIds!.SequenceEqual(new[] { _inscricao, segunda })), CancellationToken.None);
    }

    private static EvidenciasDaInscricaoDoInep Evidencias(Guid id) => new(id,
        [EvidenciaDoRetornoDoInep.SemResultado(2024), EvidenciaDoRetornoDoInep.ComResultado(2025)]);

    [Fact]
    public async Task Apurar_SemCondicaoDoInep_NaoConsultaOLeitor()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);
        Selecionar(_inscricao);
        await ApurarAsync();
        await _cenario.Leitor.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
    }

    [Fact]
    public async Task Apurar_ComCondicaoDoInepSemPeriodoDaInscricao_RetornaRecusa()
    {
        await _cenario.PrepararAsync(Regra(2024), [_cenario.Preliminar], true);
        Selecionar(_inscricao);
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.ProcessoSemInscricao);
    }

    [Fact]
    public async Task Apurar_InscricoesIndicadas_RetornaPropostasOrdenadas()
    {
        Guid segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);
        Selecionar(segunda, _inscricao);
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [segunda, _inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.Value!.Propostas.Select(p => p.InscricaoId).Should().Equal(_inscricao, segunda);
    }

    [Fact]
    public async Task Apurar_VersaoInformada_RetornaEssaVersao()
    {
        await PrepararAsync([2024], [EvidenciaDoRetornoDoInep.ComResultado(2024)]);
        (await ApurarAsync()).VersaoApurada.Should().Be(_cenario.NumeroDaVersao);
    }

    [Fact]
    public async Task Apurar_AlternativasDoInep_DescreveCadaEvidenciaSemDadosPessoais()
    {
        RegraDeHomologacaoDasInscricoes regra = CenarioDaApuracaoDaHomologacao.Regra(
            CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024), CenarioDaApuracaoDaHomologacao.Condicao(2025)),
            CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2026)));
        await _cenario.PrepararAsync(regra, [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Selecionar(_inscricao);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(_inscricao, [EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2024),
                EvidenciaDoRetornoDoInep.ComResultado(2025), EvidenciaDoRetornoDoInep.SemResultado(2026)])]);
        IReadOnlyList<IReadOnlyList<string>> descricoes = (await ApurarAsync()).DescricoesDasEvidencias[_inscricao];
        descricoes[0].Should().Equal("A edição 2024 não foi indicada na inscrição.", "Há resultado no retorno do INEP para a edição 2025.");
        descricoes[1].Should().Equal("Não há resultado no retorno do INEP para a edição 2026.");
    }

    private static RegraDeHomologacaoDasInscricoes Regra(params int[] edicoes) =>
        CenarioDaApuracaoDaHomologacao.Regra([.. edicoes.Select(e => CenarioDaApuracaoDaHomologacao.Alternativa(
            CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", e, "SEM_RESULTADO", null).Value!))]);

    private async Task PrepararAsync(int[] edicoes, EvidenciaDoRetornoDoInep[] evidencias)
    {
        await _cenario.PrepararAsync(Regra(edicoes), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        Selecionar(_inscricao);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[new(_inscricao, evidencias)]);
    }

    private void Selecionar(params Guid[] ids) => _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId,
        Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
        .Returns(ids.Select(InscricoesDaApuracaoTests.Resumo).ToArray());

    private async Task<PropostasDaHomologacao> ApurarAsync()
    {
        Result<PropostasDaHomologacao> resultado = await _cenario.Servico().ApurarAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, [_inscricao], CenarioDosProdutosPrevistos.Agora);
        resultado.IsSuccess.Should().BeTrue($"a apuração deve ser válida: {resultado.Error}");
        return resultado.Value!;
    }
}
