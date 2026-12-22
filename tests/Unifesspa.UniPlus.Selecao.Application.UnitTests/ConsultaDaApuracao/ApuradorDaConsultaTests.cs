namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ApuradorDaConsultaTests
{
    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _primeira = Guid.NewGuid();
    private readonly Guid _segunda = Guid.NewGuid();
    private readonly IInscricaoRepository _repositorio = Substitute.For<IInscricaoRepository>();
    private readonly IApuracaoDaHomologacao _apuracao = Substitute.For<IApuracaoDaHomologacao>();

    [Fact]
    public async Task Apurar_PareceresVigentes_AssociaParecerAPropostaERecusa()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        PrepararInscricoes();
        PrepararApuracao(ocorrencia);
        DecisaoVigenteDaInscricao primeiro = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Deferida, Guid.NewGuid(), null, DateTimeOffset.UnixEpoch);
        DecisaoVigenteDaInscricao segundo = new(Guid.NewGuid(), ResultadoDaDecisaoDaHomologacao.Indeferida, Guid.NewGuid(), null, DateTimeOffset.UnixEpoch.AddDays(1));
        IDecisoesDaHomologacaoRepository decisoes = DecisoesVazias();
        decisoes.ObterVigentesAsync(ocorrencia, Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None)
            .Returns(new Dictionary<Guid, DecisaoVigenteDaInscricao> { [_primeira] = primeiro, [_segunda] = segundo });
        ApuradorDaConsulta servico = new(new(new(_repositorio), new(Substitute.For<IComprovanteDaInscricaoRepository>())), _apuracao, decisoes);
        Result<ConjuntoApurado> resultado = await servico.ApurarAsync(ocorrencia, 1, DateTimeOffset.UnixEpoch, FiltroDeModalidades.Ausente, CancellationToken.None);
        resultado.Value!.Itens.Single(item => item.InscricaoId == _primeira).Parecer.Should().Be(primeiro);
        resultado.Value.Itens.Single(item => item.InscricaoId == _segunda).Parecer.Should().Be(segundo);
    }

    [Fact]
    public async Task Apurar_AlcanceDaBanca_ConsultaPareceresUmaVezSomenteParaInscricoesAlcancadas()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        PrepararInscricoes();
        PrepararApuracaoDaPrimeira(ocorrencia);
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None)
            .Returns(new Dictionary<Guid, CodigosDeModalidadeDaInscricao> { [_primeira] = new(["AC"], []), [_segunda] = new(["OUTRA"], []) });
        IDecisoesDaHomologacaoRepository decisoes = DecisoesVazias();
        ApuradorDaConsulta servico = new(new(new(_repositorio), new(comprovantes)), _apuracao, decisoes);
        await servico.ApurarAsync(ocorrencia, 1, DateTimeOffset.UnixEpoch, new FiltroDeModalidades(true, ["AC"]), CancellationToken.None);
        await decisoes.Received(1).ObterVigentesAsync(ocorrencia,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(_primeira)), CancellationToken.None);
        await decisoes.Received(1).ObterVigentesAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    private void PrepararApuracaoDaPrimeira(OcorrenciaDoItemDoEdital ocorrencia)
    {
        ApuracaoParcialDaHomologacao parcial = new(new(ocorrencia, 1, [new(_primeira, SugestaoDaHomologacao.Deferir, [], null)], []), []);
        _apuracao.ApurarComRecusasPorInscricaoAsync(ocorrencia, 1, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), CancellationToken.None)
            .Returns(Result<ApuracaoParcialDaHomologacao>.Success(parcial));
    }

    [Fact]
    public async Task Apurar_PropostaERecusa_ReuneAsInscricoesComOsNumeros()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        PrepararInscricoes();
        PrepararApuracao(ocorrencia);
        ApuradorDaConsulta servico = new(new(new(_repositorio), new(Substitute.For<IComprovanteDaInscricaoRepository>())), _apuracao, DecisoesVazias());
        Result<ConjuntoApurado> resultado = await servico.ApurarAsync(ocorrencia, 1, DateTimeOffset.UnixEpoch, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.FiltroDeModalidades.Ausente, CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.NumeroDaInscricao).Should().BeEquivalentTo("A", "B");
        resultado.Value.Itens.Single(item => item.InscricaoId == _segunda).Causa.Should().NotBeNull();
        await _apuracao.Received(1).ApurarComRecusasPorInscricaoAsync(ocorrencia, 1,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_primeira) && ids.Contains(_segunda) && ids.Count == 2), DateTimeOffset.UnixEpoch, CancellationToken.None);
    }

    [Fact]
    public async Task ApurarAsync_BancaAusente_RetornaVazioSemApurar()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        ApuradorDaConsulta servico = new(new(new(_repositorio), new(Substitute.For<IComprovanteDaInscricaoRepository>())), _apuracao, DecisoesVazias());
        Result<ConjuntoApurado> resultado = await servico.ApurarAsync(ocorrencia, 1, DateTimeOffset.UnixEpoch, null, CancellationToken.None);
        resultado.Value!.Itens.Should().BeEmpty();
        await _apuracao.DidNotReceiveWithAnyArgs().ApurarComRecusasPorInscricaoAsync(default!, default, default!, default, default);
    }

    [Fact]
    public async Task ApurarAsync_SemInscricoesAlcancadasEComRecusaGeral_RetornaAsMesmasRecusas()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        FieldError[] recusas = [new("regra", new DomainError("erro", "Regra inválida."))];
        _apuracao.ApurarComRecusasPorInscricaoAsync(ocorrencia, 1, Arg.Any<IReadOnlyCollection<Guid>>(), DateTimeOffset.UnixEpoch, CancellationToken.None)
            .Returns(Result<ApuracaoParcialDaHomologacao>.ValidationFailure(recusas));
        Result<ConjuntoApurado> resultado = await ApuradorSemInscricoesAlcancadas().ApurarAsync(
            ocorrencia, 1, DateTimeOffset.UnixEpoch, new FiltroDeModalidades(true, ["AC"]), CancellationToken.None);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Equal(recusas);
    }

    [Fact]
    public async Task ApurarAsync_SemInscricoesAlcancadasEComRegraValida_ApuraERetornaVazio()
    {
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(_processo, "resultado", 1);
        ApuracaoParcialDaHomologacao parcial = new(new(ocorrencia, 1, [], []), []);
        _apuracao.ApurarComRecusasPorInscricaoAsync(ocorrencia, 1, Arg.Any<IReadOnlyCollection<Guid>>(), DateTimeOffset.UnixEpoch, CancellationToken.None)
            .Returns(Result<ApuracaoParcialDaHomologacao>.Success(parcial));
        Result<ConjuntoApurado> resultado = await ApuradorSemInscricoesAlcancadas().ApurarAsync(
            ocorrencia, 1, DateTimeOffset.UnixEpoch, new FiltroDeModalidades(true, ["AC"]), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Itens.Should().BeEmpty();
        await _apuracao.Received(1).ApurarComRecusasPorInscricaoAsync(ocorrencia, 1,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 0), DateTimeOffset.UnixEpoch, CancellationToken.None);
    }

    private ApuradorDaConsulta ApuradorSemInscricoesAlcancadas()
    {
        PrepararInscricoes();
        IComprovanteDaInscricaoRepository comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
        comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None)
            .Returns(new Dictionary<Guid, CodigosDeModalidadeDaInscricao> { [_primeira] = new(["OUTRA"], []), [_segunda] = new(["OUTRA"], []) });
        return new(new(new(_repositorio), new(comprovantes)), _apuracao, DecisoesVazias());
    }

    private void PrepararInscricoes()
    {
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_primeira, "A"), Resumo(_segunda, "B")];
        _repositorio.ListarEnviadasDoProcessoAsync(_processo, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)resumos, null, null));
    }

    private void PrepararApuracao(OcorrenciaDoItemDoEdital ocorrencia)
    {
        ApuracaoParcialDaHomologacao parcial = new(new(ocorrencia, 1, [new(_primeira, SugestaoDaHomologacao.Deferir, [], null)], []),
            [new(_segunda, new DomainError("erro", "interno"))]);
        _apuracao.ApurarComRecusasPorInscricaoAsync(ocorrencia, 1, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), CancellationToken.None)
            .Returns(Result<ApuracaoParcialDaHomologacao>.Success(parcial));
    }

    private static ResumoDaInscricaoDoProcesso Resumo(Guid id, string numero) =>
        new(id, numero, SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null);

    private static IDecisoesDaHomologacaoRepository DecisoesVazias()
    {
        IDecisoesDaHomologacaoRepository decisoes = Substitute.For<IDecisoesDaHomologacaoRepository>();
        decisoes.ObterVigentesAsync(Arg.Any<OcorrenciaDoItemDoEdital>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, DecisaoVigenteDaInscricao>());
        return decisoes;
    }
}
