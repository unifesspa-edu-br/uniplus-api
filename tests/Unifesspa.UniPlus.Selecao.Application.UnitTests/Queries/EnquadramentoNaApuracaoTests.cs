namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A porta da apuração com enquadramento declarado (UNI-REQ-0265): lê só as respostas de que ele depende, uma vez por versão
/// e opções de curso, e a recusa do contexto da versão da inscrição acumula com as da evidência na posição dela.
/// </summary>
public sealed class EnquadramentoNaApuracaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private readonly Guid _primeira = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private readonly Guid _segunda = Guid.Parse("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Apurar_QuemNaoSeEnquadra_CumpreACondicaoMesmoSemResultadoNoInep()
    {
        await PrepararAsync(comEnquadramento: true, [_primeira], EvidenciaDoRetornoDoInep.SemResultado(2024));

        PropostasDaHomologacao propostas = (await ApurarAsync([_primeira])).Value!;

        propostas.Propostas.Single().Alternativas[0][0].Situacao.Should().Be(SituacaoDaCondicao.Cumprida);
        propostas.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
        propostas.CalculadosAGravar.Should().BeEmpty();
    }

    [Fact]
    public async Task Apurar_EnquadramentoPorDadoQueAVersaoNaoColeta_DeixaACondicaoEmApuracaoMesmoComResultado()
    {
        await PrepararAsync(comEnquadramento: true, [_primeira], dadoDoEnquadramento: "USA_A_NOTA_DO_ENEM");

        PropostasDaHomologacao propostas = (await ApurarAsync([_primeira])).Value!;

        propostas.Propostas.Single().Alternativas[0][0].Situacao.Should().Be(SituacaoDaCondicao.EmApuracao);
        propostas.TemCondicaoEmApuracao.Should().BeTrue();
    }

    [Fact]
    public async Task Apurar_SemEnquadramento_ACondicaoSemResultadoNaoECumprida()
    {
        await PrepararAsync(comEnquadramento: false, [_primeira], EvidenciaDoRetornoDoInep.SemResultado(2024));

        (await ApurarAsync([_primeira])).Value!.Propostas.Single().Alternativas[0][0].Situacao.Should().Be(SituacaoDaCondicao.NaoCumprida);
    }

    [Fact]
    public async Task Apurar_DuasInscricoesNaMesmaVersao_LeAsRespostasUmaVezSoDoQueOEnquadramentoCita()
    {
        await PrepararAsync(comEnquadramento: true, [_primeira, _segunda]);

        (await ApurarAsync([_segunda, _primeira])).IsSuccess.Should().BeTrue();

        await _cenario.LeitorDasRespostas.Received(1).LerAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _primeira, _segunda })),
            Arg.Is<RespostasPedidas>(pedidas => pedidas.SubitensPorGrupo.Count == 0 && !pedidas.Dados.Contains("CPF")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apurar_InscricoesEmVersoesDiferentes_CadaUmaELidaPelaVersaoDela()
    {
        await PrepararAsync(comEnquadramento: true, [_primeira, _segunda]);
        VersaoConfiguracao posterior = await _cenario.IncluirVersaoVigenteComRegraVaziaAsync();
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([InscricoesDaApuracaoTests.Resumo(_primeira) with { VersaoFormularioId = _cenario.VersaoId },
                InscricoesDaApuracaoTests.Resumo(_segunda) with { VersaoFormularioId = posterior.Id }]);

        (await ApurarAsync([_primeira, _segunda])).IsSuccess.Should().BeTrue();

        await _cenario.LeitorDasRespostas.Received(1).LerAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _primeira })),
            Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
        await _cenario.LeitorDasRespostas.Received(1).LerAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { _segunda })),
            Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Apurar_RegraSemEnquadramento_NaoLeRespostas()
    {
        await PrepararAsync(comEnquadramento: false, [_primeira]);

        (await ApurarAsync([_primeira])).Value!.Propostas.Single().Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);

        await _cenario.LeitorDasRespostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
    }

    [Fact]
    public async Task Apurar_VersaoDaInscricaoAusente_RecusaOEnquadramentoEAcumulaComAEvidenciaNaPosicao()
    {
        await PrepararAsync(comEnquadramento: true, [_primeira], versaoDaInscricao: Guid.CreateVersion7());
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>()).Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[]);

        Result<PropostasDaHomologacao> resultado = await ApurarAsync([_primeira]);

        resultado.Errors.Select(static e => e.Field).Should().Equal("inscricaoIds[0]", "inscricaoIds[0]");
        resultado.Errors[0].Error.Code.Should().NotBe(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida, "a primeira recusa é a da versão da inscrição");
        resultado.Errors[1].Error.Code.Should().Be(HomologacaoDasInscricoesErrorCodes.EvidenciaDaInscricaoNaoLida);
    }

    private async Task PrepararAsync(bool comEnquadramento, Guid[] inscricoes, EvidenciaDoRetornoDoInep? evidencia = null,
        Guid? versaoDaInscricao = null, string dadoDoEnquadramento = "MODALIDADE")
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(
            CenarioDaApuracaoDaHomologacao.Condicao(2024, comEnquadramento, dadoDoEnquadramento))), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.Inscricoes.ObterResumosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns([.. inscricoes.Select(id => InscricoesDaApuracaoTests.Resumo(id) with { VersaoFormularioId = versaoDaInscricao ?? _cenario.VersaoId })]);
        _cenario.Leitor.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<EvidenciasDaInscricaoDoInep>)[.. inscricoes.Select(id => new EvidenciasDaInscricaoDoInep(id, [evidencia ?? EvidenciaDoRetornoDoInep.ComResultado(2024)]))]);
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidasParaOEnquadramento>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(Lida)]);
    }

    private RespostasLidasParaOEnquadramento Lida(Guid id) => new(id, 1, FormularioDaInscricao.Reidratar(_cenario.VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));

    private Task<Result<PropostasDaHomologacao>> ApurarAsync(Guid[] ids) => _cenario.Servico().ApurarAsync(
        _cenario.Ocorrencia(_cenario.Fase, _cenario.Preliminar), _cenario.NumeroDaVersao, ids, CenarioDosProdutosPrevistos.Agora);
}
