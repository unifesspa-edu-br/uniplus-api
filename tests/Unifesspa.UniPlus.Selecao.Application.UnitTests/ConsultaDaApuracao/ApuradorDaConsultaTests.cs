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
    public async Task Apurar_PropostaERecusa_ReuneAsInscricoesComOsNumeros()
    {
        OcorrenciaDaHomologacao ocorrencia = OcorrenciaDaHomologacao.Criar(_processo, "resultado", 1);
        PrepararInscricoes();
        PrepararApuracao(ocorrencia);
        ApuradorDaConsulta servico = new(new(new(_repositorio)), _apuracao);
        Result<ConjuntoApurado> resultado = await servico.ApurarAsync(ocorrencia, 1, DateTimeOffset.UnixEpoch, CancellationToken.None);
        resultado.Value!.Itens.Select(static item => item.NumeroDaInscricao).Should().BeEquivalentTo("A", "B");
        resultado.Value.Itens.Single(item => item.InscricaoId == _segunda).Causa.Should().NotBeNull();
        await _apuracao.Received(1).ApurarComRecusasPorInscricaoAsync(ocorrencia, 1,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_primeira) && ids.Contains(_segunda) && ids.Count == 2), DateTimeOffset.UnixEpoch, CancellationToken.None);
    }

    private void PrepararInscricoes()
    {
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_primeira, "A"), Resumo(_segunda, "B")];
        _repositorio.ListarEnviadasDoProcessoAsync(_processo, null, null, 100, PaginationDirection.Next, new(false, false), CancellationToken.None)
            .Returns(((IReadOnlyList<ResumoDaInscricaoDoProcesso>)resumos, null, null));
    }

    private void PrepararApuracao(OcorrenciaDaHomologacao ocorrencia)
    {
        ApuracaoParcialDaHomologacao parcial = new(new(ocorrencia, 1, [new(_primeira, SugestaoDaHomologacao.Deferir, [], null)], []),
            [new(_segunda, new DomainError("erro", "interno"))]);
        _apuracao.ApurarComRecusasPorInscricaoAsync(ocorrencia, 1, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), CancellationToken.None)
            .Returns(Result<ApuracaoParcialDaHomologacao>.Success(parcial));
    }

    private static ResumoDaInscricaoDoProcesso Resumo(Guid id, string numero) =>
        new(id, numero, SituacaoInscricao.Enviada, Guid.Empty, null, null, null, null, null);
}
