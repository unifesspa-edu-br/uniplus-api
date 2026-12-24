namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConfirmacaoDoConflitoPendenteTests
{
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    [Fact]
    public async Task ConfirmarAsync_SemConflito_NaoLe()
    {
        await ConfirmarAsync([Evidencia(Guid.NewGuid(), false)]);
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default!, default);
    }

    [Theory]
    [InlineData(true, FormaDaEvidenciaDoInep.ComResultado)]
    [InlineData(false, FormaDaEvidenciaDoInep.ConflitoPendente)]
    public async Task ConfirmarAsync_ComConflito_ConsideraDecisao(bool decidido, FormaDaEvidenciaDoInep esperado)
    {
        Guid inscricao = Guid.NewGuid();
        _leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>())
            .Returns([Conflito(inscricao, decidido)]);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await ConfirmarAsync([Evidencia(inscricao, true)]);
        resultado[0].Evidencias[0].Forma.Should().Be(esperado);
    }

    [Fact]
    public async Task ConfirmarAsync_InscricoesDiferentes_ConfirmaCadaUma()
    {
        Guid decidida = Guid.NewGuid(), pendente = Guid.NewGuid();
        _leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>())
            .Returns([Conflito(decidida, true), Conflito(pendente, false)]);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await ConfirmarAsync([Evidencia(decidida, true), Evidencia(pendente, true)]);
        resultado[0].Evidencias[0].Forma.Should().Be(FormaDaEvidenciaDoInep.ComResultado);
        resultado[1].Evidencias[0].Forma.Should().Be(FormaDaEvidenciaDoInep.ConflitoPendente);
    }

    [Fact]
    public async Task ConfirmarAsync_ConflitoVigenteSemLinhas_MantemConflitoPendente()
    {
        Guid inscricao = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito(inscricao, false) with { Linhas = [] };
        _leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await ConfirmarAsync([Evidencia(inscricao, true)]);
        resultado[0].Evidencias[0].Forma.Should().Be(FormaDaEvidenciaDoInep.ConflitoPendente);
    }

    [Theory]
    [InlineData(false, FormaDaEvidenciaDoInep.ConflitoPendente)]
    [InlineData(true, FormaDaEvidenciaDoInep.ComResultado)]
    public async Task ConfirmarAsync_CursoNovoSemAvaliacao_SoPendeComLinhaConcorrente(bool eliminada, FormaDaEvidenciaDoInep esperada)
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo(eliminada);
        _leitor.ListarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "2024", Arg.Any<CancellationToken>()).Returns([conflito]);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await new ConfirmacaoDoConflitoPendente(_leitor).ConfirmarAsync([Evidencia(conflito.Inscricao.Id, true)], edital, Guid.NewGuid(), Guid.NewGuid());
        resultado[0].Evidencias[0].Forma.Should().Be(esperada);
    }

    private Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> ConfirmarAsync(EvidenciasDaInscricaoDoInep[] evidencias)
    {
        (_, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(Guid.NewGuid());
        return new ConfirmacaoDoConflitoPendente(_leitor).ConfirmarAsync(evidencias, configuracao, Guid.NewGuid(), Guid.NewGuid());
    }

    private static EvidenciasDaInscricaoDoInep Evidencia(Guid inscricao, bool conflito) => new(inscricao,
        [conflito ? EvidenciaDoRetornoDoInep.ConflitoPendente(2024) : EvidenciaDoRetornoDoInep.ComResultado(2024)]);

    private static ConflitoDoRetornoDoInep Conflito(Guid inscricao, bool decidido)
    {
        Guid curso = Guid.NewGuid(), linhaId = Guid.NewGuid();
        LinhaDoConflito linha = new(linhaId, 1, "1", [], [new(curso, "A", 5, 1)]);
        DecisaoVigenteDoConflito[] decisoes = decidido ? [new(Guid.NewGuid(), curso, linhaId, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]))] : [];
        return new(Guid.NewGuid(), Guid.NewGuid(), new(inscricao, null, Guid.NewGuid(), null, null), true, [curso], [linha], decisoes);
    }
}
