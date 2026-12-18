namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusasDaEvidenciaNaApuracaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private readonly Guid _primeira = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Guid _segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private readonly Guid _terceira = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact]
    public async Task Apurar_InstanteDoChamador_ChegaAoLeitorDaEvidencia()
    {
        DateTimeOffset instante = CenarioDosProdutosPrevistos.Agora.AddDays(3);
        await PrepararAsync([_primeira], [2024]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_primeira, 2024)]);

        await ApurarAsync([_primeira], instante);

        await _cenario.Leitor.Received(1).LerAsync(Arg.Is<PedidoDaEvidenciaDoRetornoDoInep>(pedido => pedido.Instante == instante), CancellationToken.None);
    }

    [Fact]
    public async Task Apurar_LeitorNaoDevolveAInscricao_RecusaAPosicaoSemLancarExcecao()
    {
        await PrepararAsync([_primeira], [2024]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync([_primeira]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida));
    }

    [Fact]
    public async Task Apurar_EdicaoDaCondicaoSemEvidencia_RecusaAPosicaoSemLancarExcecao()
    {
        await PrepararAsync([_primeira], [2024, 2025]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_primeira, 2024)]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync([_primeira]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida));
    }

    [Fact]
    public async Task Apurar_VariasInscricoesSemEvidencia_AcumulaUmaRecusaPorPosicaoPedida()
    {
        await PrepararAsync([_primeira, _segunda, _terceira], [2024]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_segunda, 2024)]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync([_terceira, _segunda, _primeira]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[2]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida),
            ("inscricaoIds[0]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida));
    }

    [Fact]
    public async Task Apurar_InscricaoSemEvidenciaEOutraComEdicaoFaltando_AcumulaAsDuasRecusas()
    {
        await PrepararAsync([_primeira, _segunda], [2024, 2025]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_segunda, 2024)]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync([_primeira, _segunda]);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[0]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida),
            ("inscricaoIds[1]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaEdicaoNaoLida));
    }

    [Fact]
    public async Task Apurar_TodasAsInscricoesEnviadasSemEvidencia_RecusaPelaPosicaoNaListaSelecionada()
    {
        await PrepararAsync([_primeira, _segunda], [2024]);
        _cenario.Inscricoes.ListarEnviadasDoProcessoAsync(_cenario.ProcessoId, null, null, 100, PaginationDirection.Next, new(false, false), Arg.Any<CancellationToken>())
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)[InscricoesDaApuracaoTests.Resumo(_segunda), InscricoesDaApuracaoTests.Resumo(_primeira)], null, null));
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[Evidencias(_primeira, 2024)]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync(null);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("inscricaoIds[1]", HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida));
    }

    private static EvidenciasDaInscricaoDoInep Evidencias(Guid id, params int[] edicoes) =>
        new(id, [.. edicoes.Select(EvidenciaDoRetornoDoInep.ComResultado)]);

    private async Task PrepararAsync(Guid[] inscricoes, int[] edicoes)
    {
        RegraDeHomologacaoDasInscricoes regra = CenarioDaApuracaoDaHomologacao.Regra([.. edicoes.Select(edicao => CenarioDaApuracaoDaHomologacao.Alternativa(
            CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", edicao, "SEM_RESULTADO", null).Value!))]);
        await _cenario.PrepararAsync(regra, [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns(inscricoes.Select(InscricoesDaApuracaoTests.Resumo).ToArray());
    }

    private async Task<Result<PropostasDaHomologacao>> ApurarAsync(Guid[]? pedidas, DateTimeOffset? instante = null) =>
        await _cenario.Servico().ApurarAsync(_cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao,
            pedidas, instante ?? CenarioDosProdutosPrevistos.Agora);
}
