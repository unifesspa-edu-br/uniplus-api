namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DisponibilidadeDasInscricoesTests
{
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly Guid _processo = Guid.NewGuid();

    [Fact]
    public async Task Selecionar_InscricoesIndisponiveis_RetornaOMesmoErroSemModalidade()
    {
        Guid ausente = Guid.NewGuid(), rascunho = Guid.NewGuid(), semComprovante = Guid.NewGuid(), fora = Guid.NewGuid();
        _inscricoes.ObterResumosAsync(_processo, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), CancellationToken.None)
            .Returns([InscricoesDaApuracaoTests.Resumo(rascunho) with { Situacao = SituacaoInscricao.Rascunho },
                InscricoesDaApuracaoTests.Resumo(semComprovante), InscricoesDaApuracaoTests.Resumo(fora)]);
        _comprovantes.ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), CancellationToken.None)
            .Returns(new Dictionary<Guid, CodigosDeModalidadeDaInscricao> { [fora] = new(["OUTRA"], []) });
        FiltroDeModalidades filtro = FiltroDeModalidades.De(true, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.NewGuid())]);

        InscricoesDisponiveis resultado = await Servico().SelecionarAsync(_processo, filtro, [ausente, rascunho, semComprovante, fora], CancellationToken.None);

        resultado.Recusas.Should().HaveCount(4);
        resultado.Recusas.Select(static r => r.Error).Distinct().Should().ContainSingle();
        resultado.Recusas.Select(static r => r.Error.Message).Should().OnlyContain(m => !m.Contains("AC", StringComparison.Ordinal) && !m.Contains("OUTRA", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Selecionar_FiltroAusente_NaoConsultaComprovantes()
    {
        Guid id = Guid.NewGuid();
        _inscricoes.ObterResumosAsync(_processo, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), CancellationToken.None)
            .Returns([InscricoesDaApuracaoTests.Resumo(id)]);
        InscricoesDisponiveis resultado = await Servico().SelecionarAsync(_processo, FiltroDeModalidades.Ausente, [id], CancellationToken.None);
        resultado.Disponiveis.Should().ContainSingle();
        await _comprovantes.DidNotReceive().ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Selecionar_InscricaoIndisponivelRepetida_NaoDuplicaRecusa()
    {
        Guid id = Guid.NewGuid();
        InscricoesDisponiveis resultado = await Servico().SelecionarAsync(_processo, FiltroDeModalidades.Ausente, [id, id], CancellationToken.None);
        resultado.Recusas.Should().ContainSingle().Which.Field.Should().Be("inscricaoIds[0]");
    }

    private DisponibilidadeDasInscricoes Servico() => new(new InscricoesDaApuracao(_inscricoes), new AlcanceDaBancaNasInscricoes(_comprovantes));
}
